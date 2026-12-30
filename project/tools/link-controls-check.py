#!/usr/bin/env python3
"""Checks a running moddable game's play tests and fight controls over the link to Mod Studio
(docs/studio-link.md), as the program uses them; prints each check and exits 1 at the first that fails.

Default: a play test of combat_swampInvaders with Gerald at level 2 (a pick at level 2) and seed 7, the AI playing the
party at speed 4, pause, a step to the next turn, spawns, unit edits, unlimited, restartFight (the controls reset),
beat the enemies (won), leave; refusals at the title. --rooms: the two-room fixture mod (TestFixtures/ModsRooms/two-rooms
in the game's mods folder): nextRoom, noNextRoom, restartRoom, restartFight from the first room, leave.

Run the player windowless with a throwaway config: XDG_CONFIG_HOME=DIR legends.x86_64 -batchmode -nographics -dev
-studio-port PORT -mods MODS; then: tools/link-controls-check.py PORT DIR [--rooms]
"""
import glob
import json
import os
import socket
import sys
import time

PORT = int(sys.argv[1])
CONFIG = sys.argv[2]
ROOMS = "--rooms" in sys.argv[3:]
GERALD = "RLHumanGeraldLightSeekerLvl1"


class Link:
    def __init__(self):
        deadline = time.time() + 180
        while True:
            try:
                self.sock = socket.create_connection(("127.0.0.1", PORT), timeout=5)
                break
            except OSError:
                if time.time() > deadline:
                    fail("no game listening")
                time.sleep(1)
        self.sock.settimeout(0.2)
        self.buffer = b""
        self.next_id = 1
        self.state = {}

    def send(self, kind, **fields):
        request = dict(type=kind, id=self.next_id, **fields)
        self.next_id += 1
        self.sock.sendall((json.dumps(request) + "\n").encode())
        print(">>", json.dumps(request))
        return request["id"]

    def receive(self):
        try:
            data = self.sock.recv(65536)
            if not data:
                fail("the game closed the connection")
            self.buffer += data
        except socket.timeout:
            pass
        out = []
        while b"\n" in self.buffer:
            line, self.buffer = self.buffer.split(b"\n", 1)
            if line.strip():
                m = json.loads(line)
                if m.get("type") == "state":
                    self.state = m
                if m.get("type") not in ("problems",):
                    print("<<", json.dumps(m)[:400])
                out.append(m)
        return out

    def wait(self, what, match, timeout):
        deadline = time.time() + timeout
        while time.time() < deadline:
            for m in self.receive():
                if match(m):
                    return m
        fail("no %s within %d s" % (what, timeout))

    def ask(self, kind, timeout=30, refused=False, **fields):
        sent = self.send(kind, **fields)
        answer = self.wait("answer to " + kind, lambda m: m.get("id") == sent, timeout)
        if bool(answer.get("ok")) == refused:
            fail("%s: unexpected answer %s" % (kind, answer))
        return answer

    def settle(self, seconds):
        deadline = time.time() + seconds
        while time.time() < deadline:
            self.receive()


def fail(why):
    print("FAILED:", why)
    sys.exit(1)


def game_log():
    logs = sorted(glob.glob(os.path.join(CONFIG, "unity3d", "IronhideGameStudio", "*", "logs", "game-*.log")))
    if not logs:
        return ""
    with open(logs[-1], errors="replace") as f:
        return f.read()


def log_has(text, since):
    return text in game_log()[since:]


def log_size():
    return len(game_log())


def check(cond, what):
    if not cond:
        fail(what)
    print("CHECK", what)


