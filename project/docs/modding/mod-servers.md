# Mod servers

A mod server is a web address that serves a `catalog.json` and the files beside it. The moddable game's Mods screen
(MODS on the title screen) reads it: players browse every server they added, download a mod with one button, and turn
it on when they want it. Anyone can run one; it is static files, so any web server works.

## What players see

The Mods screen is a window of the game's own mod menus' look (Kenney's UI recoloured to the game's browns and golds).
INSTALLED and BROWSE work alike: a **search** box (any words, in any order, case and accents ignored, matching a mod's
name, author, description and tags; the count says how many match), **tag chips** (tap once: a mod must have the tag;
twice: it must not, such as "not C#"; again: off; each chip says how many mods it would leave), **filters** (which
server, installed or not or with an update, with or without C#, and on BROWSE mods that need a newer version of the game
hidden unless asked), a **sort** (newest, recently updated, name, author, size; INSTALLED also the load order) and
**Clear filters**. An empty list says why ("No mods match: 2 filters on") with a button to clear them. The filters are
kept between visits. The list shows each mod's picture, name, version, author, a line of its description and its tags;
the mod picked shows whole beside it.

- **Installed:** the mods in the mods folder in their load order, each switched on or off, moved **Up** or **Down** in
  the load order (kept for the next start; a mod can't go above one it needs or loads after), removed (the game asks
  first), and marked when the server it came from has a newer version (UPDATE). A mod downloaded from a server is
  switched on only after the game shows what its code can do ("Before a downloaded mod runs"); one its server revoked
  says so and offers the version to go back to ("Revoked versions"); one its server no longer lists says "No longer on
  this server" and stays as the player has it. When two switched-on mods change the
  same thing, both are marked and the mod's details say it in words ("Crow A and Crow B both change the unit Gerald;
  Crow B wins because it loads after Crow A"), with a note at the top; a mod that builds on another on purpose (it needs
  it or loads after it) gets a softer line instead. Switching a mod off or moving it updates the marks at once.
