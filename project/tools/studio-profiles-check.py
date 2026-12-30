#!/usr/bin/env python3
"""Checks Mod Studio's test profiles and run controls in a running moddable game, headless, as the program uses them.

In a throwaway config folder: first makes "the player's own" saves (a run on a saved test profile, copied into the
game's slots 1 and 2, the test profiles then removed); then starts the game again with them and, over the link:
refuses a run control on the game's own profile, switches to a saved test profile, starts a seeded adventure twice
(the same map both times, read from snapshots), adds gold, takes a screenshot, jumps to a node, switches back to the
game's own profile and shows the player's slots, settings and cloud copies byte for byte untouched (hashed before
and after, and after the game quits, when only Unity's own prefs, its session count, may change). Prints every message; exits 1 at the first step that doesn't happen in time.

Usage: tools/studio-profiles-check.py --game DIR [--port N] [--adventure ID] [--seed N] [--node ID] [--timeout S] [--graphics] [--display :N] [--keep]
The game runs -batchmode on a private X display (an Xvfb, default :199), never the desktop's, with no sound.
"""
import argparse
import hashlib
import json
import os
import shutil
import signal
import socket
import subprocess
import sys
import tempfile
import time

PRODUCT = os.path.join("unity3d", "IronhideGameStudio", "Legends Linux")
NOT_THE_GAMES = {"logs", "Unity", "StudioProfiles", "StudioScreenshots", "reports"}
UNITY_PREFS = "prefs"


class Link:
    """A connection to the game's link: requests sent with ids, every message received kept and printed."""

    def __init__(self, port, timeout):
        self.sock = socket.create_connection(("127.0.0.1", port), timeout=timeout)
        self.sock.settimeout(0.2)
        self.buffer = b""
        self.next_id = 1
        self.state = {}

    def send(self, request_type, **fields):
        """Sends a request; its id."""
        request = dict(type=request_type, id=self.next_id, **fields)
        self.next_id += 1
        self.sock.sendall((json.dumps(request) + "\n").encode("utf-8"))
        print(">>", json.dumps(request))
        return request["id"]

    def receive(self):
        """The messages received so far that weren't read yet (the state kept as it changes)."""
        try:
            data = self.sock.recv(65536)
            if not data:
                raise ConnectionError("the game closed the connection")
            self.buffer += data
        except socket.timeout:
            pass
        messages = []
        while b"\n" in self.buffer:
            line, self.buffer = self.buffer.split(b"\n", 1)
            if line.strip():
                message = json.loads(line.decode("utf-8"))
                if message.get("type") == "state":
                    self.state = message
                if message.get("type") != "problems":
                    print("<<", json.dumps(message)[:300])
                messages.append(message)
        return messages

    def wait(self, what, match, timeout):
        """The first message (received from now on) that matches, or exits 1 after timeout seconds."""
        deadline = time.time() + timeout
        while time.time() < deadline:
            for message in self.receive():
                if match(message):
                    return message
        fail("no %s within %d s" % (what, timeout))

    def wait_state(self, what, match, timeout):
        """Waits until the game's state matches (now or later)."""
        if self.state and match(self.state):
            return self.state
        return self.wait(what, lambda m: m.get("type") == "state" and match(m), timeout)

    def settle_map(self, timeout):
        """Waits for the map scene, then skips what plays first (its intro comic) until nothing is left to skip twice running."""
        self.wait_state("the map", lambda s: s.get("place") == "map", timeout)
        deadline = time.time() + timeout
        nothing = 0
        while nothing < 2:
            if time.time() > deadline:
                fail("the map's comic or cinematic never ended within %d s" % timeout)
            sent = self.send("cinematic", do="skip")
            answer = self.wait("answer to cinematic", lambda m: m.get("id") == sent, 30)
            nothing = nothing + 1 if answer.get("why") == "nothingToSkip" else 0
            time.sleep(1)

    def ask(self, request_type, timeout=60, refused=None, **fields):
        """Sends a request and waits for its answer: ok, or refused with the why code expected."""
        sent = self.send(request_type, **fields)
        answer = self.wait("answer to " + request_type, lambda m: m.get("id") == sent, timeout)
        if refused is None and not answer.get("ok"):
            fail("%s refused: %s (%s)" % (request_type, answer.get("why"), answer.get("whyText")))
        if refused is not None and (answer.get("ok") or answer.get("why") != refused):
            fail("%s should be refused with %s, got %s" % (request_type, refused, json.dumps(answer)[:300]))
        return answer


def fail(why):
    print("FAILED: " + why)
    sys.exit(1)


def connect(port, timeout):
    """A link to the game once it listens."""
    deadline = time.time() + timeout
    while True:
        try:
            return Link(port, 5)
        except OSError:
            if time.time() > deadline:
                fail("no game listening on 127.0.0.1:%d" % port)
            time.sleep(1)


