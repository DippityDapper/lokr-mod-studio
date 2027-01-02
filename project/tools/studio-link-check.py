#!/usr/bin/env python3
"""Drives every request of the link to Mod Studio once over a real socket in a headless moddable game (protocol 7,
docs/studio-link.md), as the program uses them, and checks the protocol's rules on every answer and event.

At the title: hello (protocol 7), where, map refused (noRun), show atlas refused (notOnAtlas), mapStep refused (notTestProfile),
fightStep refused (notInFight),
show scenery refused (notOnMap), check, a broken line, an unknown request, the extension hooks (hooks with the
game's own MODS button, setOption and pressButton refused for unknown ones), the panels, commands and keys (commands
listing the developer menu, runCommand running the game's speed and refusing an unknown command and a fight's,
pressKey and show panel refused for unknown ones), and each fight, show and test-profile
request refused there; a play test (a level and a pick, seed 7) with the fight controls (the AI playing the party,
speed, pause, a step, a speed out of range), spawn, unit, show unitDetails, aim, fightStep (a Sleep played and
fightStepDone told; a bad one badStep, none needsStep), swap, restart, restartFight,
beatEnemies and leave; then a throwaway test profile: apply (a new hero laid over a mod, in the roster at once), show
rosterHero, unlock, show atlas, check (the forest), assign (the forest, seed 1234), unlock won and seen, show
adventureBrief, reload (the hero gone), goto adventure (seed 1234: runStarted and nodeReached told, map's quests the
ones assign laid out), mapStep (a wait played and mapStepDone told; a dialog step needsQuest, a bad one badStep), show
scenery refused (unknownScenery), cinematic, show node and heroDetails, answer, run, snapshot (take, list, restore), screenshot,
goto node, profile game; last the fight alias and leave.
Every answer must carry its request's own id; every refusal why (a code), whyValues (an object) and whyText (no words since protocol 3);
hexes [q, r]; the context's fight switches follow the controls. Exits 1 at the first rule broken or step not reached,
and unless the game's log and the player log have no exceptions.

Usage: tools/studio-link-check.py --game DIR [--port N] [--graphics] [--display :N] [--keep]
The game runs -batchmode on a private X display (an Xvfb, default :199), never the desktop's, with no sound, its
config and mods in a throwaway folder.
"""
import argparse
import glob
import json
import os
import re
import shutil
import signal
import socket
import subprocess
import sys
import tempfile
import time

HERE = os.path.dirname(os.path.abspath(__file__))
API = os.path.join(HERE, "..", "ExportedProject", "Assets", "Scripts", "Ironhide.Legends.Data", "Ironhide", "Legends", "Model", "Content", "ContentApiVersion.cs")
GERALD = "RLHumanGeraldLightSeekerLvl1"
MOD = "linkcheck"
HERO = "LinkCheckHero"
CODE = re.compile(r"^[a-z][A-Za-z]+$")
REQUESTS = ["hello", "where", "broken", "reload", "apply", "playtest", "fight", "fightcontrol", "unit", "spawn", "swap", "restart", "leave", "show", "aim", "answer", "profile", "goto", "run", "unlock", "snapshot", "cinematic", "screenshot", "hooks", "setOption", "pressButton", "commands", "runCommand", "pressKey", "map", "assign", "check"]
RUN_EVENTS = ("runStarted", "nodeReached", "runEnded", "mapStepDone", "fightStepDone")


def fail(why):
    print("FAILED: " + why, flush=True)
    sys.exit(1)


def check(cond, what):
    if not cond:
        fail(what)
    print("CHECK " + what, flush=True)


