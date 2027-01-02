# Node markers and comics of your own

Content API 3.31. A mod can give its quests their own markers on the map, and show its own comics, with pictures
alone: no Unity and no asset bundle. Pictures are still images or animated pictures (a folder of frames `0.png`,
`1.png`, ..., with an optional `flipbook.json`: `mod-assets.md`, "Animated pictures").

## Node markers

A marker is a folder with a `marker.json`, in `assets/scenario/`, and the pictures it uses:

```
Mods/my-mod/assets/scenario/MyCamp/
  marker.json
  camp.png              a still picture
  camp_burning/         an animated picture: 0.png, 1.png, ... (and flipbook.json)
  camp_ashes.png
```

A quest shows it with `"visual": "MyCamp"` (`quest-json.md`), as it would name one of the game's markers.

```json
{
	"states": {
		"default": { "picture": "camp" },
		"solved": { "into": "camp_burning", "picture": "camp_ashes" },
		"burning": { "picture": "camp_fire", "sound": "fire" }
	},
	"offset": [0, 0.2],
	"scale": 1
}
```

| Key | Value |
|---|---|
| `states` | The marker's looks, by name. The game sets three itself: `default` when the node gets its quest, `solved` after a won fight, and `escaped` after leaving or losing one (`solved` when the marker has no `escaped`). A quest sets any of them, or one of your own, with `{"setNodeVisualState": "burning"}`. |
| `states.<name>.picture` | The picture the state shows, in a loop when it is animated. Without it the state shows nothing (or the last frame of `into`). |
| `states.<name>.into` | A picture played once as the state starts, before `picture`. It isn't played when the map loads with the state already set. |
| `states.<name>.sound` | A sound played as the state starts: the mod's (`assets/sounds/`) or one of the game's. |
| `offset` | `[x, y]` in map units from the node. Default `[0, 0]`. |
| `scale` | How big it draws. Default 1: 100 pixels of a picture are one map unit. |
| `filter` | `"point"` (sharp pixels) or `"smooth"` for its pictures; the mod's default otherwise (`mod-assets.md`). |

- A picture stands on the node: its bottom middle is at the node, plus `offset`.
- A picture is looked for in the marker's folder first (a PNG or a folder of frames of that name), then in the
  mod's `art/` and `assets/images/`, then in the game's images.
- The marker is hidden until its node is revealed, then fades in, as the game's markers do.
- A step asking for a state the marker hasn't keeps the state it shows, and the game logs a warning. (The game's
  own markers show nothing then.) Headless runs agree: a state counts as there only if `states` has it.
- The state a node shows is kept with the run, so it stays after a save.

What the game checks as it loads the marker: unknown keys, a state that isn't an object, a state's unknown keys, a
`picture`, `into` or `sound` that isn't a name, an `offset` that isn't `[x, y]`, a `scale` that isn't above 0. Any
of these and the marker doesn't load (an error in the content report; its nodes show no marker). A picture that
isn't there, or no `default` state (the marker then shows nothing until a step sets a state), is a warning.

## Comics

A comic is a folder with a `comic.json`, in `assets/scenario/`, and its pictures:

```
Mods/my-mod/assets/scenario/MyIntro/
  comic.json
  intro1.png
  intro2.png
  intro2a.png
  intro2b/              an animated panel: 0.png, 1.png, ...
```

A quest shows it with the step `{"comic": "MyIntro"}`, or the game's `{"helper": "ShowComic", "args":
["MyIntro"]}`; the quest goes on once it has been read.

```json
{
	"pages": [
		{ "picture": "intro1" },
		{ "picture": "intro2", "panels": ["intro2a", "intro2b"] }
	],
	"music": true
}
```

| Key | Value |
|---|---|
| `pages` | The pages, in order. |
| `pages[].picture` | The page's picture, fitted to the screen. |
| `pages[].panels` | Pictures drawn over the page one tap at a time, fitted the same way: draw each panel the page's size, clear around it. |
| `music` | `true`: the game's comic music plays while it shows. Default `false`: the map's music goes on. |
| `filter` | `"point"` or `"smooth"` for its pictures, as for markers. |

It plays as the game's comics do. Each picture comes in; a tap (or Submit, or Cancel on a pad) while it is still
coming in shows it at once, and the next tap goes on: the page's next panel, then the next page. The last tap
closes the comic. The game's next and skip sounds play, and the words under it are the game's `COMIC_NEXT_PAGE_TEXT`
and `COMIC_TAP_TO_CONTINUE`. Pictures are looked for as a marker's are. The text of a comic is in its pictures, so it
isn't translated.

What the game checks: unknown keys, a page that isn't an object or has neither `picture` nor `panels`, a `picture`
that isn't a name, `panels` that isn't a list of names, a `music` that isn't true or false. A picture that isn't
there is a warning, and the comic shows without it.

## For Mod Studio and C#

- `ModMarkers.Check(spec)` and `ModComics.Check(spec)`: what is wrong with a file, in plain words.
- `ModMarkers.Warnings(spec)`, `ModMarkers.States(spec)`, `ModMarkers.States(name)` (a loaded mod's marker),
  `ModComics.Pages(spec)`, `ModComics.Music(spec)`.
- `ModMarkers.Build(spec, name, pictures, warnings, parent)` and `ModComics.Build(...)`: the game's own builders,
  with pictures found by the caller.