- **Browse:** every added server's mods: the picked one's whole description, tags, size, server, what it needs, a clear
  mark on mods that carry C#, and "Needs a newer version of the game" (with the content API it was made for in a small
  line) for one the game is too old for. DOWNLOAD fetches the zip, checks its size and SHA-256 against the catalog (a
  zip that doesn't match is deleted), unpacks it into the mods folder, and leaves the mod **off** until the player turns
  it on. A mod the player already has is updated only when it came from that server; one of their own (or from another
  server) is replaced only after they say yes, and their copy is kept (BROWSE says so before they download).
- **Mature mods:** a mod marked mature (gore, nudity or strong language) shows its picture blurred and its description
  hidden behind **Show** until the player turns on **Show mature content** (off by default, kept between visits), and
  downloading one asks first. With the setting on, a mature filter can hide them or show only them.
- **Servers:** the game's own server (`https://lokr-mods.dippd.app`) is there from the start; players add others by
  their address and remove any. Adding a server, and browsing one for the first time, shows a warning: only add servers
  you trust, since a mod's C# runs on your computer like any program. Each server's card says whether its catalog is
  signed, with its key's fingerprint ("Signed with key B91A 5062 2470 E94D"). Below them are the settings for mods
  from servers: **Allow DLLs from servers** (off; turning it on asks first) and, in developer mode, **Allow revoked
  versions**.

Addresses are `https://`; plain `http://` is taken only for this computer (`localhost`, `127.0.0.1`, `::1`), for
testing a server before putting it online.

## The catalog

`catalog.json` at the server's address (`https://mods.example.org/` means `https://mods.example.org/catalog.json`),
UTF-8 JSON:

```json
{
  "format": 1,
  "name": "Example Mods",
  "description": "Mods checked by hand before they go up.",
  "updated": "2026-12-30T12:00:00Z",
  "mods": [
    {
      "id": "proto-heroes",
      "name": "Proto Heroes",
      "author": "Someone",
      "version": "1.2.0",
      "description": "Three heroes with eight abilities each.",
      "picture": "pictures/proto-heroes-1.2.0.png",
      "download": "mods/proto-heroes-1.2.0.zip",
      "size": 1834211,
      "sha256": "3f1d...64 hex digits...",
      "needs": [{ "id": "base-pack", "version": ">=1.0" }],
      "gameApi": "3.26",
      "csharp": true,
      "tags": ["characters", "abilities", "csharp", "story"],
      "added": "2026-12-01T09:00:00Z",
      "updated": "2026-12-30T12:00:00Z",
      "earlier": [
        { "version": "1.1.0", "download": "mods/proto-heroes-1.1.0.zip", "size": 1801122, "sha256": "9a0c...", "needs": [],
          "gameApi": "3.26", "csharp": true, "updated": "2026-12-01T09:00:00Z" }
      ]
    }
  ],
  "revoked": [
    { "id": "lantern-tales", "versions": ["1.3.0"], "reason": "malicious", "note": "It sent players' saves to a web address." }
  ],
  "key": "MIIBojANBgkqhkiG9w0BAQEFAAOCAY8AMIIBigKCAYEA...",
  "signature": "hTlGYSLrCJOC3xEAYH+seazk7x3L2liyZ9lcmF6ZO4y..."
}
```

| Field | What |
| --- | --- |
| `format` | The catalog format, `1`. A game that reads an older format says the server needs a newer game and shows none of its mods. Fields added later (such as `tags`, `mature`, `maturePicture` and `added`) don't change it; the game skips fields it doesn't know. |
| `name`, `description` | The server's name and a sentence about it (up to 80 and 500 characters). |
| `updated` | When the catalog last changed (UTC, `YYYY-MM-DDTHH:MM:SSZ`). |
| `mods` | One entry per mod (up to 1000), one version each. |
| `id` | The mod's id, as its `mod.json` has it: letters, digits, `.`, `_` and `-`, starting with a letter or digit, up to 64. It is also the mod's folder name. |
| `name`, `author` | As players read them (up to 80 characters each; `name` defaults to the id). |
| `version` | The mod's version as the game compares versions (`1.2.0`; `README.md`, "What a mod is"). Updates are offered when it is newer than the player's. |
| `description` | One or two sentences (up to 300 characters). |
| `picture` | Optional: a PNG or JPEG, up to 1 MiB and 1024x1024 pixels. Not given for a mature mod (see `maturePicture`). |
| `maturePicture` | A mature mod's picture in place of `picture`, which games that know the mark show blurred until the player shows mature content; a game that doesn't know it shows no picture rather than an unblurred one. |
| `mature` | Optional: `true` when the mod holds gore, nudity or strong language (its maker's `"mature"` in `mod.json`, or the server's list). |
| `tags` | Optional: what it holds, worked out from the zip's files by the catalog tool (`characters`, `abilities`, `effects`, `adventures`, `atlases`, `maps`, `quests`, `encounters`, `items`, `sounds`, `translations`, `interface`, `csharp`), then the tags its maker chose from the game's list (`cosmetic`, `story`, `hard`, `easy`, `humor`, `overhaul`, `balance`, `quality-of-life`). The game shows the ones it knows. |
| `added` | Optional: when the mod first went up (the same form as `updated`); BROWSE's "newest" sorts by it. |
| `download` | The mod's zip. |
| `size`, `sha256` | The zip's size in bytes and its SHA-256 (64 lowercase hex digits). The game refuses a download that differs in either. |
| `needs` | The mods it needs: `{"id": ..., "version": a range}` (the version optional), as its `mod.json`'s `dependencies`. |
| `gameApi` | Optional: the content API version it was made for (`content-api.md`). Browse says when it needs a newer game. |
| `csharp` | Whether the zip carries C# (`.cs` or `.dll` files). Browse marks these mods. |
| `updated` | When this version went up. |
| `earlier` | Optional: the mod's earlier approved versions the server still serves, newest first, each with its own `version`, `download`, `size`, `sha256`, `needs`, `gameApi`, `csharp` and `updated`. A game goes back to one when the mod's newer version is revoked. |
| `revoked` | Optional, at the catalog's top: versions found harmful, `{"id", "versions", "reason": "malicious", "note"}` (the note up to 300 characters, shown to players). A game that has one of them switches it off ("Revoked versions"). A version the catalog revokes is never offered, even if an entry names it. |
| `key`, `signature` | Optional, at the catalog's top and its last two fields: the server's public key and the catalog's signature ("Signatures"). |

**Addresses** (`picture`, `download`) are relative to the catalog's address, as in a web page (`mods/x.zip` next to
`catalog.json`), or whole `https://` addresses, for files kept elsewhere (object storage). The game follows up to five
redirects.