class Link:
    """The program's side: requests sent with ids, every message checked against the protocol's rules and kept."""

    def __init__(self, port, timeout):
        deadline = time.time() + timeout
        while True:
            try:
                self.sock = socket.create_connection(("127.0.0.1", port), timeout=5)
                break
            except OSError:
                if time.time() > deadline:
                    fail("no game listening on 127.0.0.1:%d" % port)
                time.sleep(1)
        self.sock.settimeout(0.2)
        self.buffer = b""
        self.next_id = 1
        self.state = {}
        self.context = {}
        self.driven = {}
        self.refusals = 0
        self.events = []

    def send_line(self, line):
        self.sock.sendall((line + "\n").encode("utf-8"))
        print(">>", line, flush=True)

    def send(self, request_type, **fields):
        request = dict(type=request_type, id=self.next_id, **fields)
        self.next_id += 1
        self.send_line(json.dumps(request))
        return request["id"]

    def receive(self):
        try:
            data = self.sock.recv(1 << 20)
            if not data:
                fail("the game closed the connection")
            self.buffer += data
        except socket.timeout:
            pass
        out = []
        while b"\n" in self.buffer:
            line, self.buffer = self.buffer.split(b"\n", 1)
            if not line.strip():
                continue
            message = json.loads(line.decode("utf-8"))
            kind = message.get("type")
            if kind == "state":
                self.state = message
            elif kind == "context":
                self.context = message
                rules_context(message)
            elif kind == "action":
                rules_action(message)
            elif kind in RUN_EVENTS:
                self.events.append(message)
            if kind not in ("problems", "context", "state", "action"):
                print("<<", json.dumps(message)[:500], flush=True)
            out.append(message)
        return out

    def wait(self, what, match, timeout):
        deadline = time.time() + timeout
        while time.time() < deadline:
            for message in self.receive():
                if match(message):
                    return message
        fail("no %s within %d s (state %s)" % (what, timeout, json.dumps(self.state)[:300]))

    def wait_context(self, what, match, timeout):
        if self.context and match(self.context):
            return self.context
        return self.wait(what, lambda m: m.get("type") == "context" and match(m), timeout)

    def ask(self, request_type, timeout=60, refused=None, either=False, **fields):
        """Sends a request; its answer (by its id), checked: ok, or refused with the code expected (refused: a code or a tuple of codes), or either with either=True."""
        sent = self.send(request_type, **fields)
        answer = self.wait("answer to " + request_type, lambda m: m.get("id") == sent and m.get("type") in (request_type, "broken"), timeout)
        return self.judge(request_type, answer, refused, either)

    def ask_line(self, line, refused):
        self.send_line(line)
        answer = self.wait("answer to a broken line", lambda m: m.get("type") == "broken", 30)
        return self.judge("broken", answer, refused, False)

    def judge(self, kind, answer, refused, either):
        self.driven[kind] = self.driven.get(kind, 0) + 1
        if not answer.get("ok"):
            rules_refusal(answer)
            self.refusals += 1
        if either:
            return answer
        codes = refused if isinstance(refused, tuple) else (refused,) if refused else ()
        if not codes and not answer.get("ok"):
            fail("%s refused: %s (%s)" % (kind, answer.get("why"), answer.get("whyText")))
        if codes and (answer.get("ok") or answer.get("why") not in codes):
            fail("%s should be refused with %s, got %s" % (kind, "/".join(codes), json.dumps(answer)[:400]))
        return answer

    def settle(self, seconds):
        deadline = time.time() + seconds
        while time.time() < deadline:
            self.receive()


def rules_refusal(answer):
    """Every refusal: why a code, whyValues an object, whyText the words (no protocol 1 words since protocol 3), no other id."""
    why = answer.get("why")
    if not isinstance(why, str) or not CODE.match(why):
        fail("a refusal's why isn't a reason code: " + json.dumps(answer)[:400])
    if not isinstance(answer.get("whyValues"), dict):
        fail("a refusal without whyValues: " + json.dumps(answer)[:400])
    if not answer.get("whyText") or "words" in answer:
        fail("a refusal without whyText, or with protocol 1's words: " + json.dumps(answer)[:400])


def is_hex(value):
    return isinstance(value, list) and len(value) == 2 and all(isinstance(v, int) for v in value)


def rules_context(context):
    """The context's hexes are [q, r]; its statuses name the status; its profile and fight switches are there."""
    fight = context.get("fight")
    if fight:
        for unit in fight.get("units", []):
            if "hex" in unit and not is_hex(unit["hex"]):
                fail("a unit's hex isn't [q, r]: " + json.dumps(unit))
            if not isinstance(unit.get("unit"), int):
                fail("a unit's unit isn't its runtime id: " + json.dumps(unit))
            for status in unit.get("statuses", []):
                if "status" not in status:
                    fail("a status without its id under status: " + json.dumps(unit))
        for switch in ("aiPlaysPlayer", "unlimited", "paused", "stepping", "speed", "timeScale"):
            if switch not in fight:
                fail("the context's fight has no " + switch)
    aiming = context.get("select", {}).get("aiming")
    if aiming and "hex" in aiming and not is_hex(aiming["hex"]):
        fail("the aiming hex isn't [q, r]: " + json.dumps(aiming))
    profile = context.get("profile")
    if profile and profile.get("kind") not in ("game", "throwaway", "saved"):
        fail("the context's profile kind: " + json.dumps(profile)[:200])


