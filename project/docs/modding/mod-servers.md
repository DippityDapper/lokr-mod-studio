# Mod servers

A mod server is a web address that serves a `catalog.json` and the files beside it. The moddable game's Mods screen
(MODS on the title screen) reads it: players browse every server they added, download a mod with one button, and turn
it on when they want it. Anyone can run one; it is static files, so any web server works.

## What players see

- **Installed:** the mods in the mods folder, each switched on or off, removed (the game asks first), and marked when
  the server it came from has a newer version (UPDATE).
- **Browse:** every added server's mods with their picture, name, author, version, size, short description, what they
  need, and a clear mark on mods that carry C#. DOWNLOAD fetches the zip, checks its size and SHA-256 against the
  catalog (a zip that doesn't match is deleted), unpacks it into the mods folder, and leaves the mod **off** until the
  player turns it on. A mod the player already has is updated only when it came from that server; one of their own
  (or from another server) is replaced only after they say yes, and their copy is kept.
- **Servers:** the game's own server (`https://lokr-mods.dippd.app`) is there from the start; players add others by
  their address and remove any. Adding a server, and browsing one for the first time, shows a warning: only add servers
  you trust, since a mod's C# runs on your computer like any program.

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
      "updated": "2026-12-30T12:00:00Z"
    }
  ]
}
```

| Field | What |
| --- | --- |
| `format` | The catalog format, `1`. A game that reads an older format says the server needs a newer game and shows none of its mods. Fields added later don't change it; the game skips fields it doesn't know. |
| `name`, `description` | The server's name and a sentence about it (up to 80 and 500 characters). |
| `updated` | When the catalog last changed (UTC, `YYYY-MM-DDTHH:MM:SSZ`). |
| `mods` | One entry per mod (up to 1000), one version each. |
| `id` | The mod's id, as its `mod.json` has it: letters, digits, `.`, `_` and `-`, starting with a letter or digit, up to 64. It is also the mod's folder name. |
| `name`, `author` | As players read them (up to 80 characters each; `name` defaults to the id). |
| `version` | The mod's version as the game compares versions (`1.2.0`; `README.md`, "What a mod is"). Updates are offered when it is newer than the player's. |
| `description` | One or two sentences (up to 300 characters). |
| `picture` | Optional: a PNG or JPEG, up to 1 MiB and 1024x1024 pixels. |
| `download` | The mod's zip. |
| `size`, `sha256` | The zip's size in bytes and its SHA-256 (64 lowercase hex digits). The game refuses a download that differs in either. |
| `needs` | The mods it needs: `{"id": ..., "version": a range}` (the version optional), as its `mod.json`'s `dependencies`. |
| `gameApi` | Optional: the content API version it was made for (`content-api.md`). Browse says when it needs a newer game. |
| `csharp` | Whether the zip carries C# (`.cs` or `.dll` files). Browse marks these mods. |
| `updated` | When this version went up. |

**Addresses** (`picture`, `download`) are relative to the catalog's address, as in a web page (`mods/x.zip` next to
`catalog.json`), or whole `https://` addresses, for files kept elsewhere (object storage). The game follows up to five
redirects.

**Signatures:** a later format may let a server sign its catalog. `signature` is kept for it; no game checks one yet.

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
- One zip per mod: to update a mod, put its new zip in place of the old one and run the tool again.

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
of mods. It asks a server only while the player has the Mods screen open (Browse, or Installed checking for updates),
never at the game's start or during play, and never a server the player hasn't agreed to after the warning.

| Limit | |
| --- | --- |
| `catalog.json` | up to 4 MiB, 20 seconds |
| a picture | up to 1 MiB, 20 seconds |
| a zip | up to 512 MiB and exactly `size`; stopped after 30 seconds without data, or after 60 seconds plus 15 per MiB |
