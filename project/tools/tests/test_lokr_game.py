"""The no-Unity builder (tools/lokr-game.py): finding the game through Steam's library folders, the Steam launch option
written into a user's localconfig.vdf (only that line changed, the game's block made when missing, removed again, another
mod's option left alone, refused while Steam runs; in developer mode or not, and which it is), the Linux launch wrapper
swapping the game's legends.exe for the copy's in the command Steam gives, where the copy's own bundle (lokr-modding) is
taken from, and Mod Studio in the copy: where its package is found, its data folder linked to the game's (its own files
copied), when the studio step runs again, its launchers, desktop entry and shortcuts; the prebuilt tools the installer
carries (--tools: the data tool and lokr-csc run with the .NET runtime), the uninstall command (Play put back only for this
workspace, its shortcuts and files removed, the mods kept) and Mod Studio's icon written over its program's.

Usage: python3 -m unittest discover -s tools/tests (tools/proof.sh runs it first)
"""
import importlib.util
import os
import subprocess
import sys
import tempfile
import unittest
from unittest import mock

HERE = os.path.dirname(os.path.abspath(__file__))
SPEC = importlib.util.spec_from_file_location("lokr_game", os.path.join(os.path.dirname(HERE), "lokr-game.py"))
GAME = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(GAME)

LOCALCONFIG = '''"UserLocalConfigStore"
{
\t"Software"
\t{
\t\t"Valve"
\t\t{
\t\t\t"Steam"
\t\t\t{
\t\t\t\t"apps"
\t\t\t\t{
\t\t\t\t\t"620"
\t\t\t\t\t{
\t\t\t\t\t\t"LaunchOptions"\t\t"-novid"
\t\t\t\t\t}
\t\t\t\t\t"1904860"
\t\t\t\t\t{
\t\t\t\t\t\t"LastPlayed"\t\t"1797415061"
\t\t\t\t\t\t"cloud"
\t\t\t\t\t\t{
\t\t\t\t\t\t\t"last_sync_state"\t\t"synchronized"
\t\t\t\t\t\t}
\t\t\t\t\t\t"Playtime"\t\t"120"
\t\t\t\t\t}
\t\t\t\t}
\t\t\t}
\t\t}
\t}
\t"friends"
\t{
\t\t"name {braces} \\"quoted\\""\t\t"x"
\t}
}
'''


def write(path, text):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w") as f:
        f.write(text)


class LaunchOptionTests(unittest.TestCase):
    def test_set_replace_and_remove_change_only_that_line(self):
        option = '"/home/p/LoKR Moddable/steam-launch.sh" %command%'
        on = GAME.edit_launch_option(LOCALCONFIG, option)
        self.assertEqual(GAME.current_launch_option(on), option)
        self.assertIn('"LaunchOptions"\t\t"\\"/home/p/LoKR Moddable/steam-launch.sh\\" %command%"', on)
        self.assertEqual(on.replace('\t\t\t\t\t\t"LaunchOptions"\t\t"\\"/home/p/LoKR Moddable/steam-launch.sh\\" %command%"\n', ""), LOCALCONFIG)
        self.assertIn('"620"\n\t\t\t\t\t{\n\t\t\t\t\t\t"LaunchOptions"\t\t"-novid"', on)
        again = GAME.edit_launch_option(on, "other %command%")
        self.assertEqual(GAME.current_launch_option(again), "other %command%")
        self.assertEqual(again.count("LaunchOptions"), 2)
        self.assertEqual(GAME.edit_launch_option(on, None), LOCALCONFIG)
        self.assertEqual(GAME.edit_launch_option(LOCALCONFIG, None), LOCALCONFIG)

    def test_game_block_made_when_missing(self):
        text = LOCALCONFIG.replace('"1904860"', '"999"')
        self.assertIsNone(GAME.current_launch_option(text))
        on = GAME.edit_launch_option(text, "x %command%")
        self.assertEqual(GAME.current_launch_option(on), "x %command%")
        self.assertIsNotNone(GAME.game_block(on))
        self.assertEqual(GAME.current_launch_option(GAME.edit_launch_option(on, None)), None)

    def test_game_block_made_in_an_empty_apps_block_keeps_its_indentation(self):
        text = '"UserLocalConfigStore"\n{\n\t"Software"\n\t{\n\t\t"Valve"\n\t\t{\n\t\t\t"Steam"\n\t\t\t{\n\t\t\t\t"apps"\n\t\t\t\t{\n\t\t\t\t}\n\t\t\t}\n\t\t}\n\t}\n}\n'
        on = GAME.edit_launch_option(text, "x %command%")
        self.assertIn('\t\t\t\t{\n\t\t\t\t\t"1904860"\n\t\t\t\t\t{\n\t\t\t\t\t\t"LaunchOptions"\t\t"x %command%"\n\t\t\t\t\t}\n\t\t\t\t}\n\t\t\t}', on)
        self.assertEqual(GAME.current_launch_option(on), "x %command%")

    def test_windows_path_escaped(self):
        option = '"C:\\Users\\p\\LoKR Moddable\\game\\legends.exe" %command%'
        on = GAME.edit_launch_option(LOCALCONFIG, option)
        self.assertIn('"\\"C:\\\\Users\\\\p\\\\LoKR Moddable\\\\game\\\\legends.exe\\" %command%"', on)
        self.assertEqual(GAME.current_launch_option(on), option)

    def test_set_launch_option_per_user_keeps_a_backup_and_others_option(self):
        with tempfile.TemporaryDirectory() as steam:
            mine = os.path.join(steam, "userdata", "111", "config", "localconfig.vdf")
            other = os.path.join(steam, "userdata", "222", "config", "localconfig.vdf")
            write(mine, LOCALCONFIG)
            write(other, GAME.edit_launch_option(LOCALCONFIG, "-someoneelse"))
            write(os.path.join(steam, "userdata", "0", "config", "localconfig.vdf"), LOCALCONFIG)
            with mock.patch.object(GAME, "steam_running", return_value=False):
                self.assertTrue(GAME.set_launch_option(steam, "lokr %command%", True))
                self.assertEqual(GAME.current_launch_option(open(mine).read()), "lokr %command%")
                self.assertEqual(open(mine + ".lokr-backup").read(), LOCALCONFIG)
                self.assertEqual(GAME.current_launch_option(open(other).read()), "-someoneelse")
                self.assertTrue(GAME.set_launch_option(steam, "lokr %command%", False))
                self.assertEqual(open(mine).read(), LOCALCONFIG)
            with mock.patch.object(GAME, "steam_running", return_value=True):
                self.assertFalse(GAME.set_launch_option(steam, "lokr %command%", True))
                self.assertEqual(open(mine).read(), LOCALCONFIG)