def rules_action(action):
    if action.get("kind") == "abilityUsed" and "hex" in action and not is_hex(action["hex"]):
        fail("an abilityUsed hex isn't [q, r]: " + json.dumps(action))
    if action.get("kind") == "moved" and not (is_hex(action.get("from")) and is_hex(action.get("to")) and isinstance(action.get("unit"), int)):
        fail("a moved action without its unit and from and to hexes [q, r]: " + json.dumps(action))


def start(game, config, mods, port, log, graphics, display):
    env = dict(os.environ, XDG_CONFIG_HOME=config, PULSE_SERVER="unix:/nonexistent", DISPLAY=display)
    env.pop("WAYLAND_DISPLAY", None)
    args = [os.path.join(game, "legends.x86_64"), "-batchmode"] + ([] if graphics else ["-nographics"]) + ["-dev", "-studio-port", str(port), "-mods", mods, "-logFile", log]
    return subprocess.Popen(args, cwd=game, env=env, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)


def stop(process):
    process.send_signal(signal.SIGTERM)
    try:
        process.wait(15)
    except subprocess.TimeoutExpired:
        process.kill()
        process.wait(15)


def make_mod(mods):
    """An empty mod (its mod.json naming the game's content API) the apply lays a hero over."""
    with open(API) as f:
        source = f.read()
    api = re.search(r"Major = (\d+)", source).group(1) + "." + re.search(r"Minor = (\d+)", source).group(1)
    os.makedirs(os.path.join(mods, MOD))
    with open(os.path.join(mods, MOD, "mod.json"), "w") as f:
        json.dump({"id": MOD, "version": "0.1.0", "gameApi": api}, f)


def hero_files():
    unit = {"characters": {HERO: {"base": "Hero", "levels": {HERO: {"UniqueId": HERO, "Name": "LINKHERO", "Model": "HumanGeraldLightSeeker", "MetaExo": "ExoSkeletonHumanGeraldLightSeeker_MetaDataAsset", "defaultSkill": "gerald_swing", "skillProgression": {"1": [], "2": [], "3": []}, "stats": {"health_max": 8}}}}}}
    return {"units/%s.json" % HERO: json.dumps(unit), "roster/%s.json" % HERO: json.dumps({"id": HERO, "locked": False})}


def at_title(link):
    hello = link.ask("hello", program="studio-link-check", version="0")
    check(hello.get("protocol") == 7 and "context" in hello and "state" in hello, "hello: protocol 7, with the state and the context")
    link.ask("mapStep", refused="notTestProfile", step={"wait": 1})
    link.ask("fightStep", refused="notInFight", step={"Sleep": 0.1})
    link.ask("show", refused="notOnMap", what="scenery", scenery="nothing", do="hide")
    link.ask("tavern", refused="notTestProfile", hero="x")
    link.ask("level", refused="notInFight", unit=1, level=2)
    link.wait_context("the title", lambda c: c.get("place") == "title", 180)
    where = link.ask("where")
    check(where["context"].get("place") == "title", "where: at the title")
    broken = link.ask_line("not json at all", "badRequest")
    check(broken["whyValues"].get("line") == "not json at all", "a broken line: badRequest with the line")
    check(link.ask("dance", refused="unknownRequest")["whyValues"].get("request") == "dance", "an unknown request: unknownRequest")
    link.ask("map", refused="noRun")
    check(link.ask("show", refused="notOnAtlas", what="atlas", atlas="main")["whyValues"].get("place") == "title", "show atlas at the title: notOnAtlas")
    checked = link.ask("check", either=True, what="atlas", atlas="main")
    check(checked.get("why") == "noProfile" or checked.get("report", {}).get("ok"), "check atlas main at the title: %s" % (checked.get("why") or "clean"))
    link.ask("check", refused="unknownWhat", what="dance")
    hooks = link.ask("hooks")["hooks"]
    check(any(b.get("button") == "game.mods" for b in hooks["buttons"]["mainMenu"]) and '"id"' not in json.dumps(hooks), "hooks: the game's own MODS button, every entry named by its kind")
    check(link.ask("setOption", refused="unknownOption", option="nobody.nothing", value=1)["whyValues"].get("option") == "nobody.nothing", "setOption of an unknown setting: unknownOption")
    check(link.ask("pressButton", refused="unknownButton", button="nobody.nothing")["whyValues"].get("button") == "nobody.nothing", "pressButton of an unknown button: unknownButton")
    listed = link.ask("commands")
    check(any(p.get("panel") == "game.dev" and len(p.get("sections", [])) >= 5 for p in listed["panels"]) and listed["place"] == "title" and '"id"' not in json.dumps({k: v for k, v in listed.items() if k != "id"}), "commands: the developer menu's sections at the title, every entry named by its kind")
    check(link.ask("runCommand", command="game.speed", args={"speed": 1})["result"] == "Game speed x1", "runCommand: the game's speed, its result's words")
    check(link.ask("runCommand", refused="unknownCommand", command="nobody.nothing")["whyValues"].get("command") == "nobody.nothing", "runCommand of an unknown command: unknownCommand")
    check(link.ask("runCommand", refused="notHere", command="game.winFight")["whyValues"].get("place") == "title", "runCommand of a fight's command at the title: notHere")
    check(link.ask("pressKey", refused="unknownKey", key="nobody.nothing")["whyValues"].get("key") == "nobody.nothing", "pressKey of an unknown key: unknownKey")
    check(link.ask("show", refused="unknownPanel", what="panel", panel="nobody.nothing")["whyValues"].get("panel") == "nobody.nothing", "show panel of an unknown panel: unknownPanel")
    link.ask("fightcontrol", refused="notInFight", do="win")
    link.ask("unit", refused="notInFight", unit=1, do="kill")
    link.ask("spawn", refused="notInFight", **{"def": "OrcWarrior"})
    link.ask("swap", refused="notInFight", **{"in": GERALD})
    link.ask("restart", refused="notInFight")
    link.ask("leave", refused="notTestFight")
    check(link.ask("show", refused="notOnMap", what="node", node="woods1")["whyValues"].get("place") == "title", "show refused with the place in whyValues")
    link.ask("aim", refused="notInFight", unit=1)
    link.ask("answer", refused="needsChoice")
    link.ask("answer", refused="noDialog", choice=0)
    for kind, fields in (("goto", {"where": "atlas"}), ("run", {"do": "setGold", "value": 1}), ("unlock", {"what": "hero", "hero": "x"}), ("snapshot", {"do": "list"}), ("cinematic", {"do": "skip"}), ("screenshot", {})):
        link.ask(kind, refused="notTestProfile", **fields)
    check(True, "every test-profile request refused on the game's own profile (notTestProfile)")
    listed = link.ask("profile", do="list")
    check(listed["active"].get("kind") == "game", "profile list: on the game's own profile")
    check(link.context.get("profile", {}).get("kind", "game") == "game", "the context's profile is the game's own")


