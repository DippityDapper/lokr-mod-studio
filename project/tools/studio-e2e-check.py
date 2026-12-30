#!/usr/bin/env python3
"""Replays, in a headless moddable game, the steps of Mod Studio's end-to-end run that the game got wrong
(docs/studio-link.md, "Waiting for a click"), checking each as fixed:

A fresh throwaway test profile's atlas: its unlock reveal is a context layer at once, show rosterHero is refused
waitsForClick (layer unlock) while it waits, cinematic skip closes it, show rosterHero then works, and the atlas opened
again reveals nothing. goto adventure (forest, seed 4242): the game log notes one run start, with that seed; the map's
comic and "Begin the adventure!" book are layers waiting for a click, playtest is refused waitsForClick while the book
waits, cinematic skip closes both, and the map then waits for the player (waiting true). playtest from that map: a
test fight; on the player's turn aim is answered after the context naming the ability aimed and its unit; units'
moves come as moved actions (from and to hexes [q, r]); fightcontrol win: fightEnded victory and the context's result
victory while the victory sign waits on its continue (a cinematic layer with continue and waitsForClick), which
cinematic skip presses. Exits 1 at the first check that fails, and unless the logs have no exceptions and no
"Screen position out of view frustum" lines.

Usage: tools/studio-e2e-check.py --game DIR [--port N] [--display :N] [--keep]
The game runs -batchmode with graphics on a private X display (an Xvfb, default :199), never the desktop's, with no
sound, its config and mods in a throwaway folder.
"""
import argparse
import glob
import importlib.util
import json
import os
import shutil
import tempfile
import time

HERE = os.path.dirname(os.path.abspath(__file__))
spec = importlib.util.spec_from_file_location("studio_link_check", os.path.join(HERE, "studio-link-check.py"))
slc = importlib.util.module_from_spec(spec)
spec.loader.exec_module(slc)
check, fail = slc.check, slc.fail
ENCOUNTER = "combat_caveWolves"


class Recorder(slc.Link):
    """The check's link, keeping every message it reads (answers, events, actions) in order."""

    def __init__(self, port, timeout):
        super().__init__(port, timeout)
        self.all = []

    def receive(self):
        out = super().receive()
        self.all += out
        return out

    def seen(self, match, since=0):
        return next((m for m in self.all[since:] if match(m)), None)

    def wait_seen(self, what, match, timeout, since=0):
        deadline = time.time() + timeout
        while time.time() < deadline:
            found = self.seen(match, since)
            if found:
                return found
            self.receive()
        fail("no %s within %d s" % (what, timeout))


def reveal(context):
    return next((l for l in context.get("layers", []) if l.get("class") == "UIUnlockReward"), None)


def waiting_layer(context):
    return next((l for l in context.get("layers", []) if l.get("waitsForClick")), None)


def atlas(link):
    used = link.ask("profile", do="use", kind="throwaway")
    check(used.get("fresh"), "profile use throwaway: a fresh profile")
    first = link.wait_context("the atlas's unlock reveal as a layer", lambda c: c.get("place") == "atlas" and reveal(c) is not None, 180)
    check(True, "the reveal is a layer as the atlas opens (waitsForClick %s)" % reveal(first).get("waitsForClick"))
    shown = link.wait_context("the reveal waiting for a click", lambda c: (reveal(c) or {}).get("waitsForClick"), 30)
    layer = reveal(shown)
    check(layer.get("heroes") or layer.get("adventures"), "the reveal waits for a click, revealing %s %s" % (layer.get("adventures"), layer.get("heroes")))
    hero = next(h["hero"] for h in shown["profile"]["roster"] if h.get("unlocked"))
    refused = link.ask("show", refused="waitsForClick", what="rosterHero", hero=hero)
    check(refused["whyValues"].get("layer") == "unlock", "show rosterHero refused waitsForClick (layer unlock) while the reveal waits")
    skipped = link.ask("cinematic", do="skip")
    check(skipped.get("skipped") == "unlock", "cinematic skip closes the reveal")
    link.wait_context("the reveal gone", lambda c: reveal(c) is None, 20)
    roster = link.ask("show", what="rosterHero", hero=hero)
    check(roster.get("hero") == hero, "show rosterHero %s works once the reveal is closed" % hero)
    link.wait_context("the roster showing the hero", lambda c: c.get("select", {}).get("rosterHero") == hero, 20)
    check(True, "the context says the roster shows " + hero)
    link.ask("goto", where="title")
    link.wait_context("the title", lambda c: c.get("place") == "title", 120)
    link.ask("goto", where="atlas")
    link.wait_context("the atlas again", lambda c: c.get("place") == "atlas" and "roster" in c.get("profile", {}), 120)
    link.settle(6)
    check(reveal(link.context) is None, "the atlas opened again reveals nothing (once per profile)")
    check(link.ask("show", what="rosterHero", hero=hero).get("ok"), "show rosterHero at once on the second visit")


