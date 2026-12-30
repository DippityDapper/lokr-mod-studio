#!/usr/bin/env python3
"""Checks, in a headless moddable game, the game-side fixes from the real-player play test of 2026-12-24
(docs/studio-link.md), with a fixture mod whose hero breaks what the play test broke:

A mod hero made from Gerald ("Swamp Test"'s Bog Knight) with a second level 1 choice, an always-on trait among its
level 2 choices and no lore: show rosterHero opens it in the atlas's hero room (A25, C12) and developer mode's problems
name the trait under the mod; on a new forest run with it in the party, the map's book is a dialog layer whose replies
carry their index, words and availability (C17), and show heroDetails opens it on the map (C18). A test fight asked to
start quick (B46) reaches the party's first turn with no skip from the program, the game at its own speed then; win's
victory sign pressed, leave takes it to the title (C7); a lost test fight's defeat sign pressed, leave too; no
ACHIEVEMENT-INCREMENT line is logged during either test fight (C8). Exits 1 at the first check that fails, and unless
the logs have no exceptions.

Usage: tools/playtest-fixes-check.py --game DIR [--port N] [--display :N] [--keep]
The game runs -batchmode with graphics on a private X display (an Xvfb, default :199), never the desktop's, with no
sound, its config and mods in a throwaway folder.
"""
import argparse
import glob
import importlib.util
import json
import os
import re
import shutil
import tempfile
import time

HERE = os.path.dirname(os.path.abspath(__file__))
spec = importlib.util.spec_from_file_location("studio_link_check", os.path.join(HERE, "studio-link-check.py"))
slc = importlib.util.module_from_spec(spec)
spec.loader.exec_module(slc)
check, fail = slc.check, slc.fail
ENCOUNTER = "combat_caveWolves"
MOD = "swamp-test"
HERO = "BogKnight"
TRAIT = "mighty_endturn_trait"


def make_mod(mods):
    """The fixture mod: Bog Knight, a hero on the Hero base drawn as Gerald, a second level 1 choice, a trait as a level 2 choice, no lore."""
    with open(slc.API) as f:
        source = f.read()
    api = re.search(r"Major = (\d+)", source).group(1) + "." + re.search(r"Minor = (\d+)", source).group(1)
    root = os.path.join(mods, MOD)
    for folder in ("units", "roster", "strings"):
        os.makedirs(os.path.join(root, folder))
    with open(os.path.join(root, "mod.json"), "w") as f:
        json.dump({"id": MOD, "name": "Swamp Test", "version": "0.1.0", "gameApi": api}, f)
    level = {"UniqueId": HERO, "Name": "BOG_KNIGHT", "Model": "HumanGeraldLightSeeker", "MetaExo": "ExoSkeletonHumanGeraldLightSeeker_MetaDataAsset",
             "cinematicTags": "Hero|Legend|GoodLegend|Male|ct_legend|ct_holy|ct_might", "AttackType": "PHYSICAL", "Icon": "Asst_Banner_Lightseeker",
             "stats": {"level": 1, "health_max": 9, "armor_max": 10, "baseDamage": 6, "walkSpeed": 2},
             "skills": ["gerald_ajaxs_blessing", "mighty_endturn_trait"],
             "skillProgression": {"1": ["shield_of_retribution", "gerald_divine_blade"], "2": [TRAIT, "gerald_glorious_swipe", "gerald_avenging_blade"], "3": ["gerald_martyrs_prayer", "gerald_martyrs_inspiration", "gerald_rally"]},
             "defaultSkill": "gerald_swing", "states": {"LEGEND": 1}, "nextLevelArchetype": HERO + "Lvl2"}
    second = {"stats": {"level": 2, "health_max": 10, "armor_max": 10, "baseDamage": 6, "walkSpeed": 2}, "nextLevelArchetype": HERO + "Lvl3"}
    third = {"stats": {"level": 3, "health_max": 11, "armor_max": 10, "baseDamage": 7, "walkSpeed": 2}}
    with open(os.path.join(root, "units", HERO + ".json"), "w") as f:
        json.dump({"characters": {HERO: {"base": "Hero", "levels": {HERO: level, HERO + "Lvl2": second, HERO + "Lvl3": third}}}}, f)
    with open(os.path.join(root, "roster", HERO + ".json"), "w") as f:
        json.dump({"id": HERO, "legend": True, "locked": False}, f)
    with open(os.path.join(root, "strings", "en.json"), "w") as f:
        json.dump({"UNIT_BOG_KNIGHT_NAME_0001": "Bog Knight"}, f)