def test_fight(link):
    party = [{"def": GERALD, "level": 2, "picks": {"2": ["gerald_glorious_swipe"]}}, "MinionRanger"]
    link.ask("playtest", refused="badLevel", encounter="combat_swampInvaders", party=[{"def": GERALD, "level": 4}])
    answer = link.ask("playtest", 60, encounter="combat_swampInvaders", party=party, seed=7)
    member = answer["party"][0]
    check(answer["seed"] == 7 and member["def"] == GERALD and member["rank"] == "RLHumanGeraldLightSeekerLvl2" and member["level"] == 2 and member["unit"] == GERALD and "gerald_glorious_swipe" in member["abilities"], "playtest: seed 7, Gerald as asked, his rank, level and abilities: %s" % member)
    started = link.wait("fightStarted", lambda m: m.get("type") == "fightStarted", 180)
    check(started.get("seed") == 7, "fightStarted carries the seed")
    context = link.wait_context("the fight going on", lambda c: c.get("place") == "fight" and c.get("fight", {}).get("fighting") and c.get("fight", {}).get("testFight"), 180)
    fight = context["fight"]
    check(fight.get("seed") == 7 and fight.get("playtest", {}).get("seed") == 7 and fight["playtest"]["party"][0]["rank"] == "RLHumanGeraldLightSeekerLvl2", "the context's fight: its seed and the play test asked")
    check(not fight["aiPlaysPlayer"] and fight["speed"] == 1 and not fight["paused"], "the context's fight switches off at the start")
    link.ask("fightcontrol", do="aiPlaysPlayer", on=True)
    link.wait_context("the AI playing the party in the context", lambda c: c.get("fight", {}).get("aiPlaysPlayer"), 10)
    check(True, "the context's aiPlaysPlayer follows the fight control")
    link.ask("fightcontrol", do="speed", value=4)
    link.wait_context("speed 4 in the context", lambda c: c.get("fight", {}).get("speed") == 4, 10)
    check(True, "the context's speed follows the fight control")
    bad = link.ask("fightcontrol", refused="badValue", do="speed", value=9)
    check(bad["whyValues"].get("max") == 4, "a speed out of range: badValue with min and max")
    link.ask("fightcontrol", do="pause", on=True)
    link.wait_context("paused in the context", lambda c: c.get("fight", {}).get("paused") and c["fight"].get("timeScale") == 0, 10)
    check(True, "paused: the context says so and the time scale is 0")
    step = link.ask("fightcontrol", do="step")
    check(step["stepping"], "a step goes on")
    link.ask("fightcontrol", do="pause", on=False)
    spawned = link.ask("spawn", **{"def": "OrcWarrior", "side": "enemy"})
    check(isinstance(spawned.get("unit"), int) and is_hex(spawned.get("hex")), "spawn: a runtime id and a hex [q, r]: %s %s" % (spawned.get("unit"), spawned.get("hex")))
    context = link.wait_context("the spawned orc in the context", lambda c: any(u.get("unit") == spawned["unit"] for u in c.get("fight", {}).get("units", [])), 20)
    orc = [u for u in context["fight"]["units"] if u["unit"] == spawned["unit"]][0]
    check(orc.get("hex") == spawned["hex"], "the context's hex of the orc is the spawn's [q, r] (%s)" % orc.get("hex"))
    link.ask("spawn", refused="unknownHex", **{"def": "OrcWarrior", "hex": [999, 999]})
    link.ask("spawn", refused="badHex", **{"def": "OrcWarrior", "hex": [1]})
    link.ask("unit", unit=spawned["unit"], do="setHealth", value=1)
    link.ask("unit", unit=spawned["unit"], do="addStatus", status="mighty_endturn_trait_modifier_active", turns=2)
    link.ask("unit", refused="unknownUnit", unit=99999, do="kill")
    link.ask("show", what="unitDetails", unit=spawned["unit"])
    link.ask("unit", unit=spawned["unit"], do="kill")
    link.wait_context("the orc dead (a unit whose turn it is dies once its turn has ended)", lambda c: all(u.get("dead") for u in c.get("fight", {}).get("units", []) if u.get("unit") == spawned["unit"]), 60)
    link.ask("unit", refused=("unitDead", "unknownUnit"), unit=spawned["unit"], do="kill")
    link.ask("fightcontrol", do="aiPlaysPlayer", on=False)
    link.ask("fightcontrol", do="speed", value=1)
    aim = None
    deadline = time.time() + 120
    while time.time() < deadline and aim is None:
        context = link.context
        turn = context.get("select", {}).get("turn")
        units = {u["unit"]: u for u in context.get("fight", {}).get("units", [])}
        if turn and context["select"].get("input") and units.get(turn["unit"], {}).get("control") == "player":
            enemies = [u for u in units.values() if u["side"] == "enemy" and not u.get("dead")]
            if enemies:
                aim = link.ask("aim", either=True, unit=enemies[0]["unit"])
                break
        link.settle(0.5)
    if aim is None:
        aim = link.ask("aim", either=True, unit=1)
    check(aim.get("ok") or aim.get("why") in ("cantReach", "notPlayersTurn", "cantUse", "unknownUnit"), "aim: %s" % ("aimed, chance %s, would hit %s" % (aim.get("chance"), aim.get("wouldHit")) if aim.get("ok") else "refused " + aim.get("why")))
    if aim.get("ok"):
        hexed = link.ask("aim", either=True, hex=[999, 999])
        check(hexed.get("why") == "unknownHex", "aim at a hex off the board: unknownHex")
    step = link.ask("fightStep", 40, step={"Sleep": 0.2})
    check(step["kind"] == "Sleep" and step["playing"] > 0, "fightStep Sleep: playing #%s" % step.get("playing"))
    if not any(e.get("type") == "fightStepDone" and e.get("playing") == step["playing"] for e in link.events):
        link.wait("fightStepDone", lambda m: m.get("type") == "fightStepDone" and m.get("playing") == step["playing"], 30)
    check(True, "fightStepDone told once the step played")
    bad = link.ask("fightStep", 40, refused="badStep", step={"NoSuchStep": []})
    check("NoSuchStep" in bad["whyValues"].get("problem", ""), "a step the binding can't read: badStep with its words")
    link.ask("fightStep", 40, refused="needsStep")
    link.ask("fightcontrol", do="aiPlaysPlayer", on=True)
    link.ask("fightcontrol", do="speed", value=4)
    gerald = [u for u in link.context.get("fight", {}).get("units", []) if u.get("def") == "RLHumanGeraldLightSeekerLvl2" and not u.get("dead")]
    swapped = link.ask("swap", unit=gerald[0]["unit"], **{"in": GERALD}) if gerald else link.ask("swap", **{"in": GERALD})
    check(swapped["in"] == GERALD and isinstance(swapped.get("was"), int), "swap by runtime id: was %s" % swapped.get("was"))
    link.wait("the replaced action", lambda m: m.get("type") == "action" and m.get("kind") in ("replaced", "revived"), 60)
    restarted = link.ask("restart")
    check(restarted.get("seed") == 7, "restart answers the test fight's seed")
    link.wait("the restarted fight", lambda m: m.get("type") == "fightStarted", 180)
    link.wait("the restarted fight going on", lambda m: m.get("type") == "context" and m.get("fight", {}).get("fighting"), 180)
    again = link.ask("fightcontrol", do="restartFight")
    check(again.get("seed") == 7, "restartFight answers the seed")
    link.wait("the fight again", lambda m: m.get("type") == "fightStarted", 180)
    link.wait("the fight going on again", lambda m: m.get("type") == "context" and m.get("fight", {}).get("fighting"), 180)
    beaten = link.ask("fightcontrol", do="beatEnemies")
    check(beaten["count"] > 0, "beatEnemies: %d" % beaten["count"])
    link.ask("leave", 30)
    link.wait_context("the title again", lambda c: c.get("place") == "title", 180)
    check(True, "left the test fight for the title")