class SteamGameTests(unittest.TestCase):
    def test_found_through_library_folders(self):
        with tempfile.TemporaryDirectory() as home:
            steam = os.path.join(home, ".local", "share", "Steam")
            library = os.path.join(home, "games")
            write(os.path.join(steam, "steamapps", "libraryfolders.vdf"), '"libraryfolders"\n{\n\t"0"\n\t{\n\t\t"path"\t\t"%s"\n\t}\n\t"1"\n\t{\n\t\t"path"\t\t"%s"\n\t}\n}\n' % (steam, library))
            write(os.path.join(library, "steamapps", "appmanifest_1904860.acf"), '"AppState"\n{\n\t"appid"\t\t"1904860"\n\t"installdir"\t\t"Legends of Kingdom Rush"\n}\n')
            folder = os.path.join(library, "steamapps", "common", "Legends of Kingdom Rush")
            write(os.path.join(folder, "legends.exe"), "")
            proton = os.path.join(steam, "steamapps", "common", "Proton - Experimental")
            write(os.path.join(proton, "proton"), "")
            compat = os.path.join(library, "steamapps", "compatdata", "1904860")
            write(os.path.join(compat, "config_info"), "11.0-100\n%s/files/share/fonts/\n" % proton)
            os.makedirs(os.path.join(compat, "pfx"))
            with mock.patch.object(GAME, "WINDOWS", False), mock.patch.dict(os.environ, {"HOME": home}):
                game = GAME.SteamGame.find()
                self.assertIsNotNone(game)
                self.assertEqual(game.folder, folder)
                self.assertEqual(game.steam, steam)
                self.assertEqual(game.prefix, compat)
                self.assertEqual(game.proton, proton)
                self.assertEqual(GAME.SteamGame.find(folder).folder, folder)


class OwnBundleTests(unittest.TestCase):
    def test_from_the_sources_then_the_repository_or_the_given_file(self):
        with tempfile.TemporaryDirectory() as root:
            sources, repo = os.path.join(root, "sources"), os.path.join(root, "repo")
            write(os.path.join(repo, GAME.OWN_BUNDLE), "repo")
            given = os.path.join(root, "given")
            write(given, "given")
            with mock.patch.object(GAME, "REPO", repo), mock.patch.object(GAME, "RELEASE", False), mock.patch.dict(os.environ, {}, clear=False):
                os.environ.pop("LOKR_OWN_BUNDLE", None)
                self.assertEqual(GAME.own_bundle_file(), os.path.join(repo, GAME.OWN_BUNDLE))
                self.assertEqual(GAME.own_bundle_file(sources), os.path.join(repo, GAME.OWN_BUNDLE))
                write(os.path.join(sources, GAME.OWN_BUNDLE), "sources")
                self.assertEqual(GAME.own_bundle_file(sources), os.path.join(sources, GAME.OWN_BUNDLE))
                os.environ["LOKR_OWN_BUNDLE"] = given
                self.assertEqual(GAME.own_bundle_file(sources), given)
                os.environ["LOKR_OWN_BUNDLE"] = os.path.join(root, "missing")
                self.assertIsNone(GAME.own_bundle_file(sources))
            with mock.patch.object(GAME, "REPO", repo), mock.patch.object(GAME, "RELEASE", True), mock.patch.dict(os.environ, {}, clear=False):
                os.environ.pop("LOKR_OWN_BUNDLE", None)
                self.assertIsNone(GAME.own_bundle_file())
                write(os.path.join(repo, "project", GAME.OWN_BUNDLE), "release")
                self.assertEqual(GAME.own_bundle_file(), os.path.join(repo, "project", GAME.OWN_BUNDLE))


@unittest.skipIf(GAME.WINDOWS, "the launch wrapper is Linux's")
class LaunchWrapperTests(unittest.TestCase):
    def test_wrapper_swaps_the_games_exe_for_the_copys(self):
        with tempfile.TemporaryDirectory() as out:
            copy = os.path.join(out, "game")
            os.makedirs(copy)
            game = GAME.SteamGame("/library/steamapps/common/Legends of Kingdom Rush")
            game.steam, game.proton, game.prefix = "/steam", "/proton", "/library/compatdata/1904860"
            GAME.write_launchers(out, copy, game)
            command = ["/steam/reaper", "SteamLaunch", "AppId=1904860", "--", sys.executable, "-c", "import sys; print('|'.join(sys.argv[1:]))",
                       "--verb=waitforexitandrun", "waitforexitandrun", "/library/steamapps/common/Legends of Kingdom Rush/legends.exe", "-x", "-dev"]
            wrapper = os.path.join(out, "steam-launch.sh")
            shown = subprocess.run([wrapper] + command[4:], capture_output=True, text=True).stdout.strip()
            self.assertEqual(shown, "--verb=waitforexitandrun|run|%s|-x|-dev" % os.path.join(copy, "legends.exe"), "Proton's verb before the game made run, so Mod Studio in the prefix doesn't hold Play back")
            shown = subprocess.run([wrapper, sys.executable, "-c", "import sys; print('|'.join(sys.argv[1:]))", "/elsewhere/legends.exe"], capture_output=True, text=True).stdout.strip()
            self.assertEqual(shown, os.path.join(copy, "legends.exe"))
            self.assertIn(os.path.join(out, "steam-launch.sh"), GAME.launch_option(out, copy))
            play = open(os.path.join(out, "play-moddable.sh")).read()
            self.assertIn("STEAM_COMPAT_DATA_PATH='/library/compatdata/1904860'", play)
            self.assertIn("'/proton/proton' run '%s'" % os.path.join(copy, "legends.exe"), play)