def start(game, config, mods, port, log, graphics, display):
    """Starts the game headless in developer mode with its config in config, silent, on a private X display (never the desktop's)."""
    env = dict(os.environ, XDG_CONFIG_HOME=config, PULSE_SERVER="unix:/nonexistent", DISPLAY=display)
    env.pop("WAYLAND_DISPLAY", None)
    args = [os.path.join(game, "legends.x86_64"), "-batchmode"] + ([] if graphics else ["-nographics"]) + ["-dev", "-studio-port", str(port), "-mods", mods, "-logFile", log]
    return subprocess.Popen(args, cwd=game, env=env, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)


def stop(process):
    """Stops the game (SIGTERM, then SIGKILL)."""
    process.send_signal(signal.SIGTERM)
    try:
        process.wait(15)
    except subprocess.TimeoutExpired:
        process.kill()
        process.wait(15)


def hashes(folder):
    """Each of the game's own files (slots, settings, cloud copies, mod choices) with its hash."""
    found = {}
    for root, dirs, files in os.walk(folder):
        dirs[:] = [d for d in dirs if not (root == folder and d in NOT_THE_GAMES)]
        for name in files:
            path = os.path.join(root, name)
            with open(path, "rb") as f:
                found[os.path.relpath(path, folder)] = hashlib.sha256(f.read()).hexdigest()
    return found


def layout(snapshot):
    """A run's map from a snapshot: its quests by node, and the adventure."""
    with open(snapshot) as f:
        save = json.load(f)
    run = save["run"]
    quests = sorted((s["nodeId"], s["questName"]) for s in run["mapSave"]["questStatuses"] if s.get("nodeId"))
    return run["gameData"]["currentAdventure"], quests, run


def waits_on_map(state):
    return state.get("place") == "map" and state.get("waiting")


def make_players_saves(args, config, mods, logs):
    """Makes the player's own saves: a run on a test profile, copied into the game's slots 1 and 2 (a stand-in for a real player's); the test profiles removed."""
    print("== making the player's own saves")
    process = start(args.game, config, mods, args.port, os.path.join(logs, "game-make.log"), False, args.display)
    try:
        link = connect(args.port, args.timeout)
        link.ask("hello", program="studio-profiles-check", version="0")
        link.wait_state("the title", lambda s: s.get("place") == "title", args.timeout)
        link.ask("profile", do="use", kind="saved", name="maker")
        link.wait_state("the atlas", lambda s: s.get("place") == "atlas", args.timeout)
        link.ask("goto", where="adventure", adventure=args.adventure, seed=42)
        link.settle_map(args.timeout)
        link.ask("profile", do="game")
        link.wait_state("the title", lambda s: s.get("place") == "title", args.timeout)
    finally:
        stop(process)
    data = os.path.join(config, PRODUCT)
    made = os.path.join(data, "StudioProfiles", "maker", "slot_1_steam.json")
    for slot in (1, 2):
        shutil.copyfile(made, os.path.join(data, "slot_%d_steam.json" % slot))
    shutil.rmtree(os.path.join(data, "StudioProfiles"))
    print("CHECK the player's own slots 1 and 2 hold a run of %s" % args.adventure)


