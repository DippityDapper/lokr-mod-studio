# Example art for the tutorials

Free art to follow the tutorials with. None of it is the game's.

- **The heroes** (Proto Blade, Proto Marksman, Proto Arcanist) are the **Pixel Prototype Player** pack, the same art as
  Mod Studio's Examples: its licence lets it be modified, or used personally and commercially, with no credit required.
  We credit it anyway, with thanks.
- **The effects** (the arcane bolt and burst, the laser beam) are from **PVFX Foundry** by Studio Deimos
  (pvfx.deimos.studio), released under Creative Commons Zero (CC0 1.0): free for any project, no credit required. As the
  pack suggests: *VFX from PVFX Foundry by Studio Deimos*.
- **Grub the Zombie** and the stand-ins are from Kenney's **Toon Characters 1.0** (www.kenney.nl), CC0: free to use in
  any project, credit not required (it's given here; the licence is `Kenney-Toon-Characters-License.txt`).

`tools/examples/make-tutorial-art.sh` makes the heroes' and effects' files again from the Examples' art and PVFX Foundry.

| File or folder | What it is | Used in |
|---|---|---|
| `proto-blade.aseprite` | Proto Blade, the melee hero, as one Aseprite file (96 by 84 pixels, one layer, Body): tags `Idle`, `Walk`, `Attack`, `Spin`, `Slam`, `Cast`, `Hurt`, `Dodge`, `Victory` and `Die`, each frame's time as drawn | [Tutorial 5](../05-art-aseprite.md) |
| `proto-blade-odd-names.aseprite` | Proto Blade's Aseprite file with its tags named as an animator might name them: `blade_breathe_loop`, `blade_dash`, `blade_big_swing`, `ouch`, `yay`, `blade_faint` and `zap_v2` (`Spin`, `Slam` and `Dodge` as they were; made by `prototypes/aseprite/tools/rename-tags.py`) | [Tutorial 5](../05-art-aseprite.md#what-each-tag-plays-as) |
| `proto-arcanist.png`, `proto-arcanist.json` | Proto Arcanist, the magic hero, as Aseprite's own sprite sheet export (packed and trimmed, JSON Hash with its tags: `Idle`, `Walk`, `Attack`, `Cast`, `Nova`, `Pull`, `Hurt`, `Dodge`, `Victory`, `Die`) | [Tutorial 5](../05-art-aseprite.md#a-sprite-sheet-exported-from-aseprite) |
| `proto-blade-krita/` | Proto Blade as one Krita file per animation: `Idle.kra` (a still), `Walk.kra` (8 frames), `Attack.kra` (8 frames, three of them held, 11 in all) | [Tutorial 6](../06-art-krita.md) |
| `proto-blade-storyboard.kra` | Proto Blade as one Krita file with storyboard scenes `Stand`, `Walk` and `Attack` | [Tutorial 6](../06-art-krita.md) |
| `proto-marksman/` | Proto Marksman, the ranged hero, as PNG frames: a folder per animation (`Idle`, `Walk`, `Attack`, `Cast`, `Signal`, `Hurt`, `Dodge`, `Victory`, `Die`), pictures numbered from `0.png` | [Tutorial 7](../07-art-png-frames.md) |
| `grub-frames/` | Grub, Kenney's zombie, as PNG frames: a folder per animation (`Idle`, `Walk`, `Attack`, `Hurt`), pictures numbered from `0.png` | [Tutorial 7](../07-art-png-frames.md#an-enemy-grub-the-zombie) |
| `grub-sheet.png` | Grub as Kenney's own tilesheet: one PNG of 9 by 5 frames, each 96 by 128 pixels | [Tutorial 7](../07-art-png-frames.md#a-sprite-sheet) |
| `grub-poses/` | Grub as Kenney's pack of named poses: `character_zombie_idle.png`, `character_zombie_walk0.png` to `walk7`, `attack0` to `attack2`, `hit`, `duck`, `fallDown` and 30 more | [Tutorial 7](../07-art-png-frames.md#a-pack-of-named-poses) |
| `proto-blade.psd` | Proto Blade as one Photoshop file: groups `Idle`, `Walk 10fps`, `Attack (20 fps)`, `Hurt` and `Cheer`, a white `Background` and a `Shadow` outside them, a hidden `feet` layer and a `_ref` guide layer, all four left out | [Tutorial 26](../26-art-photoshop.md) |
| `proto-blade-big/` | Proto Blade as PNG frames twelve times as big as its Aseprite file (768 by 624 pixels): `Idle`, `Walk`, `Attack`, `Hurt` | [Tutorial 28](../28-big-art-and-detail.md) |
| `arcane-bolt/` | A projectile's eight frames: PVFX Foundry's arcane bolt in flight, drawn pointing right, 55 by 24 pixels at the size drawn (pixel art: draw it with **Sharp pixels**) | [Tutorial 38](../38-effects-and-projectiles.md) |
| `arcane-burst/` | A hit effect's twenty frames: PVFX Foundry's arcane burst, drawn round the middle of its canvas, 66 by 56 pixels (pixel art, as the bolt) | [Tutorials 37](../37-words-icons-and-languages.md), [38](../38-effects-and-projectiles.md) and [56](../56-layered-particles.md) |
| `laser-beam/` | A ray's eight frames: PVFX Foundry's laser beam, a band 128 by 23 pixels with a flare where it starts | [Tutorial 55](../55-rays-lightning-and-particle-shots.md) |
| `older-mods/Mods/Bog Pack/` | A made-up older mod in the DLL mod's layout: a hero (`RLHeroes`), an ability (`NewAbilities`), its roster entry, text in English and Spanish, an icon, two portraits drawn from the stand-in hero, three beeps as its sounds, a Lua script and a readme (the two pieces the importer leaves out) | [Tutorial 44](../44-import-older-mods.md) |
| `my-shader/` | A shader of our own, `My Mod/Stripes` (`MyStripes.shader`: moving stripes over the picture), its material `my-stripes`, the build script `Editor/BuildModBundles.cs`, and the bundle they make, `bundles/Linux/shaders.my-mod` and `bundles/Windows/shaders.my-mod` (built with it in Unity 2020.3.18f1) | [Tutorial 57](../57-own-shader-with-unity.md) |
| `stand-ins/` | Kenney's male adventurer and robot as PNG frames: only for the tutorials' pictures, where they stand in for the game's own characters | (the pictures) |

The tutorials' pictures are made from these by `tools/tutorial-pictures.sh`.