**Fields added later** (`tags`, `mature`, `maturePicture`, `added`, `earlier`, `revoked`, `key`, `signature`) keep the
format at 1: an older game skips them, so it shows no earlier versions, switches nothing off and checks no signature.

## Signatures

A server signs its catalog so a game can tell it came from the server's owner: not changed on the way, by a cache, or
by someone who broke into the server. The catalog holds every zip's size and SHA-256, so the signature covers the
zips too.

- **The scheme:** RSA (3072 bits from `--make-key`; 2048 to 8192 are read) with PKCS#1 v1.5 and SHA-256. It is what
  the game's .NET checks on every platform without extra code (Ed25519 would need a checker shipped with the game),
  and what `openssl` makes, so `tools/mod-catalog.py` stays plain Python.
- **What is signed:** the bytes of `catalog.json` exactly as served, with the signature's own value left out
  (`"signature": ""`). `signature` must be the catalog's last field and hold base64; `key` is the public key as base64
  DER (SubjectPublicKeyInfo, what `openssl pkey -pubout -outform DER` writes). Nothing is reformatted, so any web
  server can serve the file as it is.
- **Which key is trusted:** a server the player added is trusted on first use: the key of the first signed catalog is
  kept in the player's server list, and from then on a catalog signed with another key, or not signed, isn't used and
  the game says why ("its catalog is signed with another key than before"). If the owner really changed the key, the
  player removes the server and adds it again. The game's own server has its key built into the
  game (`ModServerList.PresetKeys`).
- **A catalog whose signature doesn't match** (a byte changed, the signature not its last field, a key without a
  signature) isn't used: the server's line says "its catalog's signature doesn't match, so it isn't used".
- **Unsigned catalogs** keep working, for servers that don't sign; the server's card says "Not signed: the game can't
  tell whether its catalog was changed."

## Revoked versions

When a version of a mod turns out to hold harmful code, the server revokes it: it goes in the catalog's `revoked`
(signed with the rest), its zip is no longer served, and the catalog offers the newest version that isn't revoked.

- **At the start,** once per start and in the background (the title screen never waits), the game asks each server a
  downloaded mod in the mods folder came from for its catalog: only servers still in the player's list, and none at
  all when no mod came from a server. A revoked version the player has is switched off (from the next start; a restart
  takes it out of the session too) and the Mods screen opens to say so, with the server's note and the version to go
  back to: the last one approved before the bad one (**INSTALL 1.2.0**, downloaded and checked against the catalog's
  size and SHA-256, switched on again through the usual checks when the bad one was on). With no good version the mod
  is only switched off. The Mods screen applies revocations the same way whenever it reads a catalog.
- **A revoked version can't be switched on** from INSTALLED, which says why. In developer mode, **Allow revoked
  versions** on SERVERS lets a developer switch one on to look into it, after a warning each time.
- **A mod taken off a server for its content** (against the server's rules) is simply left out of the catalog:
  nothing is revoked, players who have it keep it as they set it, INSTALLED says "No longer on" the server, and it gets
  no more updates from there.

## Before a downloaded mod runs

A mod downloaded from a server goes into the mods folder switched off. Switching it on, the game first reads its code
on the player's computer:

- **No code:** it is switched on at once ("has no C#: switched on").
- **C#:** the game reads it by meaning, as it compiles it (the same scanner as `tools/mod-review.py`'s C# check, run by
  the game itself; nothing runs), and shows in plain words what it can do, with how many places: uses the internet or
  the network, reads or writes files on your computer, starts or controls other programs, loads or makes code while it
  runs, calls native code, reads or changes system things (the registry, the environment, the clipboard, the camera or
  microphone), uses the game's own parts that reach files or the internet, has patterns that can hide what it does; or
  that it uses none of these; and when part of it doesn't compile, that it couldn't be read. **Turn it on anyway** or
  **Keep it off**. The answer is kept for that download; an update of a mod that is on stays on only when its code can
  do nothing more than before, else it is switched off and asks again.