def achievement_lines(log):
    with open(log, errors="replace") as f:
        return sum(1 for line in f if "ACHIEVEMENT-INCREMENT" in line)


def atlas(link):
    link.ask("profile", do="use", kind="throwaway")
    link.wait_context("the atlas", lambda c: c.get("place") == "atlas" and "roster" in c.get("profile", {}), 180)
    deadline = time.time() + 60
    while time.time() < deadline:
        link.settle(2)
        if link.ask("cinematic", either=True, do="skip").get("why") == "nothingToSkip" and not any(l.get("waitsForClick") for l in link.context.get("layers", [])):
            break
    check(any(h["hero"] == HERO for h in link.context["profile"]["roster"]), "the fixture mod's hero is on the roster")
    shown = link.ask("show", 60, what="rosterHero", hero=HERO)
    check(shown.get("hero") == HERO, "show rosterHero opens the mod hero with a trait as a level choice (A25)")
    link.wait_context("the room showing it", lambda c: c.get("select", {}).get("rosterHero") == HERO, 30)
    problems = link.wait_seen("the problems naming the trait under the mod", lambda m: m.get("type") == "problems" and any(p.get("mod") == MOD and TRAIT in p.get("text", "") for p in m.get("problems", [])), 30)
    named = next(p for p in problems["problems"] if p.get("mod") == MOD and TRAIT in p.get("text", ""))
    check(True, "developer mode's problems name it under %s: %s" % (MOD, named["text"][:160]))


def adventure(link):
    link.ask("goto", where="adventure", adventure="forest", seed=4242, party=[HERO])
    link.wait_context("the map", lambda c: c.get("place") == "map", 180)
    replies_seen = None
    deadline = time.time() + 180
    while time.time() < deadline and not link.context.get("select", {}).get("waiting"):
        layer = next((l for l in link.context.get("layers", []) if l.get("waitsForClick")), None)
        if layer is None:
            link.settle(0.5)
            continue
        if layer["kind"] == "dialog":
            replies = layer.get("replies")
            check(isinstance(replies, list), "the book's dialog layer carries replies: %s" % json.dumps(layer))
            for reply in replies:
                check(isinstance(reply.get("index"), int) and reply.get("text") and "<" not in reply["text"] and isinstance(reply.get("available"), bool), "a reply: its index, words and availability: %s" % reply)
            if replies and not replies_seen:
                replies_seen = replies
        link.ask("cinematic", either=True, do="skip")
        link.settle(1)
    check(replies_seen, "a book with a reply showed (C17): %s" % json.dumps(replies_seen))
    check(link.context.get("select", {}).get("waiting"), "the map waits for the player")
    shown = link.ask("show", 60, what="heroDetails", hero=HERO)
    check(shown.get("ok"), "show heroDetails opens the mod hero with a second level 1 choice on the map (C18)")
    link.settle(2)


def players_turn(context):
    turn = context.get("select", {}).get("turn")
    units = {u["unit"]: u for u in context.get("fight", {}).get("units", [])}
    return bool(turn and context["select"].get("input") and units.get(turn["unit"], {}).get("control") == "player" and units[turn["unit"]].get("side") == "player")


def quick_fight(link, log):
    before = achievement_lines(log)
    started = time.time()
    answer = link.ask("playtest", 90, encounter=ENCOUNTER, party=["RLHumanGeraldLightSeekerLvl1"], seed=11, quickStart=True)
    check(answer.get("quickStart") is True, "playtest with quickStart answers it starts quick")
    link.wait("fightStarted", lambda m: m.get("type") == "fightStarted", 180)
    fastest = 0
    deadline = time.time() + 240
    while time.time() < deadline and not players_turn(link.context):
        fastest = max(fastest, link.context.get("fight", {}).get("timeScale", 0))
        link.settle(0.25)
    check(players_turn(link.context), "the party's first turn came with no skip from the program, %.0f s after playtest (B46)" % (time.time() - started))
    link.settle(1)
    check(link.context["fight"].get("timeScale") == 1, "the game at its own speed on the party's turn (fastest seen %s)" % fastest)
    since = len(link.all)
    link.ask("fightcontrol", do="win")
    ended = link.wait_seen("fightEnded", lambda m: m.get("type") == "fightEnded", 60, since)
    check(ended.get("result") == "victory", "win: fightEnded victory")
    link.wait_context("the victory sign", lambda c: any(l.get("kind") == "cinematic" and l.get("waitsForClick") for l in c.get("layers", [])), 60)
    check(link.ask("cinematic", do="skip").get("skipped") == "fight", "the victory sign pressed")
    link.wait_context("the battlefield with its result", lambda c: not any(l.get("kind") == "cinematic" for l in c.get("layers", [])) and c.get("fight", {}).get("result") == "victory", 60)
    link.settle(3)
    check(link.context.get("place") == "fight" and link.context["fight"].get("testFight"), "the test fight stays on its battlefield with its result")
    left = link.ask("leave", 30)
    check(left.get("ok"), "leave after the victory sign (C7)")
    link.wait_context("the title", lambda c: c.get("place") == "title", 180)
    check(achievement_lines(log) == before, "no achievement moved during the test fight (C8): %d new ACHIEVEMENT-INCREMENT lines" % (achievement_lines(log) - before))