class DeveloperModeLaunchTests(unittest.TestCase):
    def test_dev_goes_after_steams_command_and_is_still_ours(self):
        with mock.patch.object(GAME, "WINDOWS", False):
            plain = GAME.launch_option("/home/p/LoKR Moddable", "/home/p/LoKR Moddable/game")
            dev = GAME.launch_option("/home/p/LoKR Moddable", "/home/p/LoKR Moddable/game", True)
        self.assertEqual(plain, '"/home/p/LoKR Moddable/steam-launch.sh" %command%')
        self.assertEqual(dev, plain + " -dev")
        with mock.patch.object(GAME, "WINDOWS", True):
            windows = GAME.launch_option("C:\\M", "C:\\M\\game", True)
        self.assertTrue(windows.endswith("legends.exe\" %command% -dev"), windows)
        self.assertTrue(GAME.ours(dev, plain))
        self.assertTrue(GAME.ours(plain, dev))
        self.assertTrue(GAME.ours('"/elsewhere/legends.exe" %command% -dev', '"/elsewhere/legends.exe" %command%'))
        self.assertFalse(GAME.ours("-novid %command%", dev))
        self.assertIn("developer mode (-dev", GAME.describe_launch_option(dev, plain))
        self.assertIn("not in developer mode", GAME.describe_launch_option(plain, dev))
        self.assertIn("another", GAME.describe_launch_option("-novid", plain))
        self.assertIn("Steam game", GAME.describe_launch_option(None, plain))

    def test_switching_to_developer_mode_replaces_ours(self):
        with tempfile.TemporaryDirectory() as steam:
            mine = os.path.join(steam, "userdata", "111", "config", "localconfig.vdf")
            plain = '"/home/p/w/steam-launch.sh" %command%'
            write(mine, GAME.edit_launch_option(LOCALCONFIG, plain))
            with mock.patch.object(GAME, "steam_running", return_value=False):
                self.assertTrue(GAME.set_launch_option(steam, plain + " -dev", True))
                self.assertEqual(GAME.current_launch_option(open(mine).read()), plain + " -dev")
                self.assertTrue(GAME.set_launch_option(steam, plain, False))
                self.assertEqual(open(mine).read(), LOCALCONFIG)