- **Precompiled code (DLLs):** a DLL can't be read, so a mod from a server with one stays off (and an update that
  brings one switches it off) unless the player turns on **Allow DLLs from servers** on SERVERS; then its summary names
  the DLLs before it is switched on.

The game can't promise what a mod's code does: the summary is what it can see, and servers' own checks come on top.

## The zips

A mod's zip is what Mod Studio's **Share this mod** writes: `<id>/mod.json` and the mod's files, all under `<id>/`.
The game unpacks it into its mods folder as `<id>/` and refuses (and deletes) a zip that:

- has an entry outside `<id>/`, an absolute path, a drive (`C:`), a `..` or `.` part, a backslash, a link, or a name
  Windows can't hold (`con`, `aux`, ... or ending in a dot or space), or two names that differ only in case;
- has no `<id>/mod.json`, or one naming another id;
- is encrypted, holds more than 20000 files, or unpacks to more than 2 GiB.

## Making a server's files

`tools/mod-catalog.py` (Python 3.8 or newer, nothing else) makes them from a folder of approved zips:

```bash
python3 tools/mod-catalog.py approved/ site/ --name "Example Mods" --description "Mods checked by hand."
```

It reads each zip's `mod.json`, refuses a zip the game would refuse or that holds what Share this mod leaves out
(`source/`, `kit/`, `bin/`, `obj/`, hidden files, `.csproj` and backup files), computes each zip's size and SHA-256,
and writes `site/catalog.json`, `site/mods/<id>-<version>.zip` and `site/pictures/`. The catalog is written last, and
files it no longer names are taken out of `mods/` and `pictures/`. Nothing is written while a zip is refused, unless
`--keep-going` (then the refused ones are left out); it exits 1 when any zip was refused.

- **Picture:** `picture.png` (or `picture.jpg`) at the top of the mod's folder, beside its `mod.json` (the game doesn't
  read it as content), else a picture beside the zip with the zip's name (`approved/proto-heroes-1.2.0.png`).
- **Description:** `mod.json`'s `"description"` (Mod Studio keeps fields it doesn't change), else a text file beside the
  zip (`approved/proto-heroes-1.2.0.txt`, up to its first empty line).
- **Name and description of the server:** `--name` and `--description`, else `approved/server.json`
  (`{"name": ..., "description": ...}`).
- **Tags:** worked out again from each zip's files every time, the way the game works them out (so a mod can't be
  mislabelled), followed by the tags its `mod.json` chose from the game's list (others are dropped).
- **Mature:** a mod whose `mod.json` says `"mature": true`, or whose id is in `approved/mature.txt` (one id per line, `#`
  starting a note; `--mature FILE` names another list), is marked mature, its picture written as `maturePicture`. A
  reviewer marks a mod there without changing its zip.
- **Added:** kept from the last `catalog.json` in the output folder for each id, else the time the tool runs.
- One zip per mod in the approved folder, its current version: to update a mod, put its new zip in place of the old one
  and move the old one into `approved/earlier/`, which holds the earlier approved versions (any number per mod, each
  older than the current one). They are listed in the mod's `earlier` and served, so games can go back to one.
- **Revoked versions:** `approved/revoked.json` lists versions found harmful, `[{"id": "lantern-tales", "versions":
  ["1.3.0"], "reason": "malicious", "note": "It sent players' saves to a web address."}]`. They go in the catalog's
  `revoked`, their zips are no longer served (a copy left from before is taken out), and a mod whose current version is
  revoked is offered at its newest version that isn't. A mod taken off for its content isn't revoked: take its zips out
  of `approved/` (and `approved/earlier/`).