def controls():
    link = Link()
    hello = link.ask("hello", program="controls-check", version="0")
    if hello["state"].get("place") != "title":
        link.wait("title", lambda m: m.get("type") == "state" and m.get("place") == "title", 180)
    check(link.ask("fightcontrol", refused=True, **{"do": "win"})["why"] == "notInFight", "fightcontrol refused at the title (notInFight)")
    check(link.ask("playtest", refused=True, encounter="combat_swampInvaders", party=[{"def": GERALD, "level": 4}])["why"] == "badLevel", "a level Gerald hasn't refused")
    party = [{"def": GERALD, "level": 2, "picks": {"2": ["gerald_glorious_swipe"]}}, "MinionRanger"]
    answer = link.ask("playtest", 60, encounter="combat_swampInvaders", party=party, seed=7)
    check(answer["seed"] == 7, "the seed used is answered")
    check(answer["party"][0]["rank"] == "RLHumanGeraldLightSeekerLvl2" and answer["party"][0]["abilities"] == ["shield_of_retribution", "gerald_glorious_swipe"], "Gerald at level 2 with his picks: %s" % answer["party"][0])
    link.wait("the fight going on", lambda m: m.get("type") == "state" and m.get("place") == "fight" and m.get("fighting") and m.get("testFight"), 180)
    check("RLHumanGeraldLightSeekerLvl2" in link.state.get("party", []), "the fight's party has Gerald's second rank")
    a = link.ask("fightcontrol", **{"do": "aiPlaysPlayer", "on": True})
    check(a["aiPlaysPlayer"], "the AI plays the player's side")
    a = link.ask("fightcontrol", **{"do": "speed", "value": 4})
    check(a["speed"] == 4, "speed 4")
    link.wait("round 2 (the AI playing both sides)", lambda m: m.get("type") == "state" and m.get("round", 0) >= 2, 240)
    check(True, "the fight went on to round %d with the AI playing the party" % link.state["round"])
    a = link.ask("fightcontrol", **{"do": "pause", "on": True})
    check(a["paused"], "paused")
    link.settle(1)
    round_paused = link.state.get("round")
    mark = log_size()
    link.settle(6)
    check(link.state.get("round") == round_paused and not log_has("used ", mark), "nothing happened while paused (round %s)" % round_paused)
    mark = log_size()
    a = link.ask("fightcontrol", **{"do": "step"})
    check(a["stepping"] and not a["paused"], "stepping")
    deadline = time.time() + 120
    while not log_has("studio: step done", mark):
        link.settle(0.5)
        if time.time() > deadline:
            fail("the step never paused at the next turn")
    check(True, "the step ran to the next turn's start and paused")
    link.settle(1)
    round_stepped = link.state.get("round")
    mark = log_size()
    link.settle(5)
    check(link.state.get("round") == round_stepped and not log_has("step done", mark), "still paused after the step (round %s)" % round_stepped)
    a = link.ask("fightcontrol", **{"do": "pause", "on": False})
    check(not a["paused"] and a["speed"] == 4, "unpaused at speed 4")
    link.ask("fightcontrol", **{"do": "aiPlaysPlayer", "on": False})
    link.ask("fightcontrol", **{"do": "speed", "value": 1})
    spawned = link.ask("spawn", **{"def": "OrcWarrior", "side": "enemy"})
    check(isinstance(spawned.get("unit"), int) and len(spawned.get("hex", [])) == 2, "spawned an orc: unit %s on hex %s" % (spawned.get("unit"), spawned.get("hex")))
    near = link.ask("spawn", **{"def": "Goblin", "side": "neutral", "control": "passive", "hex": spawned["hex"]})
    check(near["hex"] != spawned["hex"], "a goblin spawned next to it on %s" % near["hex"])
    link.ask("unit", unit=spawned["unit"], **{"do": "setHealth", "value": 1})
    link.ask("unit", unit=spawned["unit"], **{"do": "addStatus", "status": "mighty_endturn_trait_modifier_active", "turns": 2})
    link.ask("unit", unit=spawned["unit"], **{"do": "kill"})
    check(link.ask("unit", refused=True, unit=spawned["unit"], **{"do": "kill"})["why"] == "unitDead", "the orc is dead (a second kill refused)")
    a = link.ask("fightcontrol", **{"do": "unlimited", "on": True})
    check(a["unlimited"], "unlimited actions")
    link.ask("fightcontrol", **{"do": "restartFight"}, timeout=30)
    link.wait("the restarted fight going on", lambda m: m.get("type") == "fightStarted", 180)
    link.wait("the restarted fight going on", lambda m: m.get("type") == "state" and m.get("place") == "fight" and m.get("fighting"), 180)
    a = link.ask("fightcontrol", **{"do": "healAll"})
    check(not a["unlimited"] and not a["aiPlaysPlayer"] and not a["paused"] and a["speed"] == 1, "the controls were reset for the new fight")
    beaten = link.ask("fightcontrol", **{"do": "beatEnemies"})
    check(beaten["count"] > 0, "beat %d enemies" % beaten["count"])
    link.wait("the fight over", lambda m: m.get("type") == "state" and m.get("place") == "fight" and not m.get("fighting"), 60)
    deadline = time.time() + 60
    while not log_has("ended: combat_swampInvaders, the party won", 0):
        link.settle(0.5)
        if time.time() > deadline:
            fail("the fight wasn't won")
    check(True, "the fight ended won (its end waits for the continue arrow, as a test fight's does)")
    link.ask("leave", 30)
    link.wait("the title again", lambda m: m.get("type") == "state" and m.get("place") == "title", 180)
    check(link.ask("fightcontrol", refused=True, **{"do": "pause", "on": True})["why"] == "notInFight", "back at the title, refused again")
    check(log_has("studio: fightcontrol refused (notInFight): there's no fight going on", 0), "the refusal's English words are in the game log")
    print("CONTROLS CHECK PASSED")