class StudioTests(unittest.TestCase):
    def package(self, root):
        package = os.path.join(root, "mod-studio", "packages", "com.lokr.studio")
        write(os.path.join(package, "Runtime", "Lokr.Studio.asmdef"), "{}")
        write(os.path.join(package, "Runtime", "StudioApp.cs"), "class A {}")
        write(os.path.join(package, "Runtime", "StudioApp.cs.meta"), "guid: 1")
        write(os.path.join(root, "mod-studio", "docs", "tutorials", "01-install.md"), "# 1")
        write(os.path.join(package, "Examples~", "CREDITS.md"), "# Credits")
        write(os.path.join(package, "Examples~", "effects", "bolt", "0.png"), "png")
        return package

    def test_package_given_in_the_release_or_beside_the_reconstruction(self):
        with tempfile.TemporaryDirectory() as root:
            package = self.package(root)
            repo = os.path.join(root, "reconstructed-project")
            os.makedirs(repo)
            with mock.patch.object(GAME, "REPO", repo):
                self.assertEqual(GAME.studio_package(), package)
                self.assertEqual(GAME.studio_package(package), package)
                self.assertEqual(GAME.studio_package(os.path.join(root, "mod-studio")), package)
                self.assertIsNone(GAME.studio_package(os.path.join(root, "nowhere")))
            self.assertEqual(GAME.studio_tutorials(package), os.path.join(root, "mod-studio", "docs", "tutorials"))
            self.assertIsNone(GAME.studio_tutorials(None))
        with tempfile.TemporaryDirectory() as root:
            release = os.path.join(root, "lokr-modding")
            with mock.patch.object(GAME, "REPO", release):
                self.assertIsNone(GAME.studio_package())
                inside = self.package(release)
                self.assertEqual(GAME.studio_package(), inside)

    def test_stamp_follows_the_runtime_tutorials_and_examples_not_meta_files(self):
        with tempfile.TemporaryDirectory() as root:
            package = self.package(root)
            first = GAME.studio_stamp(package)
            self.assertEqual(GAME.studio_stamp(package), first)
            write(os.path.join(package, "Runtime", "StudioApp.cs.meta"), "guid: 2")
            self.assertEqual(GAME.studio_stamp(package), first)
            write(os.path.join(package, "Runtime", "StudioApp.cs"), "class B {}")
            second = GAME.studio_stamp(package)
            self.assertNotEqual(second, first)
            write(os.path.join(root, "mod-studio", "docs", "tutorials", "01-install.md"), "# 1, changed")
            third = GAME.studio_stamp(package)
            self.assertNotEqual(third, second)
            write(os.path.join(package, "Examples~", "effects", "bolt", "0.png"), "png, changed")
            self.assertNotEqual(GAME.studio_stamp(package), third, "the Examples' art")
            self.assertIsNone(GAME.studio_stamp(None))

    def test_the_examples_art_beside_the_package(self):
        with tempfile.TemporaryDirectory() as root:
            package = self.package(root)
            self.assertEqual(GAME.studio_examples(package), os.path.join(package, "Examples~"))
            os.remove(os.path.join(package, "Examples~", "CREDITS.md"))
            self.assertIsNone(GAME.studio_examples(package), "no credits: not the Examples' art")
            self.assertIsNone(GAME.studio_examples(None))

    def test_pending_for_old_workspaces_and_another_studio_only(self):
        done = ["check", "place", "compile", "copy", "content", "patches", "identity", "smoke", "launch", "tidy"]
        self.assertTrue(GAME.studio_pending({"done": done}, "a"))
        self.assertFalse(GAME.studio_pending({"done": done + ["studio"], "studioFrom": "a"}, "a"))
        self.assertTrue(GAME.studio_pending({"done": done + ["studio"], "studioFrom": "a"}, "b"))
        self.assertTrue(GAME.studio_pending({"done": done + ["studio"], "studioFrom": "a"}, None))
        self.assertFalse(GAME.studio_pending({"done": ["check", "place"]}, "a"))
        self.assertLess(GAME.STEPS.index("identity"), GAME.STEPS.index("studio"))
        self.assertLess(GAME.STEPS.index("studio"), GAME.STEPS.index("launch"))

    def test_data_folder_links_the_games_files_and_copies_its_own(self):
        with tempfile.TemporaryDirectory() as root:
            data, studio = os.path.join(root, "legends_Data"), os.path.join(root, "lokr-mod-studio_Data")
            write(os.path.join(data, "sharedassets0.assets"), "shared")
            write(os.path.join(data, "StreamingAssets", "AssetBundles", "Windows", "units"), "units")
            for name in GAME.STUDIO_OWN:
                write(os.path.join(data, name), "game's " + name)
            linked, copied = GAME.link_tree(data, studio, GAME.STUDIO_OWN)
            self.assertEqual((linked, copied), (2, len(GAME.STUDIO_OWN)))
            self.assertTrue(os.path.samefile(os.path.join(data, "sharedassets0.assets"), os.path.join(studio, "sharedassets0.assets")))
            self.assertTrue(os.path.samefile(os.path.join(data, "StreamingAssets", "AssetBundles", "Windows", "units"), os.path.join(studio, "StreamingAssets", "AssetBundles", "Windows", "units")))
            for name in GAME.STUDIO_OWN:
                write(os.path.join(studio, name), "studio's")
                self.assertEqual(open(os.path.join(data, name)).read(), "game's " + name)

    @unittest.skipIf(GAME.WINDOWS, "the Linux launcher")
    def test_linux_launcher_desktop_entry_and_menu(self):
        with tempfile.TemporaryDirectory() as root:
            out = os.path.join(root, "LoKR $Moddable")
            copy = os.path.join(out, "game")
            os.makedirs(copy)
            game = GAME.SteamGame("/library/steamapps/common/Legends of Kingdom Rush")
            game.steam, game.proton, game.prefix = "/steam", "/proton", "/library/compatdata/1904860"
            with mock.patch.object(GAME, "WINDOWS", False):
                launcher = GAME.write_studio_launchers(out, copy, game)
                self.assertEqual(launcher, os.path.join(out, "play-studio.sh"))
                play = open(launcher).read()
                self.assertIn("'/proton/proton' run '%s'" % os.path.join(copy, "lokr-mod-studio.exe"), play)
                self.assertIn("STEAM_COMPAT_DATA_PATH='/library/compatdata/1904860'", play)
                self.assertTrue(os.access(launcher, os.X_OK))
                entry = open(os.path.join(out, "lokr-mod-studio.desktop")).read()
                self.assertIn("Name=LoKR Mod Studio\n", entry)
                self.assertIn('Exec="%s"\n' % launcher.replace("$", "\\$"), entry)
                self.assertIn("Path=%s\n" % out, entry)
                with mock.patch.dict(os.environ, {"XDG_DATA_HOME": os.path.join(root, "share")}):
                    made = GAME.make_studio_shortcuts(out, copy)
                self.assertEqual(made, [os.path.join(root, "share", "applications", GAME.STUDIO_DESKTOP)])
                self.assertEqual(open(made[0]).read(), entry)

    def test_windows_launcher_and_shortcuts(self):
        with tempfile.TemporaryDirectory() as out:
            copy = os.path.join(out, "game")
            os.makedirs(copy)
            with mock.patch.object(GAME, "WINDOWS", True):
                launcher = GAME.write_studio_launchers(out, copy, None)
                self.assertEqual(open(launcher, newline="").read(), '@echo off\r\nstart "" /d "%s" "%s" %%*\r\n' % (copy, os.path.join(copy, "lokr-mod-studio.exe")))
                ran = subprocess.CompletedProcess([], 0, stdout="C:\\Users\\p\\Desktop\\LoKR Mod Studio.lnk\r\nC:\\Users\\p\\Start Menu\\Programs\\LoKR Mod Studio.lnk\r\n", stderr="")
                with mock.patch.object(GAME.subprocess, "run", return_value=ran) as run:
                    made = GAME.make_studio_shortcuts(out, copy)
                self.assertEqual(made, ["C:\\Users\\p\\Desktop\\LoKR Mod Studio.lnk", "C:\\Users\\p\\Start Menu\\Programs\\LoKR Mod Studio.lnk"])
                command, = run.call_args[0]
                self.assertEqual(command[0], "powershell")
                self.assertIn("GetFolderPath('Desktop')", command[-1])
                self.assertIn("GetFolderPath('Programs')", command[-1])
                env = run.call_args[1]["env"]
                self.assertEqual(env["LOKR_SHORTCUT_EXE"], os.path.join(copy, "lokr-mod-studio.exe"))
                self.assertEqual(env["LOKR_SHORTCUT_FOLDER"], copy)
                self.assertEqual(env["LOKR_SHORTCUT_NAME"], "LoKR Mod Studio")
                ran = subprocess.CompletedProcess([], 0, stdout="C:\\Users\\p\\Desktop\\LoKR Moddable.lnk\r\n", stderr="")
                with mock.patch.object(GAME.subprocess, "run", return_value=ran) as run:
                    self.assertEqual(GAME.make_game_shortcuts(out, copy), ["C:\\Users\\p\\Desktop\\LoKR Moddable.lnk"])
                env = run.call_args[1]["env"]
                self.assertEqual(env["LOKR_SHORTCUT_EXE"], os.path.join(copy, "legends.exe"))
                self.assertEqual(env["LOKR_SHORTCUT_NAME"], "LoKR Moddable")
                with mock.patch.object(GAME.subprocess, "run", side_effect=OSError("no PowerShell")):
                    self.assertEqual(GAME.make_studio_shortcuts(out, copy), [])