def skip_until_quiet(link, timeout):
    deadline = time.time() + timeout
    nothing = 0
    while nothing < 2:
        if time.time() > deadline:
            fail("the map's comic or cinematic never ended")
        answer = link.ask("cinematic", either=True, do="skip")
        nothing = nothing + 1 if answer.get("why") == "nothingToSkip" else 0
        time.sleep(1)


def test_profile(link, graphics):
    used = link.ask("profile", do="use", kind="throwaway")
    check(used["active"] == {"kind": "throwaway", "name": "throwaway"}, "profile use throwaway")
    link.wait_context("the throwaway profile's atlas", lambda c: c.get("place") == "atlas" and c.get("profile", {}).get("kind") == "throwaway" and "roster" in c.get("profile", {}), 180)
    check(True, "the context's profile is the throwaway one")
    reveal = link.wait_context("the fresh profile's unlock reveal waiting for a click", lambda c: any(l.get("class") == "UIUnlockReward" and l.get("waitsForClick") for l in c.get("layers", [])), 60)
    link.ask("show", refused="waitsForClick", what="rosterHero", hero=reveal["profile"]["roster"][0]["hero"])
    check(link.ask("cinematic", do="skip").get("skipped") == "unlock", "the unlock reveal refuses show (waitsForClick) and is closed by cinematic skip")
    applied = link.ask("apply", mod=MOD, files=hero_files(), touched=[], removed=[])
    check(HERO in applied["refreshed"]["roster"], "apply: the new hero in the roster at once")
    link.wait_context("the mod overlaid in the context", lambda c: MOD in c.get("overlaid", []), 10)
    check(True, "the context lists the mod overlaid")
    link.ask("apply", refused="outsideMod", mod=MOD, files={"../x.json": "{}"})
    shown = link.ask("show", what="rosterHero", hero=HERO)
    check(shown.get("hero") == HERO, "show rosterHero (the new hero)")
    link.ask("show", refused="unknownHero", what="rosterHero", hero="NobodyAtAll")
    roster = link.context.get("profile", {}).get("roster", [])
    locked = [h["hero"] for h in roster if not h.get("unlocked")]
    target = locked[0] if locked else roster[0]["hero"]
    unlocked = link.ask("unlock", what="hero", hero=target)
    check(unlocked["unlocked"] and unlocked["hero"] == target, "unlock a hero by its kind's field (%s)" % target)
    page = link.ask("show", what="atlas", atlas="main")
    check(page["page"] == "main" and page["pages"][0] == "main", "show atlas main: its page, the pages %s" % page["pages"])
    check(link.ask("show", refused="unknownAtlas", what="atlas", atlas="nowhere")["whyValues"].get("pages") == page["pages"], "show atlas of no page: unknownAtlas with the pages")
    report = link.ask("check", what="adventure", adventure="forest")["report"]
    check(report["ok"] and report["subject"] == "adventure forest" and all(f["severity"] in ("error", "warning", "info") for f in report["findings"]), "check adventure forest: clean, %d finding(s)" % len(report["findings"]))
    layout = link.ask("assign", adventure="forest", seed=1234)
    check(layout["seed"] == 1234 and any(n["why"] == "forced" for n in layout["nodes"]) and all("order" in n for n in layout["nodes"]), "assign forest seed 1234: %d nodes, a forced one" % len(layout["nodes"]))
    link.ask("assign", refused="unknownAdventure", adventure="nowhere")
    won = link.ask("unlock", what="adventure", adventure="forest", won=True)
    check(won["won"] and won["unlocked"], "unlock forest won: noted won")
    unseen = link.ask("unlock", what="adventure", adventure="mountain", seen=False)
    check(unseen["unlocked"] and not unseen["seen"], "unlock mountain seen false: its unlock to show again")
    brief = link.ask("show", either=True, what="adventureBrief", adventure="forest")
    check(brief.get("ok") or brief.get("why") in ("locked", "busy", "waitsForClick"), "show adventureBrief forest: %s" % (brief.get("why") or "shown"))
    reloaded = link.ask("reload", 60, mod=MOD)
    check(reloaded["place"] in ("run", "title"), "reload: the mod read again from disk")
    link.wait_context("the hero gone from the roster", lambda c: all(h["hero"] != HERO for h in c.get("profile", {}).get("roster", [{"hero": HERO}])) and not c.get("overlaid"), 30)
    check(True, "the hero gone with the overlay")
    started = link.ask("goto", where="adventure", adventure="forest", seed=1234)
    check(started["seed"] == 1234, "goto adventure answers the seed")
    link.wait_context("the map", lambda c: c.get("place") == "map", 180)
    skip_until_quiet(link, 180)
    link.wait_context("the map waiting for the player once its comic and book are skipped", lambda c: c.get("select", {}).get("waiting"), 60)
    check(True, "the map waits for the player after cinematic skip closed its comic and book")
    context = link.wait_context("the run on the map", lambda c: c.get("run", {}).get("seed") == 1234, 30)
    run = context["run"]
    started = [e for e in link.events if e["type"] == "runStarted" and e.get("seed") == 1234]
    check(started and started[-1]["adventure"] == "forest" and started[-1]["map"] == layout["map"], "runStarted: forest, seed 1234, its map")
    check(any(e["type"] == "nodeReached" and e["node"] == started[-1]["node"] for e in link.events), "nodeReached: the start node %s" % started[-1]["node"])
    laid = link.ask("map", points=True)
    planned = {n["node"]: n["quest"] for n in layout["nodes"]}
    same = [n for n in laid["nodes"] if not n["visited"]]
    check(laid["seed"] == 1234 and same and all(planned.get(n["node"]) == n["quest"] for n in same) and all(len(r["points"]) >= 2 for r in laid["roads"]), "map: the quests assign laid out for seed 1234 on every node not visited yet (%d)" % len(same))
    check(run.get("inProgress") and all("def" in p and "abilities" in p for p in run["party"]) and all(isinstance(i, dict) for i in run["items"]), "the context's run: seed 1234, party with def and abilities")
    node = context.get("select", {}).get("node") or run.get("node")
    shown = link.ask("show", either=True, what="node", node=node)
    check(shown.get("ok") or shown.get("why") in ("mapBusy", "busy"), "show node %s: %s" % (node, shown.get("why") or "shown"))
    hero = run["party"][0]["hero"]
    details = link.ask("show", either=True, what="heroDetails", hero=hero)
    check(details.get("ok") or details.get("why") in ("mapBusy", "busy", "cantReach"), "show heroDetails %s: %s" % (hero, details.get("why") or "shown"))
    gold = link.ask("run", do="setGold", value=999)
    check(gold["run"]["gold"] == 999 and gold["run"]["seed"] == 1234, "run setGold: the run as the context gives it")
    link.ask("run", refused="badValue", do="setGold", value=-1)
    step = link.ask("mapStep", step={"wait": 0.2})
    check(step["kind"] == "wait" and step["playing"] > 0, "mapStep wait: playing #%s" % step.get("playing"))
    if not any(e.get("type") == "mapStepDone" and e.get("playing") == step["playing"] for e in link.events):
        link.wait("mapStepDone", lambda m: m.get("type") == "mapStepDone" and m.get("playing") == step["playing"], 30)
    check(True, "mapStepDone told once the step played")
    link.ask("mapStep", refused="needsQuest", step={"showDialog": "intro"})
    link.ask("mapStep", refused="badStep", step={"camera": {"zoom": -1}})
    nope = link.ask("show", refused="unknownScenery", what="scenery", scenery="nothing", do="hide")
    check(isinstance(nope["whyValues"].get("pieces"), list), "show scenery of no piece: unknownScenery with the map's pieces")
    link.ask("snapshot", do="take", name="s1")
    listed = link.ask("snapshot", do="list")
    check(any(s["name"] == "s1" for s in listed["snapshots"]), "snapshot take and list")
    if graphics:
        shot = link.ask("screenshot", width=640, height=360)
        check(os.path.isfile(shot["file"]) and os.path.getsize(shot["file"]) > 1000, "screenshot written: " + shot["file"])
    else:
        link.ask("screenshot", refused="badSize", width=10)
    link.ask("cinematic", refused=("unknownQuest", "mapBusy"), do="play", quest="NoQuestAtAll")
    dialogs = [l for l in link.context.get("layers", []) if l.get("kind") == "dialog" and l.get("answers", 0) > 0]
    answered = link.ask("answer", either=True, choice=0)
    check(answered.get("ok") or answered.get("why") in ("noDialog", "notEnabled", "busy", "unknownAnswer"), "answer: %s" % ("answered, at %s" % answered.get("node") if answered.get("ok") else answered.get("why")) + (" (a dialog was open)" if dialogs else ""))
    link.settle(2)
    restored = link.ask("snapshot", do="restore", name="s1")
    check(restored["hasRun"], "snapshot restore: hasRun")
    link.wait("the map after the restore", lambda m: m.get("type") == "context" and m.get("place") == "map", 180)
    skip_until_quiet(link, 120)
    jumped = link.ask("goto", either=True, where="node", node="woods1")
    check(jumped.get("ok") or jumped.get("why") in ("mapBusy", "unknownNode"), "goto node woods1: %s" % (jumped.get("why") or "jumped"))
    time.sleep(3)
    back = link.ask("profile", 120, do="game")
    check(back["active"]["kind"] == "game", "profile game")
    link.wait_context("the title on the game's own profile", lambda c: c.get("place") == "title" and c.get("profile", {}).get("kind", "game") == "game", 180)
    check(True, "back on the game's own profile at the title")


