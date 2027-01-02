# Our own bundle's art

Everything in this folder is ours or CC0, and nothing of Ironhide's is here (OwnBundleBuild refuses to build
otherwise, and `tools/own-bundle.sh check` checks the built bundle against the game's own files).

- `Shaders/`, `Materials/`, `Effects/`: written for this project (the shaders by `tools/own-bundle-shaders.py`).
- `Interface/`: by Kenney (www.kenney.nl), UI Pack - Adventure (panel_brown, panel_grey, button_brown, button_grey,
  checkbox_brown_empty, checkbox_brown_checked, progress_green, progress_transparent), renamed; and the game's own mod
  menus' pieces (`menu-*.png`: the Mods screen, mod settings, the developer menu and the hooks' panels), recoloured to
  the game's browns, golds and parchment by `tools/make-menu-look.py`: from UI Pack 2.0 its Grey set's
  button_rectangle_depth_gradient, button_rectangle_gradient, button_rectangle_depth_flat, button_square_flat,
  check_square_grey and check_square_grey_checkmark, and its Extra set's input_square, input_outline_square,
  input_rectangle, input_outline_rectangle and divider; from UI Pack - Adventure panel_brown_dark_corners_b (the
  window) and banner_classic_curtain (the title ribbon).
- `Textures/`: by Kenney, Particle Pack (star_06, light_01, spark_01, circle_05), resized to 128 pixels.
- `Fonts/`: Noto Sans Regular and Bold (the hooks' panels' font, `docs/modding/hooks.md`), copyright 2022 The Noto
  Project Authors (https://github.com/notofonts/latin-greek-cyrillic), under the SIL Open Font License 1.1, unchanged
  (the same files as Mod Studio's theme); the licence's text is beside them (`Fonts/NotoSans-OFL.txt`) and in each
  font's name table.

Kenney's art is released under Creative Commons Zero (CC0 1.0, http://creativecommons.org/publicdomain/zero/1.0/):
free to use, change and share in any project, with no credit required. We credit Kenney anyway, with thanks.