def pe_with_icons(sizes):
    """A minimal PE32+ file whose resources hold a 32-bit icon bitmap of each size (RT_ICON 1..n, language 1033)."""
    import struct
    icons = GAME.icons()
    images = [icons.bitmap(n, n, [bytes((200, 0, 0, 255)) * n] * n) for n in sizes]
    count = len(images)
    root, types, langs = 16 + 8, 16 + 8 * count, 16 + 8
    header = struct.pack("<IIHHHH", 0, 0, 0, 0, 0, 1) + struct.pack("<II", 3, 0x80000000 | 24)
    level = struct.pack("<IIHHHH", 0, 0, 0, 0, 0, count)
    ids_at = 24
    lang_at = ids_at + 16 + 8 * count
    entries_at = lang_at + count * (16 + 8)
    level += b"".join(struct.pack("<II", i + 1, 0x80000000 | (lang_at + i * 24)) for i in range(count))
    lang = b"".join(struct.pack("<IIHHHH", 0, 0, 0, 0, 0, 1) + struct.pack("<II", 1033, entries_at + i * 16) for i in range(count))
    data_at = entries_at + 16 * count
    entries, blob = b"", b""
    for image in images:
        entries += struct.pack("<IIII", 0x1000 + data_at + len(blob), len(image), 0, 0)
        blob += image
    rsrc = header + level + lang + entries + blob
    pe = 0x40
    dos = b"MZ" + b"\0" * (0x3C - 2) + struct.pack("<I", pe)
    coff = b"PE\0\0" + struct.pack("<HHIIIHH", 0x8664, 1, 0, 0, 0, 240, 0x22)
    optional = struct.pack("<H", 0x20B) + b"\0" * 106 + struct.pack("<I", 16)
    directories = b"\0" * 16 + struct.pack("<II", 0x1000, len(rsrc)) + b"\0" * (8 * 13)
    section = b".rsrc\0\0\0" + struct.pack("<IIIIIIHHI", len(rsrc), 0x1000, len(rsrc), 0x200, 0, 0, 0, 0, 0x40000040)
    head = dos + coff + optional + directories + section
    return head + b"\0" * (0x200 - len(head)) + rsrc


class SourcesStampTests(unittest.TestCase):
    def test_follows_the_sources_files_only(self):
        with tempfile.TemporaryDirectory() as root:
            write(os.path.join(root, "ExportedProject", "Assets", "Scripts", "A.cs"), "class A {}")
            write(os.path.join(root, "ExportedProject", "Assets", "Resources", "units", "u.json"), "{}")
            first = GAME.sources_stamp(root)
            self.assertTrue(first.startswith("sources:"))
            write(os.path.join(root, "ExportedProject", "Assets", "Game", "elsewhere.txt"), "not placed")
            self.assertEqual(GAME.sources_stamp(root), first)
            write(os.path.join(root, "ExportedProject", "Assets", "Scripts", "A.cs"), "class B {}")
            second = GAME.sources_stamp(root)
            self.assertNotEqual(second, first)
            write(os.path.join(root, "own-bundle", "Windows", "lokr-modding"), "bundle")
            self.assertNotEqual(GAME.sources_stamp(root), second)


class SteamFolderGivenTests(unittest.TestCase):
    def test_game_found_through_the_steam_folder_given_or_its_own_library(self):
        with tempfile.TemporaryDirectory() as root:
            steam, library = os.path.join(root, "steam"), os.path.join(root, "lib")
            game = os.path.join(library, "steamapps", "common", "Legends of Kingdom Rush")
            write(os.path.join(steam, "steamapps", "libraryfolders.vdf"), '"libraryfolders"\n{\n\t"1"\n\t{\n\t\t"path"\t\t"%s"\n\t}\n}\n' % library)
            write(os.path.join(library, "steamapps", "appmanifest_1904860.acf"), '"AppState"\n{\n\t"installdir"\t\t"Legends of Kingdom Rush"\n}\n')
            write(os.path.join(game, "legends.exe"), "exe")
            os.makedirs(os.path.join(library, "steamapps", "compatdata", "1904860", "pfx"))
            with mock.patch.object(GAME, "steam_roots", return_value=[]):
                found = GAME.SteamGame.find(game, steam)
                self.assertEqual((found.steam, found.library), (steam, library))
                self.assertEqual(found.prefix, os.path.join(library, "steamapps", "compatdata", "1904860"))
                alone = GAME.SteamGame.find(game)
                self.assertEqual((alone.steam, alone.library, alone.prefix), (None, library, found.prefix))
                self.assertIsNone(GAME.SteamGame.find(os.path.join(root, "elsewhere", "game")).library)


