# Third-party notices

No third-party code is shipped in this repository; the art, sounds and fonts below are, under their own licences.
The builder fetches or uses these on your machine:

- **AssetRipper** 2.0.0.0 (GPL-3.0), downloaded from its GitHub releases and checked by hash, rips your copy of
  the game. It is run as a separate program; none of its code is in this repository.
- **Roslyn** (Microsoft.CodeAnalysis.CSharp and its System.* dependencies, MIT), fetched from NuGet at a pinned
  version, compiles mods' C# in the moddable game.
- **Unity** 2020.3.18f1, installed by you through Unity Hub, under Unity's own terms (the Unity builder only).
- **The .NET SDK** (MIT), installed by you, compiles the game's code and builds the no-Unity builder's data tool
  (`builder/lokr-game.py`); that tool's one library, **AssetsTools.NET** 3.0.0 (MIT), is fetched from NuGet by the
  SDK, checked against its lock file's hash. With the installer, the .NET runtime (below) is enough instead.
- The game's own libraries (DOTween, DOTween Pro, Odin Inspector, LeanTouch, TextMeshPro, Steamworks.NET and
  others) come out of your copy of the game, as the game ships them, under their owners' terms.

Some of the moddable game's own bundle's art (`project/ExportedProject/Assets/OwnBundle/`: interface pieces and
particle textures) is by **Kenney** (www.kenney.nl), released under Creative Commons Zero (CC0 1.0): free to use,
change and share, no credit required; we credit Kenney anyway, with thanks. Some are resized, renamed or recoloured
from the originals (the mod menus' pieces by `tools/make-menu-look.py`); `OwnBundle/CREDITS.md` lists which pack each
comes from. Its fonts (`OwnBundle/Fonts/`, the panels' font)
are **Noto Sans** Regular and Bold by the Noto Project Authors, under the SIL Open Font License 1.1, unchanged; the
licence's text is beside them (`OwnBundle/Fonts/NotoSans-OFL.txt`).

Mod Studio (`mod-studio/`) ships others' work in its default theme, its Examples and its tutorials:
- **Kenney**'s UI Pack 2.0 (www.kenney.nl, CC0 1.0): the theme's pictures (most darkened by our theme tool) and click
  sounds (`mod-studio/packages/com.lokr.studio/Runtime/Resources/StudioTheme/`), credited in its `CREDITS.md`;
  Kenney's Toon Characters 1.0 (CC0 1.0) in the tutorials' example art (Grub the Zombie and the pictures' stand-ins,
  `mod-studio/docs/tutorials/art/`, its `README.md` and the Toon Characters licence beside it); Kenney's
  Interface Sounds and Game Icons (CC0 1.0) for the Examples' chime and speaker; and Kenney's Cartography Pack, Pirate
  Pack and Background Elements Redux (CC0 1.0) for the map and atlas Examples' parchment, ink drawings, sea, sand,
  palms and hills (`Examples~/map/`, `Examples~/atlas/`).
- **The Pixel Prototype Player** pack: the Examples' heroes (Proto Blade, Proto Marksman and Proto Arcanist,
  `mod-studio/packages/com.lokr.studio/Examples~/`) and the tutorials' heroes made from them. Its licence lets it be
  modified, or used personally and commercially, with no credit required; we credit it anyway, with thanks.
- **PVFX Foundry** by Studio Deimos (pvfx.deimos.studio, CC0 1.0): the Examples' and the tutorials' effects, and the
  Examples' ability icons made from them. *VFX from PVFX Foundry by Studio Deimos.*
- Which file comes from which pack, and how it was changed: `Examples~/CREDITS.md` and the tutorials' `art/README.md`.
- **Noto Sans** (Regular and Bold), copyright 2022 The Noto Project Authors
  (https://github.com/notofonts/latin-greek-cyrillic), under the SIL Open Font License 1.1, unchanged; the licence's
  text is beside the fonts (`StudioTheme/NotoSans-OFL.txt`) and in each font's name table.
- **DejaVu Sans Mono** (the code boxes' font), Bitstream Vera Fonts copyright Bitstream, Inc., with the DejaVu changes in
  the public domain (https://dejavu-fonts.github.io), unchanged; the licence's text is beside the font
  (`StudioTheme/DejaVuSansMono-LICENSE.txt`).

The LoKR Moddable installer (built by `installer/build.sh` from this repository, downloaded from the Releases page)
carries this repository's builder and Mod Studio (MIT), the builder's data tool and C# compiler built from
`builder/unityless/` (our own work, MIT) with **AssetsTools.NET** 3.0.0 and **Roslyn** (Microsoft.CodeAnalysis.CSharp
3.3.1 and its System.* dependencies, all MIT) beside them, and Mod Studio's icon (drawn for it, MIT). On your machine it
fetches into its own folder, each checked by its length and SHA-256 (`installer/fetch.json`):
- **Python** (Windows only: the official embeddable package from python.org, under the Python Software Foundation
  License), which runs the builder; on Linux your system's own Python 3 runs it;
- **the .NET runtime** 10 (MIT, from Microsoft), which runs the data tool and the C# compiler;
- and the builder fetches **AssetRipper** as above.