**Signing** (needs `openssl`):

```bash
python3 tools/mod-catalog.py --make-key ~/.config/lokr-mod-server/catalog-key.pem
python3 tools/mod-catalog.py approved/ site/ --sign ~/.config/lokr-mod-server/catalog-key.pem
python3 tools/mod-catalog.py --verify site/catalog.json --key ~/.config/lokr-mod-server/catalog-key.pem.pub
```

`--make-key` makes an RSA key of 3072 bits: the private key encrypted with a passphrase `openssl` asks for (readable
only by you), its public half beside it as `KEY.pub`, and prints the key's fingerprint. `--sign` puts the public key
in the catalog and signs it (`openssl` asks for the passphrase), checks the signature before writing anything, and
refuses a key inside the approved or served folder. `--verify` checks a catalog, against the key given or its own.

**Keep the key safe:** it is what games trust. Keep it outside the approved and served folders and out of any git
repository (`~/.config/lokr-mod-server/` is a good place), with a passphrase, and keep a copy offline (a USB stick in a
drawer, the passphrase in a password manager). A lost key can't sign again, and every player would have to remove and
add the server again; a stolen one lets someone sign a catalog of their own.

## Reviewing uploads

`tools/mod-review.py` checks a mod zip someone sent before it goes into the approved folder. It needs Python 3.8 or
newer; the moddable game, bubblewrap (`bwrap`), ClamAV and Pillow each add checks when they are there. Every version
gets every check, updates too: nothing is carried over from an approved version. `tools/mod-review-queue.py` runs it
on each upload for you and publishes what you approve ("Running your own server's review").

```bash
python3 tools/mod-review.py upload.zip --approved approved/ --modder "Someone" --game ~/LoKR-Moddable --out reviews/
```