def rooms():
    link = Link()
    hello = link.ask("hello", program="nextroom-check", version="0")
    if hello["state"].get("place") != "title":
        link.wait("title", lambda m: m.get("type") == "state" and m.get("place") == "title", 180)
    party = ["RLHumanGeraldLightSeekerLvl1", "MinionRanger", "MinionArcaneMage"]
    link.ask("playtest", 60, encounter=["kitRoomsQuestRoom1", "kitRoomsQuestRoom2"], party=party, seed=3)
    link.wait("room 1 going on", lambda m: m.get("type") == "state" and m.get("place") == "fight" and m.get("fighting") and m.get("room") == 1 and m.get("rooms") == 2, 180)
    check(True, "room 1 of 2 going on")
    link.ask("fightcontrol", **{"do": "nextRoom"})
    link.wait("room 2 going on", lambda m: m.get("type") == "state" and m.get("fighting") and m.get("room") == 2, 120)
    check(True, "next room: room 2 of 2 going on (the won room's continue arrow pressed)")
    check(link.ask("fightcontrol", refused=True, **{"do": "nextRoom"})["why"] == "noNextRoom", "no next room after the last")
    link.ask("fightcontrol", **{"do": "restartRoom"})
    link.wait("the room started again", lambda m: m.get("type") == "fightStarted", 120)
    started = link.wait("room 2 again", lambda m: m.get("type") == "state" and m.get("fighting") and m.get("encounter") == "kitRoomsQuestRoom2", 120)
    check(started.get("rooms") == 1, "restartRoom: the session from room 2 on (%s of %s)" % (started.get("room"), started.get("rooms")))
    link.ask("fightcontrol", **{"do": "restartFight"})
    again = link.wait("the fight from its first room", lambda m: m.get("type") == "state" and m.get("fighting") and m.get("rooms") == 2 and m.get("room") == 1, 180)
    check(True, "restartFight: the play test from its first room again")
    link.ask("leave", 30)
    link.wait("the title again", lambda m: m.get("type") == "state" and m.get("place") == "title", 180)
    print("NEXTROOM CHECK PASSED")


rooms() if ROOMS else controls()