class InstallerToolsTests(unittest.TestCase):
    def test_prebuilt_tools_run_with_the_runtime(self):
        self.assertEqual(GAME.tool_command("/t/patcher/unityless-patcher.dll"), ["dotnet", "/t/patcher/unityless-patcher.dll"])
        self.assertEqual(GAME.tool_command("/w/patcher/unityless-patcher"), ["/w/patcher/unityless-patcher"])
        with tempfile.TemporaryDirectory() as root:
            args = mock.Mock(game=None, steam=None, out=os.path.join(root, "out"), tools=os.path.join(root, "tools"), sources=None, studio=None, no_studio=True,
                             assetripper=None, roslyn_from=None)
            with mock.patch.object(GAME.SteamGame, "find", return_value=None):
                build = GAME.GameBuild(args)
            self.assertEqual(build.patcher, os.path.join(root, "tools", "patcher", "unityless-patcher.dll"))
            self.assertEqual(build.csc_option(), ["--csc", os.path.join(root, "tools", "csc", "lokr-csc.dll")])
            with mock.patch.object(GAME.subprocess, "call", return_value=0) as call:
                build.patch("identity", "data", "Legends Moddable")
            self.assertEqual(call.call_args[0][0][:2], ["dotnet", build.patcher])
            args.tools = None
            with mock.patch.object(GAME.SteamGame, "find", return_value=None):
                self.assertEqual(GAME.GameBuild(args).csc_option(), [])

    def test_runtime_version_read_from_dotnet(self):
        listed = "Microsoft.AspNetCore.App 10.0.16 [/d/shared]\nMicrosoft.NETCore.App 8.0.30 [/d/shared]\nMicrosoft.NETCore.App 10.0.16 [/d/shared]\n"
        with mock.patch.object(GAME.subprocess, "run", return_value=subprocess.CompletedProcess([], 0, stdout=listed)):
            self.assertEqual(GAME.dotnet_runtime(), (10, 0, 16))
        with mock.patch.object(GAME.subprocess, "run", side_effect=OSError("no dotnet")):
            self.assertIsNone(GAME.dotnet_runtime())

    def test_steam_needs_closing_only_when_something_changes(self):
        with tempfile.TemporaryDirectory() as root:
            out = os.path.join(root, "w")
            write(os.path.join(out, "game", "legends.exe"), "exe")
            mine = os.path.join(root, "steam", "userdata", "111", "config", "localconfig.vdf")
            write(mine, LOCALCONFIG)
            args = mock.Mock(action="on", out=out, game=None, steam=os.path.join(root, "steam"), dev=True, replace=False)
            with mock.patch.object(GAME, "steam_running", return_value=True):
                self.assertEqual(GAME.steam_launch(args), GAME.STEAM_RUNNING)
                self.assertEqual(open(mine).read(), LOCALCONFIG)
            with mock.patch.object(GAME, "steam_running", return_value=False):
                self.assertEqual(GAME.steam_launch(args), 0)
            with mock.patch.object(GAME, "steam_running", return_value=True):
                self.assertEqual(GAME.steam_launch(args), 0)
                args.action = "off"
                self.assertEqual(GAME.steam_launch(args), GAME.STEAM_RUNNING)
            with mock.patch.object(GAME, "steam_running", return_value=False):
                self.assertEqual(GAME.steam_launch(args), 0)
            self.assertEqual(open(mine).read(), LOCALCONFIG)

    def test_another_option_is_said_then_replaced_and_put_back(self):
        with tempfile.TemporaryDirectory() as root:
            out = os.path.join(root, "w")
            write(os.path.join(out, "game", "legends.exe"), "exe")
            with open(os.path.join(out, "game-build-state.json"), "w") as f:
                GAME.json.dump({"done": ["launch"]}, f)
            mine = os.path.join(root, "steam", "userdata", "111", "config", "localconfig.vdf")
            old = 'WINEDLLOVERRIDES="winhttp=n,b" %command%   '
            original = GAME.edit_launch_option(LOCALCONFIG, old)
            write(mine, original)
            args = mock.Mock(action="on", out=out, game=None, steam=os.path.join(root, "steam"), dev=True, replace=False)
            with mock.patch.object(GAME, "steam_running", return_value=False):
                self.assertEqual(GAME.steam_launch(args), GAME.OTHER_OPTION)
                self.assertEqual(open(mine).read(), original)
                args.replace = True
                self.assertEqual(GAME.steam_launch(args), 0)
                self.assertTrue(GAME.current_launch_option(open(mine).read()).endswith("steam-launch.sh\" %command% -dev"))
                state = GAME.json.load(open(os.path.join(out, "game-build-state.json")))
                self.assertEqual(state["launchOptionsBefore"], {mine: old})
                self.assertEqual(GAME.steam_launch(args), 0)
                args.action, args.replace = "off", False
                self.assertEqual(GAME.steam_launch(args), 0)
                self.assertEqual(open(mine).read(), original)
                self.assertEqual(GAME.json.load(open(os.path.join(out, "game-build-state.json")))["launchOptionsBefore"], {})
                args.action, args.replace = "on", True
                self.assertEqual(GAME.steam_launch(args), 0)
                uninstall = mock.Mock(out=out, steam=os.path.join(root, "steam"), game=None, delete_mods=False, yes=True)
                with mock.patch.dict(os.environ, {"XDG_DATA_HOME": os.path.join(root, "share")}):
                    self.assertEqual(GAME.uninstall(uninstall), 0)
            self.assertEqual(open(mine).read(), original)
            self.assertFalse(os.path.exists(mine + ".lokr-backup"))

    def test_steam_process_names_from_the_environment(self):
        with mock.patch.dict(os.environ, {"LOKR_STEAM_PROCESS_NAMES": "fake-steam, other"}):
            self.assertEqual(GAME.steam_process_names(), ["fake-steam", "other"])
            with mock.patch.object(GAME.os, "listdir", return_value=[]):
                self.assertFalse(GAME.steam_running())
        with mock.patch.dict(os.environ, {}, clear=True):
            self.assertIn("steam", GAME.steam_process_names()[0])