def lost_fight(link, log):
    before = achievement_lines(log)
    link.ask("playtest", 90, encounter=ENCOUNTER, party=["RLHumanGeraldLightSeekerLvl1"], seed=12, quickStart=True)
    link.wait("fightStarted", lambda m: m.get("type") == "fightStarted", 180)
    link.wait_context("the fight going on", lambda c: c.get("fight", {}).get("fighting"), 240)
    since = len(link.all)
    link.ask("fightcontrol", do="lose")
    ended = link.wait_seen("fightEnded", lambda m: m.get("type") == "fightEnded", 90, since)
    check(ended.get("result") == "defeat", "lose: fightEnded defeat")
    deadline = time.time() + 90
    pressed = False
    while time.time() < deadline:
        layers = link.context.get("layers", [])
        if any(l.get("kind") == "cinematic" and l.get("waitsForClick") for l in layers):
            pressed = link.ask("cinematic", either=True, do="skip").get("skipped") == "fight" or pressed
        elif pressed and not any(l.get("kind") == "cinematic" for l in layers):
            break
        link.settle(1)
    check(pressed and link.context.get("fight", {}).get("result") == "defeat", "the defeat sign pressed, the result defeat")
    link.settle(3)
    left = link.ask("leave", 30)
    check(left.get("ok"), "leave after the defeat sign (C7)")
    link.wait_context("the title", lambda c: c.get("place") == "title", 180)
    check(achievement_lines(log) == before, "no achievement moved during the lost test fight (C8)")


def main():
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("--game", required=True, help="the moddable game's player folder (legends.x86_64)")
    parser.add_argument("--port", type=int, default=47698)
    parser.add_argument("--display", default=os.environ.get("STUDIO_CHECK_DISPLAY", ":199"), help="the private X display (an Xvfb), never the desktop's")
    parser.add_argument("--keep", action="store_true", help="keep the throwaway folder")
    args = parser.parse_args()
    work = tempfile.mkdtemp(prefix="playtest-fixes-check-")
    config, mods, logs = (os.path.join(work, d) for d in ("config", "mods", "logs"))
    for d in (config, mods, logs):
        os.makedirs(d)
    make_mod(mods)
    player_log = os.path.join(logs, "player.log")
    process = slc.start(args.game, config, mods, args.port, player_log, True, args.display)
    found = []
    try:
        e2e_spec = importlib.util.spec_from_file_location("studio_e2e_check", os.path.join(HERE, "studio-e2e-check.py"))
        e2e = importlib.util.module_from_spec(e2e_spec)
        e2e_spec.loader.exec_module(e2e)
        link = e2e.Recorder(args.port, 180)
        link.ask("hello", program="playtest-fixes-check", version="0")
        link.wait_context("the title", lambda c: c.get("place") == "title", 180)
        link.settle(6)
        atlas(link)
        adventure(link)
        quick_fight(link, player_log)
        lost_fight(link, player_log)
    finally:
        slc.stop(process)
        game_logs = glob.glob(os.path.join(config, "unity3d", "IronhideGameStudio", "*", "logs", "game-*.log"))
        found = slc.exceptions([player_log] + game_logs)
        for line in found[:20]:
            print("EXCEPTION " + line[:300])
        print("EXCEPTIONS %d" % len(found))
        if args.keep:
            print("kept: " + work)
        else:
            shutil.rmtree(work, ignore_errors=True)
    if found:
        fail("%d exceptions in the logs" % len(found))
    print("PLAYTEST FIXES CHECK PASSED")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