def adventure(link):
    started = link.ask("goto", where="adventure", adventure="forest", seed=4242)
    check(started["seed"] == 4242, "goto adventure forest, seed 4242")
    link.wait_context("the map", lambda c: c.get("place") == "map", 180)
    kinds = []
    refused_on_book = None
    deadline = time.time() + 180
    while time.time() < deadline and not link.context.get("select", {}).get("waiting"):
        layer = waiting_layer(link.context)
        if layer is None:
            link.settle(0.5)
            continue
        kinds.append(layer["kind"])
        if layer["kind"] == "dialog" and refused_on_book is None:
            refused_on_book = link.ask("playtest", either=True, encounter=ENCOUNTER, party=[slc.GERALD])
        answer = link.ask("cinematic", either=True, do="skip")
        check(answer.get("ok") or answer.get("why") == "nothingToSkip", "cinematic skip on the map's %s: %s" % (layer["kind"], answer.get("skipped") or answer.get("why")))
        link.settle(1)
    check("comic" in kinds and "dialog" in kinds, "the map's comic and book were layers waiting for a click (%s)" % kinds)
    check(refused_on_book and refused_on_book.get("why") == "waitsForClick" and refused_on_book["whyValues"].get("layer") == "dialog", "playtest refused waitsForClick (layer dialog) while the book waits: %s" % (refused_on_book or {}).get("why"))
    check(link.context.get("select", {}).get("waiting"), "the map waits for the player after the book (waiting true)")
    check(link.ask("cinematic", either=True, do="skip").get("why") == "nothingToSkip", "nothing left to skip on the map")


def aim(link, unit):
    """Aims at a unit (the ability chosen now); the answer when it aimed, checking the context sent before it names the ability and the unit, else None."""
    sent = link.send("aim", unit=unit)
    start = len(link.all)
    answer = link.wait_seen("aim's answer", lambda m: m.get("id") == sent, 30, start)
    if not answer.get("ok"):
        return None
    got = link.all[start:link.all.index(answer)]
    before = [m for m in got if m.get("type") == "context"]
    check(before, "the context aim changed came before its answer")
    aiming = before[-1].get("select", {}).get("aiming", {})
    check(aiming.get("ability") == answer["ability"] and aiming.get("unit") == answer["unit"], "the context before aim's answer names %s aimed at %s: %s" % (answer["ability"], answer["unit"], aiming))
    return answer


