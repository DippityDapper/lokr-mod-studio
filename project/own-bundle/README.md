# Our own bundle, built

`Linux/lokr-modding` (the native Linux build) and `Windows/lokr-modding` (Direct3D 11: the no-Unity copy of the Steam
game) are our own asset bundle, built from `ExportedProject/Assets/OwnBundle/` by `tools/own-bundle.sh build` and
kept here so the builder ships them without Unity. `contents.txt` beside each lists every object in it, as
`tools/own-bundle.sh check` found it when it checked the bundle holds nothing of the game's. Generated: never edit by
hand; rebuild and check after changing the sources (`docs/modding/shader-presets.md`).