class ReleaseVersionTests(unittest.TestCase):
    def test_the_builders_release_goes_beside_the_copys_programs(self):
        with tempfile.TemporaryDirectory() as root:
            builder, copy = os.path.join(root, "builder"), os.path.join(root, "game")
            os.makedirs(builder)
            os.makedirs(copy)
            self.assertIsNone(GAME.release_version(builder), "a builder from a checkout names none")
            write(os.path.join(builder, GAME.RELEASE_VERSION), "a local build\n")
            self.assertIsNone(GAME.release_version(builder))
            write(os.path.join(builder, GAME.RELEASE_VERSION), "0.2.0\n")
            self.assertEqual(GAME.release_version(builder), "0.2.0")
            build = GAME.GameBuild.__new__(GAME.GameBuild)
            build.copy = copy
            with mock.patch.object(GAME.GameBuild, "name_copy", return_value=True), mock.patch.object(GAME, "HERE", builder), mock.patch("builtins.print"):
                self.assertTrue(build.step_identity())
                self.assertEqual(open(os.path.join(copy, "release-version.txt")).read(), "0.2.0\n")
                os.remove(os.path.join(builder, GAME.RELEASE_VERSION))
                self.assertTrue(build.step_identity())
                self.assertFalse(os.path.exists(os.path.join(copy, "release-version.txt")), "a build without one takes an older build's away")
            with mock.patch.object(GAME.GameBuild, "name_copy", return_value=False):
                self.assertFalse(build.step_identity())
        self.assertIn("release-version.txt", GAME.__doc__)


class UninstallTests(unittest.TestCase):
    def workspace(self, root, mods=True):
        out = os.path.join(root, "LoKR Moddable")
        write(os.path.join(out, "game", "legends.exe"), "exe")
        write(os.path.join(out, "game", "legends_Data", "globalgamemanagers"), "data")
        if mods:
            write(os.path.join(out, "game", "Mods", "my-mod", "mod.json"), "{}")
        for name in ("work/build/Ironhide.Legends.dll", "tools/AssetRipper.GUI.Free", "play-moddable.sh", "steam-launch.sh", "play-studio.sh", "lokr-mod-studio.desktop", "lokr-mod-studio.png"):
            write(os.path.join(out, name), "x")
        write(os.path.join(out, "installer", "payload", "builder", "lokr-game.py"), "kept for the installer")
        write(os.path.join(out, "notes-of-mine.txt"), "not the builder's")
        applications = os.path.join(root, "share", "applications")
        studio = os.path.join(applications, GAME.STUDIO_DESKTOP)
        write(studio, 'Exec="%s/play-studio.sh"\n' % out)
        write(os.path.join(applications, GAME.GAME_DESKTOP), 'Exec="%s/play-moddable.sh"\n' % out)
        write(os.path.join(applications, "other.desktop"), "Exec=other\n")
        with open(os.path.join(out, "game-build-state.json"), "w") as f:
            GAME.json.dump({"done": ["check"], "shortcuts": [studio]}, f)
        steam = os.path.join(root, "steam")
        option = GAME.launch_option(out, os.path.join(out, "game"), True)
        write(os.path.join(steam, "userdata", "111", "config", "localconfig.vdf"), GAME.edit_launch_option(LOCALCONFIG, option))
        write(os.path.join(steam, "userdata", "222", "config", "localconfig.vdf"), GAME.edit_launch_option(LOCALCONFIG, GAME.launch_option("/elsewhere/LoKR Moddable", "/elsewhere/LoKR Moddable/game")))
        return out, steam, applications

    def args(self, out, steam, **more):
        return mock.Mock(out=out, steam=steam, game=None, delete_mods=more.get("delete_mods", False), yes=True)

    @unittest.skipIf(GAME.WINDOWS, "the Linux shortcuts")
    def test_play_put_back_shortcuts_and_files_removed_mods_kept(self):
        with tempfile.TemporaryDirectory() as root:
            out, steam, applications = self.workspace(root)
            with mock.patch.dict(os.environ, {"XDG_DATA_HOME": os.path.join(root, "share"), "LOKR_STEAM_PROCESS_NAMES": "lokr-test-no-steam"}), mock.patch.object(GAME, "WINDOWS", False):
                self.assertEqual(GAME.uninstall(self.args(out, steam)), 0)
            self.assertEqual(sorted(os.listdir(out)), ["game", "installer", "notes-of-mine.txt"])
            self.assertEqual(os.listdir(os.path.join(out, "game")), ["Mods"])
            self.assertTrue(os.path.isfile(os.path.join(out, "game", "Mods", "my-mod", "mod.json")))
            self.assertEqual(os.listdir(applications), ["other.desktop"])
            mine = open(os.path.join(steam, "userdata", "111", "config", "localconfig.vdf")).read()
            self.assertEqual(mine, LOCALCONFIG)
            self.assertFalse(os.path.exists(os.path.join(steam, "userdata", "111", "config", "localconfig.vdf.lokr-backup")))
            other = open(os.path.join(steam, "userdata", "222", "config", "localconfig.vdf")).read()
            self.assertIn("/elsewhere/LoKR Moddable", GAME.current_launch_option(other))

    @unittest.skipIf(GAME.WINDOWS, "the Linux shortcuts")
    def test_without_mods_the_folder_goes_and_steam_running_stops_it(self):
        with tempfile.TemporaryDirectory() as root:
            out, steam, applications = self.workspace(root, mods=False)
            os.remove(os.path.join(out, "notes-of-mine.txt"))
            GAME.shutil.rmtree(os.path.join(out, "installer"))
            with mock.patch.dict(os.environ, {"XDG_DATA_HOME": os.path.join(root, "share")}), mock.patch.object(GAME, "steam_running", return_value=True):
                self.assertEqual(GAME.uninstall(self.args(out, steam)), GAME.STEAM_RUNNING)
            self.assertTrue(os.path.isfile(os.path.join(out, "game", "legends.exe")))
            with mock.patch.dict(os.environ, {"XDG_DATA_HOME": os.path.join(root, "share")}), mock.patch.object(GAME, "steam_running", return_value=False):
                self.assertEqual(GAME.uninstall(self.args(out, steam)), 0)
            self.assertFalse(os.path.exists(out))
            self.assertEqual(GAME.uninstall(self.args(out, steam)), 0)

    def test_mods_set_aside_by_a_stopped_build_are_kept(self):
        with tempfile.TemporaryDirectory() as root:
            out, steam, applications = self.workspace(root, mods=False)
            write(os.path.join(out, "Mods.kept", "my-mod", "mod.json"), "{}")
            with mock.patch.dict(os.environ, {"XDG_DATA_HOME": os.path.join(root, "share"), "LOKR_STEAM_PROCESS_NAMES": "lokr-test-no-steam"}):
                self.assertEqual(GAME.uninstall(self.args(out, steam)), 0)
            self.assertTrue(os.path.isfile(os.path.join(out, "game", "Mods", "my-mod", "mod.json")))
            self.assertFalse(os.path.exists(os.path.join(out, "Mods.kept")))