def fight(link):
    answer = link.ask("playtest", 90, encounter=ENCOUNTER, party=[slc.GERALD, "MinionRanger"], seed=11)
    check(answer["seed"] == 11, "playtest from the map waiting for the player")
    link.wait("fightStarted", lambda m: m.get("type") == "fightStarted", 180)
    deadline = time.time() + 180
    while time.time() < deadline and not link.context.get("fight", {}).get("fighting"):
        if any(l.get("kind") == "cinematic" for l in link.context.get("layers", [])):
            link.ask("cinematic", either=True, do="skip")
        link.settle(1)
    check(link.context.get("fight", {}).get("fighting"), "the test fight goes on")
    aimed = None
    deadline = time.time() + 240
    while time.time() < deadline and aimed is None:
        context = link.context
        turn = context.get("select", {}).get("turn")
        units = {u["unit"]: u for u in context.get("fight", {}).get("units", [])}
        if turn and context["select"].get("input") and units.get(turn["unit"], {}).get("control") == "player":
            enemies = [u for u in units.values() if u["side"] == "enemy" and not u.get("dead")]
            for attempt in range(2):
                for enemy in enemies:
                    aimed = aim(link, enemy["unit"])
                    if aimed:
                        break
                if aimed or attempt:
                    break
                spawned = link.ask("spawn", **{"def": enemies[0]["def"], "side": "enemy"})
                link.settle(1)
                enemies = [{"unit": spawned["unit"]}]
            check(aimed, "on the player's turn an ability aimed at an enemy (one spawned next to the unit when none was in reach)")
        link.settle(0.3)
    check(aimed, "the player's turn came and aim worked")
    link.ask("fightcontrol", do="aiPlaysPlayer", on=True)
    link.ask("fightcontrol", do="speed", value=4)
    link.wait_seen("a moved action", lambda m: m.get("type") == "action" and m.get("kind") == "moved", 180)
    link.settle(3)
    moved = [m for m in link.all if m.get("type") == "action" and m.get("kind") == "moved"]
    check(moved, "units' moves come as moved actions (%d)" % len(moved))
    check(all(slc.is_hex(m.get("from")) and slc.is_hex(m.get("to")) and m["from"] != m["to"] and isinstance(m.get("unit"), int) for m in moved), "each moved action: the unit, from and to hexes [q, r]: %s" % moved[0])
    link.ask("fightcontrol", either=True, do="aiPlaysPlayer", on=False)
    link.ask("fightcontrol", either=True, do="speed", value=1)
    since = len(link.all)
    link.ask("fightcontrol", do="win")
    ended = link.wait_seen("fightEnded", lambda m: m.get("type") == "fightEnded", 60, since)
    check(ended.get("result") == "victory", "fightcontrol win: fightEnded with result victory")
    sign = link.wait_context("the victory sign waiting on its continue", lambda c: any(l.get("kind") == "cinematic" and l.get("continue") and l.get("waitsForClick") for l in c.get("layers", [])), 60)
    check(sign["fight"]["result"] == "victory", "the context's result victory at the victory sign (the result screen)")
    pressed = link.ask("cinematic", do="skip")
    check(pressed.get("skipped") == "fight", "cinematic skip presses the sign's continue")
    link.wait_context("the closing cinematic over", lambda c: not any(l.get("kind") == "cinematic" for l in c.get("layers", [])) and c.get("fight", {}).get("result") == "victory", 60)
    check(True, "the fight's result victory, its closing cinematic over")
    link.ask("leave", 30)
    link.wait_context("the title", lambda c: c.get("place") == "title", 180)
    back = link.ask("profile", 120, do="game")
    check(back["active"]["kind"] == "game", "back on the game's own profile")


def main():
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("--game", required=True, help="the moddable game's player folder (legends.x86_64)")
    parser.add_argument("--port", type=int, default=47697)
    parser.add_argument("--display", default=os.environ.get("STUDIO_CHECK_DISPLAY", ":199"), help="the private X display (an Xvfb), never the desktop's")
    parser.add_argument("--keep", action="store_true", help="keep the throwaway folder")
    args = parser.parse_args()
    work = tempfile.mkdtemp(prefix="studio-e2e-check-")
    config, mods, logs = (os.path.join(work, d) for d in ("config", "mods", "logs"))
    for d in (config, mods, logs):
        os.makedirs(d)
    player_log = os.path.join(logs, "player.log")
    process = slc.start(args.game, config, mods, args.port, player_log, True, args.display)
    try:
        link = Recorder(args.port, 180)
        link.ask("hello", program="studio-e2e-check", version="0")
        link.wait_context("the title", lambda c: c.get("place") == "title", 180)
        link.settle(6)
        atlas(link)
        adventure(link)
        fight(link)
    finally:
        slc.stop(process)
        game_logs = glob.glob(os.path.join(config, "unity3d", "IronhideGameStudio", "*", "logs", "game-*.log"))
        found = slc.exceptions([player_log] + game_logs)
        for line in found[:20]:
            print("EXCEPTION " + line[:300])
        frustum = 0
        starts = []
        for path in [player_log] + game_logs:
            if os.path.isfile(path):
                with open(path, errors="replace") as f:
                    for line in f:
                        frustum += "out of view frustum" in line
                        if path != player_log and "== run: started:" in line:
                            starts.append(line.strip())
        print("EXCEPTIONS %d, FRUSTUM %d, RUN STARTS %s" % (len(found), frustum, starts))
        if args.keep:
            print("kept: " + work)
        else:
            shutil.rmtree(work, ignore_errors=True)
    if found:
        fail("%d exceptions in the logs" % len(found))
    if frustum:
        fail("%d 'Screen position out of view frustum' lines in the logs" % frustum)
    forest = [s for s in starts if "started: forest" in s]
    check(len(forest) == 1 and forest[0].endswith("seed 4242"), "goto adventure noted one run start, with seed 4242: %s" % forest)
    print("STUDIO E2E CHECK PASSED")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