def fight_alias(link):
    answer = link.ask("fight", 60, encounter="combat_swampInvaders", party=[GERALD], seed=3)
    check(answer["party"] == [GERALD] and answer["seed"] == 3, "fight (protocol 1's alias): unit ids and the seed")
    link.wait_context("the fight", lambda c: c.get("fight", {}).get("fighting"), 180)
    link.ask("leave", 30)
    link.wait_context("the title", lambda c: c.get("place") == "title", 180)


def exceptions(paths):
    found = []
    for path in paths:
        if os.path.isfile(path):
            with open(path, errors="replace") as f:
                found += [path + ": " + line.strip() for line in f if "Exception" in line]
    return found


def main():
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("--game", required=True, help="the moddable game's player folder (legends.x86_64)")
    parser.add_argument("--port", type=int, default=47693)
    parser.add_argument("--timeout", type=float, default=180)
    parser.add_argument("--graphics", action="store_true", help="render (a real screenshot; without it -nographics, the screenshot refused for its size)")
    parser.add_argument("--display", default=os.environ.get("STUDIO_CHECK_DISPLAY", ":199"), help="the private X display (an Xvfb), never the desktop's")
    parser.add_argument("--keep", action="store_true", help="keep the throwaway folder")
    args = parser.parse_args()
    work = tempfile.mkdtemp(prefix="studio-link-check-")
    config, mods, logs = (os.path.join(work, d) for d in ("config", "mods", "logs"))
    for d in (config, mods, logs):
        os.makedirs(d)
    make_mod(mods)
    player_log = os.path.join(logs, "player.log")
    process = start(args.game, config, mods, args.port, player_log, args.graphics, args.display)
    try:
        link = Link(args.port, args.timeout)
        at_title(link)
        test_fight(link)
        test_profile(link, args.graphics)
        fight_alias(link)
        missing = [r for r in REQUESTS if r not in link.driven]
        check(not missing, "every request driven at least once (%d answers, %d refusals checked); missing: %s" % (sum(link.driven.values()), link.refusals, missing))
    finally:
        stop(process)
        game_logs = glob.glob(os.path.join(config, "unity3d", "IronhideGameStudio", "*", "logs", "game-*.log"))
        found = exceptions([player_log] + game_logs)
        for line in found[:20]:
            print("EXCEPTION " + line[:300])
        print("EXCEPTIONS %d (player log and game log)" % len(found))
        if args.keep:
            print("kept: " + work)
        else:
            shutil.rmtree(work, ignore_errors=True)
    if found:
        fail("%d exceptions in the logs" % len(found))
    print("STUDIO LINK CHECK PASSED")
    return 0


if __name__ == "__main__":
    sys.exit(main())