class IconTests(unittest.TestCase):
    def test_studio_icon_written_over_the_programs_and_read_back(self):
        icons = GAME.icons()
        sizes = (256, 192, 128, 96, 64, 48, 32, 24, 16)
        with tempfile.TemporaryDirectory() as root:
            exe = os.path.join(root, "lokr-mod-studio.exe")
            with open(exe, "wb") as f:
                f.write(pe_with_icons(sizes))
            before = os.path.getsize(exe)
            self.assertEqual([(w, h, b) for _, _, w, h, b in icons.exe_icons(open(exe, "rb").read())], [(n, n, 32) for n in sizes])
            self.assertEqual(icons.set_exe_icon(exe, GAME.STUDIO_ICON + ".ico"), (9, 9))
            self.assertEqual(os.path.getsize(exe), before)
            data = open(exe, "rb").read()
            studio = icons.read_ico(open(GAME.STUDIO_ICON + ".ico", "rb").read())
            for at, size, w, h, bits in icons.exe_icons(data):
                self.assertEqual(data[at:at + size], studio[(w, h, bits)])
            made = icons.exe_icon_png(exe, 256)
            self.assertTrue(made.startswith(b"\x89PNG"))
            self.assertEqual(made, open(GAME.STUDIO_ICON + ".png", "rb").read())

    @unittest.skipIf(GAME.WINDOWS, "the Linux desktop entry")
    def test_game_desktop_entry_has_the_games_icon(self):
        with tempfile.TemporaryDirectory() as root:
            out = os.path.join(root, "out")
            copy = os.path.join(out, "game")
            os.makedirs(copy)
            with open(os.path.join(copy, "legends.exe"), "wb") as f:
                f.write(pe_with_icons((256, 32)))
            path = GAME.write_game_desktop_entry(out, copy)
            entry = open(path).read()
            self.assertIn("Name=LoKR Moddable\n", entry)
            self.assertIn('Exec="%s"\n' % os.path.join(out, "play-moddable.sh"), entry)
            self.assertIn("Icon=%s\n" % os.path.join(out, "lokr-moddable.png"), entry)
            self.assertTrue(open(os.path.join(out, "lokr-moddable.png"), "rb").read().startswith(b"\x89PNG"))
            os.remove(os.path.join(copy, "legends.exe"))
            self.assertIn("Icon=applications-games\n", open(GAME.write_game_desktop_entry(out, copy)).read())


class SteamRunningTests(unittest.TestCase):
    def test_windows_tasklist_in_another_language_and_code_page(self):
        with tempfile.TemporaryDirectory() as folder:
            tool = os.path.join(folder, "tasklist")
            out = os.path.join(folder, "out")
            with open(tool, "w") as f:
                f.write("#!/bin/sh\ncat \"%s\"\n" % out)
            os.chmod(tool, 0o755)
            path = folder + os.pathsep + os.environ.get("PATH", "")
            with mock.patch.object(GAME, "WINDOWS", True), mock.patch.dict(os.environ, {"PATH": path, "LOKR_STEAM_PROCESS_NAMES": "steam.exe"}):
                with open(out, "wb") as f:
                    f.write(b"INFORMATION: Es werden keine Aufgaben mit den angegebenen Kriterien ausgef\x81hrt.\r\n")
                self.assertFalse(GAME.steam_running())
                with open(out, "wb") as f:
                    f.write(b'"steam.exe","4711","Console","1","120.004 K"\r\n')
                self.assertTrue(GAME.steam_running())
                with open(out, "wb") as f:
                    f.write(b'"steamwebhelper.exe","4712","Console","1","80.000 K"\r\n')
                self.assertFalse(GAME.steam_running())


if __name__ == "__main__":
    unittest.main()