def main():
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("--game", required=True, help="the moddable game's player folder (legends.x86_64)")
    parser.add_argument("--port", type=int, default=47691)
    parser.add_argument("--adventure", default="forest")
    parser.add_argument("--seed", type=int, default=1234)
    parser.add_argument("--node", help="the node to jump to (default: woods1, else the run's first node with a quest)")
    parser.add_argument("--timeout", type=float, default=120)
    parser.add_argument("--graphics", action="store_true", help="render (the screenshot step; without it the game runs with -nographics and the screenshot step is left out)")
    parser.add_argument("--display", default=os.environ.get("STUDIO_CHECK_DISPLAY", ":199"), help="the private X display (an Xvfb) the game runs on, never the desktop's (default :199, or STUDIO_CHECK_DISPLAY)")
    parser.add_argument("--keep", action="store_true", help="keep the throwaway config folder")
    args = parser.parse_args()
    work = tempfile.mkdtemp(prefix="studio-profiles-check-")
    config, mods, logs = (os.path.join(work, d) for d in ("config", "mods", "logs"))
    for d in (config, mods, logs):
        os.makedirs(d)
    try:
        make_players_saves(args, config, mods, logs)
        data = os.path.join(config, PRODUCT)
        print("== the check")
        process = start(args.game, config, mods, args.port, os.path.join(logs, "game.log"), args.graphics, args.display)
        try:
            link = connect(args.port, args.timeout)
            link.ask("hello", program="studio-profiles-check", version="0")
            link.wait_state("the title", lambda s: s.get("place") == "title", args.timeout)
            time.sleep(6)
            before = hashes(data)
            print("CHECK the player's own files hashed: %s" % ", ".join(sorted(before)))
            link.ask("run", refused="notTestProfile", do="setGold", value=999)
            print("CHECK a run control is refused on the game's own profile")
            used = link.ask("profile", do="use", kind="saved", name="Ana test")
            link.wait_state("the atlas", lambda s: s.get("place") == "atlas", args.timeout)
            print("CHECK on the saved test profile (fresh: %s)" % used.get("fresh"))
            started = link.ask("goto", where="adventure", adventure=args.adventure, seed=args.seed)
            link.settle_map(args.timeout)
            link.ask("snapshot", do="take", name="first")
            profile = os.path.join(data, "StudioProfiles", "Ana test")
            first = layout(os.path.join(profile, "snapshots", "first.json"))
            link.ask("goto", where="adventure", adventure=args.adventure, seed=args.seed)
            link.wait_state("the map leaving", lambda s: s.get("place") != "map", args.timeout)
            link.settle_map(args.timeout)
            link.ask("snapshot", do="take", name="second")
            second = layout(os.path.join(profile, "snapshots", "second.json"))
            if first[:2] != second[:2] or not first[1]:
                fail("the seeded adventure laid out another map the second time")
            print("CHECK seed %s laid out the same map twice (%d quests on %s)" % (started.get("seed"), len(first[1]), first[0]))
            gold = link.ask("run", do="setGold", value=999)
            if gold["run"]["gold"] != 999:
                fail("the gold isn't 999: %s" % gold["run"])
            print("CHECK gold set to 999 (saved now: %s; the map's dialog holds the flow, so the game's next save, the jump's, takes it)" % gold.get("saved"))
            if args.graphics:
                shot = link.ask("screenshot", width=800, height=450)
                if not os.path.isfile(shot["file"]) or os.path.getsize(shot["file"]) < 1000:
                    fail("no screenshot at %s" % shot.get("file"))
                print("CHECK screenshot written: %s (%d bytes)" % (shot["file"], os.path.getsize(shot["file"])))
            start_node = link.state.get("node")
            nodes = [node for node, _ in first[1] if node not in (start_node, "OutOfScreen") and "-" not in node]
            target = args.node if args.node else ("woods1" if "woods1" in nodes else nodes[0])
            link.ask("goto", where="node", node=target)
            link.wait_state("the party on " + target, lambda s: s.get("node") == target and s.get("place") in ("map", "fight"), args.timeout)
            link.ask("snapshot", do="take", name="jumped")
            jumped = layout(os.path.join(profile, "snapshots", "jumped.json"))[2]
            if jumped["guildData"]["loot"] != 999 or jumped["mapSave"]["lastNodeVisited"] != target:
                fail("the test profile's save after the jump: gold %s, node %s" % (jumped["guildData"]["loot"], jumped["mapSave"]["lastNodeVisited"]))
            print("CHECK jumped to the node %s (from %s); the test profile's save has the party there and the gold 999" % (target, start_node))
            time.sleep(3)
            link.ask("profile", do="game")
            link.wait_state("the title", lambda s: s.get("place") == "title", args.timeout)
            time.sleep(6)
            after = hashes(data)
            if after != before:
                fail("the player's own files changed: %s" % sorted(k for k in set(before) | set(after) if before.get(k) != after.get(k)))
            print("CHECK back on the game's own profile: the player's own files byte for byte as they were")
            listed = link.ask("profile", do="list")
            if not any(p["name"] == "Ana test" and p["kind"] == "saved" for p in listed["profiles"]):
                fail("the saved profile isn't listed")
            print("CHECK the saved profile is kept: %s" % [p["name"] for p in listed["profiles"]])
        finally:
            stop(process)
        quit_hashes = hashes(data)
        changed = sorted(k for k in set(before) | set(quit_hashes) if before.get(k) != quit_hashes.get(k) and k != UNITY_PREFS)
        if changed:
            fail("the player's own files changed by the time the game quit: %s" % changed)
        print("CHECK after the game quit: the player's own files byte for byte as they were (but Unity's prefs, its session count, which every launch changes%s)" % (", changed" if before.get(UNITY_PREFS) != quit_hashes.get(UNITY_PREFS) else ""))
        exceptions = sum(1 for line in open(os.path.join(logs, "game.log"), errors="replace") if "Exception" in line)
        print("STUDIO PROFILES CHECK PASSED (exceptions in the game's log: %d)" % exceptions)
        return 0
    finally:
        if args.keep:
            print("kept: " + work)
        else:
            shutil.rmtree(work, ignore_errors=True)


if __name__ == "__main__":
    sys.exit(main())