It writes one report, `<id>-<version>.review.txt` and `.review.json`, of lines: **REFUSE** (don't approve it),
**FLAG** (read it and decide), **NOT RUN** (a check that couldn't run, and why), **NOTE** and **PASS**. It exits 0 when
every check passed, 1 when something is flagged or didn't run, 2 when something is refused. An update's report opens
with what changed; every report ends with each `.cs` file whole, lines with findings marked `>>`.

| Check | What it does |
| --- | --- |
| a. Zip and sizes | The game's zip rules (as `mod-catalog.py` reads them), the bytes counted while unpacking (headers can lie), entries sharing bytes, a file over 1 MiB packed more than 200:1, bytes no file holds. |
| b. Files | Only what mods carry, by folder, name and first bytes: JSON (comments allowed; one that doesn't read is flagged), PNG and JPEG, WAV and OGG, `.txt` and `.md`, C# under `scripts/`, Unity bundles under `bundles/<platform>/`. Anything else is refused, and so is any file that starts like a program. |
| c. The game's content check | With `--game` and bubblewrap: the game loads the mod as a player's game would, beside the approved mods it needs or shares ids with, with its checks at load (the C# compiled and its `[ModInit]` run, patches applied, pictures, sounds, bundles, text and every content folder read), in a sandbox with no network, an empty home, the game read-only and the mods in a throwaway folder. What loaded or was skipped and why, the game's errors, warnings and conflicts, what it adds or puts in place of the game's own, its log lines, and files written in its home other than the game's own. (`check-content.sh --mods DIR --added` checks more, headless fights included, in the Unity project.) With `strace` installed, connections tried and programs started are refused and files opened for writing outside the game and the mods are flagged. Loading a mod runs its C#, so this never runs unsandboxed. |
| d. Copies of the game's files | Against an index made once from your own copy of the game (`--make-index`, from Steam's copy and a rip if you give `--rip`; kept in `~/.cache/lokr-mod-review/`, never shared, since it names the game's files): a file the same as one of the game's is refused, a picture with one of the game's pixels refused, one that looks like one of them flagged. What is inside bundles isn't compared; cropped or redrawn art gets past. |
| e. Malware scan | ClamAV's `clamscan` over the zip and its files, when ClamAV is installed and has signatures (`freshclam` fetches them; this tool never does; `--clamav-db DIR`). It knows only known malware. |
| f. The C# | With `--game`: the game's own scanner (the moddable game run with `-lokr-review-scan`, which only reads the code) reads the scripts by meaning, so aliases, `using static`, `var` and base classes hide nothing: files, the game's folders, the network, other programs, code loaded or compiled while running, reflection, `dynamic`, native calls, the registry, environment and stored settings, the game's own parts that reach files or the network (saves, mod servers, bug reports, the developer link), and hiding patterns (long encoded strings and lists of bytes, bytes turned into text, encryption, risky names in text, web addresses, invisible characters, `#line`, threads and timers, marked when in `[ModInit]`). Each is a FLAG with its file and line; code that doesn't compile against this game is flagged too, since it couldn't be read. |
| g. DLLs | Refused: send the C# as source in `scripts/`, which the game compiles and the review reads. |
| h. Changes | Against the approved zip of the same mod (or `--previous`): the files added, removed and changed, the C# diff first, then the other text files', and each risky use the new version's C# adds. |
| i. Clashes | Against `--approved`: an id another modder owns, or a version not newer than the approved one, is refused; an author who isn't `--modder` (who sent it) is refused; a name another mod shows, a need the server lacks, and ids another mod has too (units, abilities, quests, items, text keys, assets, maps, C# classes, ...) are flagged, or noted when the upload depends on that mod (an intended patch or replacement). |
| j. Mature content | Whether `mod.json` says `"mature": true`, and words in its text and file names that suggest mature content (flagged when it doesn't say so). No check judges a picture. |

**The server's rules** are its own: `rules.json` (`--rules`, else `APPROVED/rules.json`; an example is
`tools/mod-review-rules.example.json`). `refuse` lists what the server doesn't take and `matureOnlyTagged` what must
say it is mature; both become questions at the report's end. `ask` adds questions, `words` (`mature`, `refuse`) adds
words that flag, and `limits.zip` is the biggest zip taken, in bytes. The game enforces none of them.

**Approved mods' ids** are kept in `APPROVED/contents/<id>.json`, written when a mod is approved (`mod-review-queue.py approve`): `{"id", "version",
"owner", "sha256", "contents": [[kind, id], ...]}`, the owner being who may send its updates and `contents` what the
report's JSON lists. It is read when its `sha256` is the approved zip's; otherwise the ids are read from the zip and its
author counts as the owner.

**The game's commands** the tool runs (the moddable Linux or Windows game, headless): `-lokr-review-scan DIR
-lokr-review-out FILE` reads the C# of each mod in `DIR` and writes JSON of each one's findings; `-lokr-review-check DIR
-lokr-review-out FILE` loads the mods in `DIR` and checks them, which runs their C#: only in a sandbox.

**What no check can promise:** a mod's C# is ordinary code that can do anything the game can. It can hide what it does
behind the game's own helpers, names built while it runs, a date, or a check for a sandbox; a quiet sandbox run proves
little; ClamAV knows only known malware; pictures and words are for a person to judge. The review lowers the risk, it
can't remove it, so a server says its mods are checked by hand, never that they are safe.

## Running your own server's review

`tools/mod-review-queue.py` runs the whole review on your computer: uploads wait in a queue, each is reviewed in full by
`mod-review.py`, you read its page and decide, and approving makes and signs the catalog with `mod-catalog.py` and
publishes it. It needs Python 3.8 or newer and git; rsync to publish, openssl to sign; the moddable game and bubblewrap
for the game's checks, ClamAV for the malware scan. Nothing leaves your computer unless you pass `--publish`.

1. **Set it up once:**

   ```bash
   python3 tools/mod-review-queue.py init --make-key ~/.config/lokr-mod-server/catalog-key.pem
   ```

   It asks where the queue, the uploads, the approved mods and the server's files go (Enter keeps the default in
   brackets), the server's name and description, where to publish (an rsync target such as `deploy@server:` or a
   folder; blank to copy the files yourself), and the moddable game's folder. It makes the folders, makes the approved
   folder a git repository (each approval is a commit, as your own git name and email), puts the example rules in
   `approved/rules.json`, makes the signing key (`openssl` asks for its passphrase; keep a copy offline, "Signatures")
   and writes the settings to `~/.config/lokr-mod-server/config.json` (on Windows `%APPDATA%\lokr-mod-server\`). Every
   answer is also an option (`--queue`, `--approved`, `--site`, `--target`, `--game`, `--key`, ...; `--yes` takes the
   defaults). Then write your server's rules in `approved/rules.json`, and make the index of the game's files once
   (`python3 tools/mod-review.py --make-index`).
2. **When a modder sends a mod,** put its zip in the queue folder, with `NAME.json` beside it saying who sent it
   (`{"modder": "Someone", "note": "what they said"}`); or a folder holding the zip and a `meta.json`.
3. **Review it:** `python3 tools/mod-review-queue.py pull` takes every new zip out of the queue into the uploads folder and
   reviews each in the background, one at a time (minutes a mod with the game's checks; `--wait` reviews while you
   wait). It also reviews again any upload whose review is older than your last approval or your rules.
4. **See what waits:** `list` shows each upload's number, state, who sent it, the mod, its version and size, whether
   it has C#, the review's refused, flagged, not run and passed lines, and whether it is new or an update (`--all`
   shows decided uploads too, `--approved` the server's mods, with their earlier and revoked versions).
5. **Read it:** `show 3` writes upload 3's page and opens it in your browser: the checks and their lines, the mod as
   players see it (picture, name, description, author, its worked-out tags next to the ones its maker chose), the
   questions your rules ask, what changed since the approved version with each diff, the sandbox's lines, every `.cs`
   whole with the scanner's findings marked, and every file (pictures shown, sounds playable, text readable).
6. **Decide:**
   - `reject 3 --reason "Please credit the art you used."` keeps the reason for the modder; the zip stays out.
   - `approve 3` puts the zip in the approved folder as `<id>-<version>.zip`, moves the version before it to
     `earlier/`, writes its ids to `contents/<id>.json` and its review to `reviews/`, commits them, and makes the
     server's files in the site folder, signed with your key. A review that refused something is approved only with
     `--override "why"`, kept in the commit; no override approves what the game or the catalog would refuse.
   - Without `--publish` it says what it would publish; `approve 3 --publish` (or later `site --publish`) sends the site
     with rsync: every file but the catalog, then `catalog.json`, then takes away the files the catalog no longer names.
7. **Updates** come the same way and get every check again; approving one that was reviewed before another approval
   asks you to review it again (`pull`, or `review 3`), since the approved mods it is compared with changed.
8. **Taking a mod down:**
   - Against your rules (hateful, illegal, not the modder's to share): `take-down MOD --reason "..."` takes its zips out
     of the approved folder and the catalog. Nothing is revoked: players who have it keep it. The id stays its
     owner's (`approved/taken-down.json`), so another modder's upload of it is refused.
   - Harmful code: `revoke MOD 1.3.0 --note "It sent players' saves to a web address."` lists the version in
     `approved/revoked.json`; games switch it off and the catalog offers the last version approved before it.
   - Both take `--publish`, and both are commits in the approved folder.

**What is kept where:** the uploads folder holds one folder per upload (`upload.zip`, `upload.json` with who sent it,
`status.json` with each decision and its reason, `review.json` and `review.txt`, `page/`), `reviews.log` of the
background reviews and `published.json` (what was last published where). The approved folder holds the approved zips,
`earlier/`, `contents/`, `reviews/`, `revoked.json`, `taken-down.json`, `server.json`, `rules.json` and `mature.txt`;
its git history is the record of every decision. The site folder is exactly what is published.

## Taking uploads on your server

`tools/mod-upload-server.py` lets modders you gave an invite key upload their zips. Uploads wait in a private data
folder that is never served; nothing is public until you approve it and publish. It needs Python 3.8 or newer and, on
the server, three files side by side: `mod-upload-server.py`, `mod-catalog.py` and `mod-web.py`.

| Address | What |
| --- | --- |
| `/upload` | A form: invite key, the zip, a note to the reviewer. |
| `/status` | A modder enters their key and sees their uploads: waiting, approved, rejected and why. |
| `/rules` | What is accepted; the server's own lines come from `rules.json` in the data folder. |
| `POST /api/upload` | The same upload for programs: `Authorization: Bearer KEY`, multipart `zip` and `note`; 201 with `{id, mod, version, state, reason, received, time}`, else `{error}`. |
| `GET /api/uploads/ID` | That record, for the sending modder's key only. |

At upload it checks only what is cheap: the size, the game's zip rules, that `mod.json`'s author is the key's name and
that the mod id isn't another modder's. Limits: 64 MiB a zip, 3 waiting and 5 a day per modder, 2 GiB waiting in all,
30 posts an hour per address. Keys are kept only as their SHA-256.

Run it as its own user, behind your web server:

```
[Service]
User=lokr-mods
ExecStart=/usr/bin/python3 /srv/lokr-mods/app/mod-upload-server.py --data /srv/lokr-mods/data serve
Restart=on-failure
UMask=0077
NoNewPrivileges=true
ProtectSystem=strict
ProtectHome=true
PrivateTmp=true
ReadWritePaths=/srv/lokr-mods/data
```

With Caddy, send only these addresses to it and keep the rest as files:

```
mods.example.org {
	@uploads path /upload /status /rules /api/*
	handle @uploads {
		reverse_proxy 127.0.0.1:8787
	}
	handle {
		root * /srv/lokr-mods/site
		file_server
	}
}
```

Your computer takes the queue over ssh with a key that can do nothing else. In that user's `authorized_keys`:

```
command="python3 /srv/lokr-mods/app/mod-upload-server.py --data /srv/lokr-mods/data forced",restrict ssh-ed25519 AAAA... review
```

Then run `init` again with `--server 'ssh -i ~/.ssh/review-key lokr-mods@your.server'`. `pull` takes the server's
uploads (and still the queue folder's), and every decision shows on the modder's status page.

## The review desk

`python3 tools/mod-review-queue.py desk` serves the review as web pages: what waits, each upload's review page with
Approve and Reject, the approved mods with Take down and Switch off, invite keys, and Publish. It prints its addresses
and a login token. It listens on this computer and, when Tailscale is running, its tailnet address, so a phone on your
tailnet can use it; it refuses public addresses. Never put it behind a public web server.

- It looks for new uploads every 5 minutes (`--pull-every`), and on its button.
- Uploads with malware found or a precompiled DLL are rejected by themselves, with the reason filled in.
- Approve, take down and switch off change the approved folder only; **Publish** then makes, signs and sends the site.
  The signing key's passphrase is typed there, handed to `openssl` on its standard input, and never stored or logged.

## Hosting

Any web server that serves files works. Upload the files first and `catalog.json` last, so the catalog never names a
file that isn't there yet. With Caddy:

```
mods.example.org {
	root * /srv/lokr-mods/site
	file_server
	header /catalog.json Cache-Control "no-cache"
}
```

Caddy gets the https certificate itself. Behind a cache (a CDN), let `catalog.json` be checked again on every request
and the zips and pictures be kept: their names change with each version.

## What the game sends

Only plain GET requests for `catalog.json`, the pictures and the zips, with the game's User-Agent
(`LoKR-Moddable-Game/<version> (content API <x.y>; Unity <version>; <platform>)`): no cookies, accounts, ids or lists
of mods. It asks a server while the player has the Mods screen open (Browse, or Installed checking for updates), and
once at the game's start for the catalog of each server a downloaded mod in the mods folder came from (for revoked
versions; none without such mods), never during play, and never a server the player hasn't agreed to after the
warning.

| Limit | |
| --- | --- |
| `catalog.json` | up to 4 MiB, 20 seconds |
| a picture | up to 1 MiB, 20 seconds |
| a zip | up to 512 MiB and exactly `size`; stopped after 30 seconds without data, or after 60 seconds plus 15 per MiB |
