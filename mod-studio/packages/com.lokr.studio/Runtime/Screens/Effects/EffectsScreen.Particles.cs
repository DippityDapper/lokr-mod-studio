using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Lokr.Studio.Art;
using Lokr.Studio.Effects;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The effects screen's particle effects (F5): its layers as cards (picked, shown or hidden on the stage while editing, moved up and down, taken out; + Add a layer from sparks, a smoke puff, a magic burst, a glow, a trail, a ring or a copy), then the picked layer's settings in parts that fold (open when in use): its picture and sprite sheet, its colour and colour over its life (a gradient bar with presets in words), how many (a rate or bursts), its life, speed and size and its size over its life (a curve graph with presets), turning, slowing and drifting, where its particles start, its time and gravity, wobble, trails, more particles where they die or are born, how it is drawn and the rest of Unity's modules in words (ParticleModules: every setting the game reads has a row); then where the effect shows, when, its sound, shake and whether the fight waits. Every change goes to the session at once, the stage playing the layers as the game does.</summary>
	public sealed partial class EffectsScreen
	{
		private readonly Dictionary<string, bool> particleParts = new Dictionary<string, bool>();

		private int particleLayer;

		private static readonly string[] OpenParts = { "picture", "colour", "amount", "life" };

		/// <summary>A particle effect's settings: its layers, the picked layer's parts, then the effect's own settings.</summary>
		private void ParticleSettings(ParticleDraft draft)
		{
			if (draft.LayersKept)
			{
				Note(StudioText.Get("effects.layers.kept", ("file", draft.Name + ".json")), "text");
				ParticleEffectSettings(draft);
				return;
			}
			LayersList(draft);
			particleLayer = session.Layer;
			ParticleLayer layer = draft.Layers[particleLayer];
			Heading(StudioText.Get("effects.layers.settings", ("number", particleLayer + 1), ("name", LayerName(layer, particleLayer))));
			TypeName("layer name", StudioText.Get("effects.layers.rename"), layer.Name ?? "", typed => typed.Trim().Length > 60 ? StudioText.Sentence(StudioText.Get("effects.layers.name_wrong", ("typed", typed.Trim()))) : null, typed =>
			{
				string why = session.RenameLayer(typed, particleLayer);
				if (why != null)
				{
					Debug.LogWarning("STUDIO_EFFECTS " + why);
				}
			}, StudioText.Get("effects.layers.rename_hint"));
			CrowdWarning(layer);
			Part("picture", Picture(layer), () => PicturePart(layer));
			Part("colour", ColourInUse(layer), () => ColourPart(layer));
			Part("amount", null, () => AmountPart(layer));
			Part("life", SizeInUse(layer), () => LifePart(layer));
			Part("turning", InUse(layer, "main.startRotation", "rotationOverLifetime", "rotationBySpeed"), () => TurningPart(layer));
			Part("slowing", InUse(layer, "limitVelocityOverLifetime", "velocityOverLifetime", "forceOverLifetime", "inheritVelocity"), () => SlowingPart(layer));
			Part("shape", ShapeWords(layer.Shape), () => ShapePart(layer));
			Part("time", TimeInUse(layer), () => TimePart(layer));
			Part("noise", InUse(layer, "noise"), () => ModulePart(layer, "noise"));
			Part("trails", InUse(layer, "trails"), () => ModulePart(layer, "trails"));
			Part("sub", InUse(layer, "subEmitters"), () => SubEmittersPart(layer));
			Part("drawing", BlendWords(layer.Blend), () => DrawingPart(layer));
			Part("by_speed", InUse(layer, "colorBySpeed", "sizeBySpeed", "rotationBySpeed"), () =>
			{
				ModulePart(layer, "colorBySpeed");
				ModulePart(layer, "sizeBySpeed");
				ModulePart(layer, "rotationBySpeed");
			});
			Note(StudioText.Get("effects.layers.not_covered"));
			ParticleEffectSettings(draft);
		}

		/// <summary>A layer's name in words: its own, else "Layer 2".</summary>
		public static string LayerName(ParticleLayer layer, int index)
		{
			return string.IsNullOrWhiteSpace(layer.Name) ? StudioText.Get("effects.layers.numbered", ("number", index + 1)) : layer.Name;
		}

		/// <summary>The layers' cards: each picked by a click, with its shown switch, Up, Down and Take out; + Add a layer.</summary>
		private void LayersList(ParticleDraft draft)
		{
			Heading(StudioText.Get("effects.layers.heading"));
			Note(StudioText.Plural("effects.layers.text", draft.Layers.Count));
			for (int i = 0; i < draft.Layers.Count; i++)
			{
				LayerCard(draft, i);
			}
			UiAnchors.Register("effects.layers.add", ChoiceChip(StudioText.Get("effects.layers.add"), anchor => Choices(anchor, StudioText.Get("effects.layers.ask_add"), ParticlePresets.Layers.Select(p => (ParticleWords.LayerPreset(p), ParticleWords.LayerPresetAbout(p), false, (Action)(() => AddLayer(p)))).Concat(new[] { (StudioText.Get("effects.layers.copy", ("name", LayerName(session.PickedLayer, session.Layer))), (string)null, false, (Action)(() => AddLayer("copy"))) })))).name = "Add a layer";
			if (draft.Layers.Count >= ParticleDraft.MostLayers)
			{
				Note(StudioText.Get("effects.layers.most", ("most", ParticleDraft.MostLayers)));
			}
		}

		private void AddLayer(string preset)
		{
			if (session.AddLayer(preset))
			{
				StudioEvents.Raise("particles.layer_added");
			}
			else if (session.LastRefused == null)
			{
				Debug.LogWarning("STUDIO_EFFECTS no more layers: " + ParticleDraft.MostLayers + " at most");
			}
		}

		/// <summary>One layer's card: its number and name (picked: marked), whether it shows on the stage, Up, Down and Take out.</summary>
		private void LayerCard(ParticleDraft draft, int index)
		{
			ParticleLayer layer = draft.Layers[index];
			bool picked = index == session.Layer;
			bool hidden = session.Hidden.Contains(index);
			Image face = Ui.Image(settingsBox, picked ? "button_primary" : "button", null, "Layer " + (index + 1));
			if (index == 0)
			{
				UiAnchors.Register("effects.layers.first", face);
			}
			ThemedButton button = face.gameObject.AddComponent<ThemedButton>();
			button.targetGraphic = face;
			button.normalSprite = face.sprite;
			button.pressedSprite = StudioTheme.Current.SpriteOf(picked ? "button_primary_pressed" : "button_pressed");
			button.navigation = new Navigation { mode = Navigation.Mode.None };
			VerticalLayoutGroup words = face.gameObject.AddComponent<VerticalLayoutGroup>();
			words.padding = Ui.Pad(12, 12, 7, 9);
			words.spacing = 6f;
			words.childControlWidth = true;
			words.childControlHeight = true;
			words.childForceExpandWidth = true;
			words.childForceExpandHeight = false;
			Ui.Text(face.transform, StudioText.Get("effects.layers.card", ("number", index + 1), ("name", LayerName(layer, index))), 18f, true, picked ? "onBackground" : "text");
			Ui.Text(face.transform, hidden ? StudioText.Get("common.two_sentences", ("first", LayerLine(layer)), ("second", StudioText.Get("effects.layers.hidden_note"))) : LayerLine(layer), 14f, false, picked ? "onBackground" : "muted");
			FlowLayout tools = SentenceView.Flow(face.transform, "Layer tools");
			tools.wordGap = 8f;
			SentenceView.Chip(tools.transform, hidden ? StudioText.Get("effects.layers.show") : StudioText.Get("effects.layers.hide"), "text", () => session.HideLayer(index, !hidden), 15f).name = "Show or hide";
			ThemedButton up = SentenceView.Chip(tools.transform, StudioText.Get("effects.stages.up"), "text", () => session.MoveLayer(index, -1), 15f);
			up.interactable = index > 0;
			ThemedButton down = SentenceView.Chip(tools.transform, StudioText.Get("effects.stages.down"), "text", () => session.MoveLayer(index, 1), 15f);
			down.interactable = index < draft.Layers.Count - 1;
			ThemedButton remove = SentenceView.Chip(tools.transform, StudioText.Get("effects.stages.remove"), "error", () => session.RemoveLayer(index), 15f);
			remove.interactable = draft.Layers.Count > 1;
			Ui.WhyDisabled(remove, () => StudioText.Sentence(StudioText.Get("effects.layers.keep_one")));
			if (!picked)
			{
				button.onClick.AddListener(() =>
				{
					StudioSound.Play("click");
					session.PickLayer(index);
				});
			}
		}

		/// <summary>A layer in a few words: how many, its picture, what changes over its life.</summary>
		public static string LayerLine(ParticleLayer layer)
		{
			List<string> parts = new List<string>();
			int burst = layer.Burst;
			parts.Add(burst > 0 ? StudioText.Plural("effects.layers.line.burst", burst) : StudioText.Plural("effects.layers.line.rate", (int)Math.Round(layer.Rate)));
			if (layer.Has("textureSheetAnimation") && layer.FrameCount > 1)
			{
				parts.Add(StudioText.Plural("effects.layers.line.sheet", layer.FrameCount));
			}
			if (layer.Has("sizeOverLifetime"))
			{
				parts.Add(StudioText.Get("effects.layers.line.size"));
			}
			if (layer.Has("colorOverLifetime"))
			{
				parts.Add(StudioText.Get("effects.layers.line.colour"));
			}
			if (layer.Has("trails"))
			{
				parts.Add(StudioText.Get("effects.layers.line.trails"));
			}
			return string.Join(StudioText.Get("common.list_separator"), parts);
		}

		/// <summary>A part of the layer's settings that folds: its title (with what it holds now, in a few words) as a chip opening or closing it, its settings under it when open; open at first when it is one of the usual ones or is in use.</summary>
		private void Part(string id, string inUse, Action fill)
		{
			bool open = particleParts.TryGetValue(id, out bool chosen) ? chosen : OpenParts.Contains(id) || !string.IsNullOrEmpty(inUse);
			string title = ParticleWords.Part(id);
			string now = string.IsNullOrEmpty(inUse) ? "" : StudioText.Get("effects.part.now", ("what", inUse));
			string shown = open ? StudioText.Get("effects.part.open", ("title", title), ("now", now)) : StudioText.Get("effects.part.closed", ("title", title), ("now", now));
			ThemedButton chip = SentenceView.WrapChip(settingsBox, shown, open ? "slotNumber" : "text", () =>
			{
				particleParts[id] = !open;
				Changed(false);
			}, 19f, true);
			chip.label.alignment = TextAlignmentOptions.Left;
			chip.name = "Part " + id;
			if (open)
			{
				fill();
			}
		}

		private static string InUse(ParticleLayer layer, params string[] modules)
		{
			List<string> on = modules.Where(m => m.Contains(".") ? layer.Raw(m) != null : layer.Has(m)).ToList();
			return on.Count == 0 ? null : string.Join(StudioText.Get("common.list_separator"), on.Select(m => (m.Contains(".") ? ParticleWords.Setting(m) : ParticleWords.ModuleTitle(m)).TrimEnd(':').ToLowerInvariant()));
		}

		private static string Picture(ParticleLayer layer)
		{
			string texture = layer.Texture;
			if (layer.Frames.Count > 0)
			{
				return StudioText.Plural("effects.layers.line.sheet", layer.Frames.Count);
			}
			return string.IsNullOrEmpty(texture) ? StudioText.Get("effects.particles.soft_dot") : PictureWords(texture);
		}

		/// <summary>A picture's name in words: our bundle's by what it is, the mod's by its file.</summary>
		public static string PictureWords(string picture)
		{
			return ParticleFiles.BundlePictures.Contains(picture) ? ParticleWords.BundlePicture(picture) : picture;
		}

		private static string ColourInUse(ParticleLayer layer)
		{
			ParticleColour over = layer.Has("colorOverLifetime") ? layer.Colour("colorOverLifetime.color") : null;
			string preset = over != null && over.Kind == ParticleColourKind.Gradient ? ParticlePresets.GradientOf(over.Gradient) : null;
			return preset != null ? ParticleWords.GradientPreset(preset).ToLowerInvariant() : over != null ? StudioText.Get("effects.layers.line.colour") : null;
		}

		private static string SizeInUse(ParticleLayer layer)
		{
			ParticleValue over = layer.Has("sizeOverLifetime") ? layer.Value("sizeOverLifetime.size") : null;
			string shape = ParticlePresets.ShapeOf(over);
			return shape != null ? ParticleWords.SizeCurve(shape).ToLowerInvariant() : over != null ? StudioText.Get("effects.layers.line.size") : null;
		}

		private static string TimeInUse(ParticleLayer layer)
		{
			return StudioText.Get("effects.how_long.seconds", ("seconds", Seconds(layer.Duration))) + (layer.Loop ? StudioText.Get("common.list_separator") + StudioText.Get("effects.particles.loop").ToLowerInvariant() : "");
		}

		private void LayerChange(Action<ParticleLayer> change)
		{
			session.ChangeLayer(change, particleLayer);
		}

		/// <summary>The layer's picture: the game's soft dot, our bundle's pictures (when the game reads them), the mod's pictures, one of the modder's own; then its sprite sheet.</summary>
		private void PicturePart(ParticleLayer layer)
		{
			ChoiceChip(Picture(layer), anchor =>
			{
				List<(string, string, bool, Action)> rows = new List<(string, string, bool, Action)> { (StudioText.Get("effects.particles.soft_dot"), (string)null, string.IsNullOrEmpty(layer.Texture) && layer.Frames.Count == 0, (Action)(() => session.UseLayerPicture(null))) };
				if (GameLooks.GameReadsBundlePictures)
				{
					rows.AddRange(ParticleFiles.BundlePictures.Select(p => (PictureWords(p), StudioText.Get("effects.picture.bundle_note"), p == layer.Texture, (Action)(() => session.UseLayerPicture(p)))));
				}
				rows.AddRange(ParticleFiles.Textures(modRoot, session.PicturesUnder).Where(t => !t.Contains("_frames")).Select(t => (t, (string)null, t == layer.Texture, (Action)(() => session.UseLayerPicture(t)))));
				rows.Add((StudioText.Get("effects.particles.own_picture"), (string)null, false, (Action)(() => app?.ShowDialog(new ParticlePictureDialog(session, () => Changed(true))))));
				Choices(anchor, StudioText.Get("effects.ask.picture"), rows, 420f, 1);
			}).name = "Layer picture";
			LayerSharpSetting(layer);
			Heading(StudioText.Get("effects.sheet.heading"));
			bool sheet = layer.Has("textureSheetAnimation");
			Note(sheet ? StudioText.Plural("effects.sheet.on", layer.FrameCount, ("columns", layer.Tiles.columns), ("rows", layer.Tiles.rows)) : StudioText.Get("effects.sheet.off"), sheet ? "text" : "muted");
			FlowLayout ways = SentenceView.Flow(settingsBox, "Sheet ways");
			ways.wordGap = 8f;
			UiAnchors.Register("effects.particles.sheet", SentenceView.Chip(ways.transform, sheet ? StudioText.Get("effects.sheet.change") : StudioText.Get("effects.sheet.make"), "text", () => app?.ShowDialog(new ParticleSheetDialog(session, () =>
			{
				Changed(true);
				StudioEvents.Raise("particles.sheet_made");
			})), 16f)).name = "Sprite sheet";
			if (sheet)
			{
				SentenceView.Chip(ways.transform, StudioText.Get("effects.sheet.none"), "text", session.NoSheet, 16f);
				SheetSettings(layer);
			}
		}

		/// <summary>A sprite sheet's columns and rows (for one picture), how its frames play (over each particle's life, at a speed, one frame picked at random, or a row), from which frame, how many times.</summary>
		private void SheetSettings(ParticleLayer layer)
		{
			(int columns, int rows) = layer.Tiles;
			if (layer.Frames.Count == 0)
			{
				Stepper(StudioText.Plural("effects.sheet.columns", columns), null, step => LayerChange(l => l.SetRaw("textureSheetAnimation.tiles", new List<object> { (double)Mathf.Clamp(columns + step, 1, 64), (double)rows })), step => step < 0 ? columns > 1 : columns < 64);
				Stepper(StudioText.Plural("effects.sheet.rows", rows), null, step => LayerChange(l => l.SetRaw("textureSheetAnimation.tiles", new List<object> { (double)columns, (double)Mathf.Clamp(rows + step, 1, 64) })), step => step < 0 ? rows > 1 : rows < 64);
			}
			string how = SheetHow(layer);
			Note(StudioText.Get("effects.sheet.plays"), "text");
			ChoiceChip(ParticleWords.SheetHow(how), anchor => Choices(anchor, StudioText.Get("effects.sheet.ask_how"), new[] { "life", "speed", "random", "random_then_on" }.Select(h => (ParticleWords.SheetHow(h), (string)null, h == how, (Action)(() => LayerChange(l => SetSheetHow(l, h)))))));
			if (how == "speed")
			{
				double fps = layer.Number("textureSheetAnimation.fps", 12);
				Stepper(StudioText.Get("effects.sheet.fps", ("fps", ParticleValue.Show(fps))), null, step => LayerChange(l => l.SetRaw("textureSheetAnimation.fps", Math.Max(1, Math.Round(fps) + step * (fps >= 12 ? 4 : 1)))), step => step < 0 ? fps > 1 : fps < 120);
				TypeNumber("sheet fps", fps, NumberRule.Decimal(0.01, 1000), value => LayerChange(l => l.SetRaw("textureSheetAnimation.fps", value)));
			}
			if (how == "life" || how == "random_then_on")
			{
				int cycles = (int)layer.Number("textureSheetAnimation.cycles", 1);
				Stepper(StudioText.Plural("effects.sheet.cycles", cycles), null, step => LayerChange(l => l.SetRaw("textureSheetAnimation.cycles", cycles + step <= 1 ? null : (object)(double)(cycles + step))), step => step < 0 ? cycles > 1 : cycles < 100);
			}
			if (rows > 1 && layer.Frames.Count == 0)
			{
				Toggle(StudioText.Get("effects.sheet.one_row"), layer.Text("textureSheetAnimation.animation", "wholeSheet") == "singleRow", on => LayerChange(l =>
				{
					l.SetRaw("textureSheetAnimation.animation", on ? "singleRow" : null);
					l.SetRaw("textureSheetAnimation.randomRow", on ? (object)true : null);
					l.SetRaw("textureSheetAnimation.row", null);
				}));
			}
			RestOf(layer, "textureSheetAnimation", "tiles", "animation", "fps", "cycles", "randomRow", "row", layer.Raw("textureSheetAnimation.frameOverTime") == null ? "frameOverTime" : "", layer.Raw("textureSheetAnimation.startFrame") == null || SheetHow(layer) != "life" ? "startFrame" : "");
		}

		/// <summary>How a layer's sprite sheet plays, as SheetSettings names it: "life" (its frames over each particle's life), "speed" (at frames a second), "random" (one frame each, picked at random), "random_then_on" (from a random frame on).</summary>
		public static string SheetHow(ParticleLayer layer)
		{
			if (layer.Raw("textureSheetAnimation.fps") != null)
			{
				return "speed";
			}
			bool randomStart = layer.Raw("textureSheetAnimation.startFrame") is string || layer.Value("textureSheetAnimation.startFrame")?.Kind == ParticleValueKind.Between;
			ParticleValue over = layer.Value("textureSheetAnimation.frameOverTime");
			bool still = over != null && !over.Curved && Math.Abs(over.Max) < 1e-9;
			return randomStart ? still ? "random" : "random_then_on" : "life";
		}

		/// <summary>Sets how a layer's sprite sheet plays (SheetHow's words).</summary>
		public static void SetSheetHow(ParticleLayer layer, string how)
		{
			layer.SetRaw("textureSheetAnimation.fps", how == "speed" ? (object)12.0 : null);
			layer.SetRaw("textureSheetAnimation.startFrame", how == "random" || how == "random_then_on" ? "random" : null);
			layer.SetValue("textureSheetAnimation.frameOverTime", how == "random" ? ParticleValue.Number(0) : null);
		}

		/// <summary>The layer's colour as each particle starts (one colour, a pick between two, or a random one out of a gradient) and its colour over its life (a gradient bar with presets in words; off: it stays as it starts).</summary>
		private void ColourPart(ParticleLayer layer)
		{
			ParticleColour start = layer.Colour("main.startColor") ?? ParticleColour.Plain(layer.Color);
			Note(StudioText.Get("effects.colour.starts"), "text");
			ChoiceChip(ParticleWords.ColourKind(ColourKind(start)), anchor => Choices(anchor, StudioText.Get("effects.colour.ask_kind"), new[] { "one", "two", "random" }.Select(k => (ParticleWords.ColourKind(k), (string)null, k == ColourKind(start), (Action)(() => LayerChange(l => l.SetColour("main.startColor", StartColour(start, k))))))));
			switch (start.Kind)
			{
				case ParticleColourKind.Between:
					ColourSetting("particle colour", start.First, picked => LayerChange(l => l.SetColour("main.startColor", ParticleColour.Between(picked, start.Second))));
					Note(StudioText.Get("effects.colour.and"), "text");
					ColourSetting("particle colour 2", start.Second, picked => LayerChange(l => l.SetColour("main.startColor", ParticleColour.Between(start.First, picked))));
					break;
				case ParticleColourKind.Colour:
					ColourSetting("particle colour", start.First, picked => LayerChange(l => l.Color = picked));
					break;
				default:
					if (start.Gradient != null)
					{
						GradientSetting("start gradient", start.Gradient, g => LayerChange(l => l.SetColour("main.startColor", start.Kind == ParticleColourKind.RandomFromGradient ? ParticleColour.RandomFrom(g) : ParticleColour.Over(g))));
					}
					break;
			}
			Heading(StudioText.Get("effects.colour.over_life"));
			ParticleColour over = layer.Has("colorOverLifetime") ? layer.Colour("colorOverLifetime.color") : null;
			Note(StudioText.Get("effects.colour.over_life_about"));
			FlowLayout presets = UiAnchors.Register("effects.particles.colour_life", SentenceView.Flow(settingsBox, "Colour presets"));
			presets.wordGap = 8f;
			string now = over != null && over.Kind == ParticleColourKind.Gradient ? ParticlePresets.GradientOf(over.Gradient) : null;
			SentenceView.Chip(presets.transform, StudioText.Get("effects.gradient.preset.same"), !layer.Has("colorOverLifetime") ? "slotNumber" : "text", () => LayerChange(l => l.SetOn("colorOverLifetime", false)), 15f);
			foreach (string preset in ParticlePresets.Gradients)
			{
				string chosen = preset;
				SentenceView.Chip(presets.transform, ParticleWords.GradientPreset(preset), preset == now ? "slotNumber" : "text", () =>
				{
					LayerChange(l => l.SetColour("colorOverLifetime.color", ParticleColour.Over(ParticlePresets.Gradient(chosen))));
					StudioEvents.Raise("particles.colour_changed");
				}, 15f).name = "Colour preset " + preset;
			}
			if (over != null && over.HasGradient && over.Gradient != null)
			{
				GradientSetting("colour over life", over.Gradient, g => LayerChange(l => l.SetColour("colorOverLifetime.color", over.Kind == ParticleColourKind.Gradient ? ParticleColour.Over(g) : new ParticleColour { Kind = over.Kind, Gradient = g, Other = over.Other })));
			}
			else if (layer.Has("colorOverLifetime"))
			{
				Note(StudioText.Get("effects.colour.over_life_plain"), "text");
				ColourSetting("colour over life plain", over?.First ?? "#FFFFFF", picked => LayerChange(l => l.SetColour("colorOverLifetime.color", ParticleColour.Plain(picked))));
			}
		}

		private static string ColourKind(ParticleColour colour)
		{
			return colour.Kind == ParticleColourKind.Between ? "two" : colour.HasGradient ? "random" : "one";
		}

		private static ParticleColour StartColour(ParticleColour now, string kind)
		{
			string first = now.HasGradient && now.Gradient != null && now.Gradient.Colours.Count > 0 ? now.Gradient.Colours[0].Colour : now.First;
			switch (kind)
			{
				case "two":
					return ParticleColour.Between(first, now.Second ?? "#4DA6FF");
				case "random":
					return ParticleColour.RandomFrom(ParticleGradient.Of(new[] { (0.0, first), (1.0, now.Second ?? "#4DA6FF") }));
				default:
					return ParticleColour.Plain(first);
			}
		}

		/// <summary>A gradient's bar (its keys' marks clicked for their colour or alpha, dragged to move them, a double click adding one), its colours and alphas typed, and whether it changes in steps.</summary>
		private void GradientSetting(string name, ParticleGradient gradient, Action<ParticleGradient> changed)
		{
			ParticleGradientBar.Make(settingsBox, gradient.Clone(), SettingsWidth - 46f, changed, (i, mark) => GradientColourKey(gradient, i, mark, changed), (i, mark) => GradientAlphaKey(gradient, i, mark, changed));
			Note(StudioText.Get("effects.gradient.hint"));
			TypedBox.Text(settingsBox, name + " colours", StudioText.Get("effects.gradient.typed_colours"), gradient.ColoursText(), typed =>
			{
				List<ParticleColourKey> keys = ParticleGradient.ReadColours(typed, out string problem);
				if (keys == null)
				{
					return StudioText.Sentence(problem);
				}
				ParticleGradient next = gradient.Clone();
				next.Colours = keys;
				return Applied(() => changed(next));
			}, 190f, 16f, StudioText.Get("effects.gradient.typed_colours_hint"));
			TypedBox.Text(settingsBox, name + " alphas", StudioText.Get("effects.gradient.typed_alphas"), ParticleValue.KeysText(gradient.AlphasNow()), typed =>
			{
				List<ParticleKey> keys = ParticleValue.ReadKeys(typed, out string problem);
				if (keys == null || keys.Any(k => k.Value < 0 || k.Value > 1))
				{
					return StudioText.Sentence(problem ?? StudioText.Get("effects.gradient.alpha_out"));
				}
				ParticleGradient next = gradient.Clone();
				next.Alphas = keys;
				return Applied(() => changed(next));
			}, 190f, 16f, StudioText.Get("effects.gradient.typed_alphas_hint"));
			Toggle(StudioText.Get("effects.gradient.steps"), gradient.Fixed, on =>
			{
				ParticleGradient next = gradient.Clone();
				next.Fixed = on;
				changed(next);
			});
		}

		private void GradientColourKey(ParticleGradient gradient, int which, RectTransform mark, Action<ParticleGradient> changed)
		{
			ClosePopover();
			ParticleColourKey key = gradient.Colours[which];
			popover = Popover.Show(popLayer, mark, StudioText.Get("effects.gradient.colour_key", ("time", Percent(key.Time))), (pop, panel) =>
			{
				EffectsTyped.Grid(pop, panel, key.Colour, picked =>
				{
					ParticleGradient next = gradient.Clone();
					next.Colours[which] = new ParticleColourKey(key.Time, picked);
					changed(next);
				});
				if (gradient.Colours.Count > 1)
				{
					Ui.Button(panel, StudioText.Get("effects.gradient.take_out"), () =>
					{
						pop.Close();
						ParticleGradient next = gradient.Clone();
						next.Colours.RemoveAt(which);
						changed(next);
					}, ButtonKind.Plain);
				}
			}, 12 * 34f + 36f);
		}

		private void GradientAlphaKey(ParticleGradient gradient, int which, RectTransform mark, Action<ParticleGradient> changed)
		{
			ClosePopover();
			List<ParticleKey> alphas = gradient.AlphasNow();
			ParticleKey key = alphas[which];
			List<(string, string, bool, Action)> rows = new[] { 1.0, 0.75, 0.5, 0.25, 0.0 }.Select(a => (StudioText.Get("effects.gradient.alpha_value", ("percent", Percent(a))), (string)null, Math.Abs(a - key.Value) < 0.01, (Action)(() =>
			{
				ParticleGradient next = gradient.Clone();
				List<ParticleKey> set = next.AlphasNow().ToList();
				set[which] = new ParticleKey(key.Time, a);
				next.Alphas = set;
				changed(next);
			}))).ToList();
			if (alphas.Count > 1)
			{
				rows.Add((StudioText.Get("effects.gradient.take_out"), (string)null, false, (Action)(() =>
				{
					ParticleGradient next = gradient.Clone();
					List<ParticleKey> set = next.AlphasNow().ToList();
					set.RemoveAt(which);
					next.Alphas = set;
					changed(next);
				})));
			}
			popover = Popover.Show(popLayer, mark, StudioText.Get("effects.gradient.alpha_key", ("time", Percent(key.Time))), (pop, panel) => Popover.Choices(pop, panel, rows, 300f));
		}

		private static string Percent(double share)
		{
			return Math.Round(share * 100).ToString(CultureInfo.InvariantCulture) + "%";
		}

		/// <summary>How many particles: a rate a second or bursts (each when, how many, how often again), and the switch between them.</summary>
		private void AmountPart(ParticleLayer layer)
		{
			List<ParticleBurst> bursts = layer.Bursts;
			int burst = layer.Burst;
			if (bursts.Count == 1 && bursts[0].Simple && bursts[0].Count.Single)
			{
				Stepper(StudioText.Plural("effects.particles.burst", burst), StudioText.Get("effects.particles.burst_meaning"), step => LayerChange(l => l.Burst = Math.Max(0, l.Burst + step * (l.Burst >= 20 ? 10 : l.Burst >= 5 ? 5 : 1))), step => step < 0 || burst < 500);
				TypeNumber("burst", burst, EffectsTyped.Burst, value => LayerChange(l => l.Burst = (int)Math.Round(value)));
			}
			else if (bursts.Count == 0)
			{
				double rate = layer.Rate;
				Stepper(StudioText.Plural("effects.particles.rate", (int)Math.Round(rate)), StudioText.Get("effects.particles.rate_meaning"), step => LayerChange(l => l.Rate = Math.Max(1, l.Rate + step * (l.Rate >= 40 ? 10 : 5))), step => step > 0 ? rate < 500 : rate > 1);
				TypeNumber("rate", rate, EffectsTyped.Rate, value => LayerChange(l => l.Rate = value));
			}
			Toggle(StudioText.Get("effects.particles.all_at_once"), bursts.Count > 0, on => LayerChange(l =>
			{
				int now = l.Burst;
				double perSecond = l.Rate;
				l.Bursts = on ? new List<ParticleBurst> { new ParticleBurst { Count = new ParticleRange(Math.Max(10, Math.Round(perSecond)), Math.Max(10, Math.Round(perSecond))) } } : new List<ParticleBurst>();
				l.Rate = on ? 0 : Math.Max(10, now);
			}));
			if (bursts.Count > 0)
			{
				Note(StudioText.Get("effects.particles.also_rate"), "text");
				TypeNumber("rate with bursts", layer.Rate, EffectsTyped.RateWithBursts, value => LayerChange(l => l.Rate = value));
				BurstsSettings(layer, bursts);
			}
			RestOf(layer, "emission", "rateOverTime", "bursts", "enabled");
		}

		/// <summary>A layer's bursts, each a card: when, how many (a number or a pick between two), how many times and how often; + Add a burst.</summary>
		private void BurstsSettings(ParticleLayer layer, List<ParticleBurst> bursts)
		{
			Heading(StudioText.Get("effects.bursts.heading"));
			for (int i = 0; i < bursts.Count; i++)
			{
				int at = i;
				ParticleBurst burst = bursts[i];
				Note(StudioText.Get("effects.bursts.card", ("number", i + 1), ("count", burst.Count.ToString()), ("time", Seconds(burst.Time))) + (burst.Cycles != 1 ? " " + (burst.Cycles == 0 ? StudioText.Get("effects.bursts.forever", ("interval", Seconds(burst.Interval))) : StudioText.Plural("effects.bursts.cycles", burst.Cycles, ("interval", Seconds(burst.Interval)))) : ""), "text");
				TypeRange("burst count " + (i + 1), burst.Count, EffectsTyped.Burst, range => LayerChange(l => SetBurst(l, at, b => b.Count = new ParticleRange(Math.Round(range.Min), Math.Round(range.Max)))));
				TypedBox.Number(settingsBox, "burst time " + (i + 1), StudioText.Get("effects.bursts.time"), burst.Time, NumberRule.Decimal(0, 100), value => Applied(() => LayerChange(l => SetBurst(l, at, b => b.Time = value))), 120f, 17f);
				TypedBox.Number(settingsBox, "burst cycles " + (i + 1), StudioText.Get("effects.bursts.times"), burst.Cycles, NumberRule.Wholes(0, 100000), value => Applied(() => LayerChange(l => SetBurst(l, at, b => b.Cycles = (int)Math.Round(value)))), 120f, 17f);
				if (burst.Cycles != 1)
				{
					TypedBox.Number(settingsBox, "burst interval " + (i + 1), StudioText.Get("effects.bursts.interval"), burst.Interval, NumberRule.Decimal(0.0001, 100, 3), value => Applied(() => LayerChange(l => SetBurst(l, at, b => b.Interval = value))), 120f, 17f);
				}
				TypedBox.Number(settingsBox, "burst probability " + (i + 1), StudioText.Get("effects.bursts.probability"), Math.Round(burst.Probability * 100), NumberRule.Wholes(0, 100), value => Applied(() => LayerChange(l => SetBurst(l, at, b => b.Probability = value / 100))), 120f, 17f);
				if (bursts.Count > 1)
				{
					SentenceView.WrapChip(settingsBox, StudioText.Get("effects.bursts.remove"), "error", () => LayerChange(l =>
					{
						List<ParticleBurst> all = l.Bursts;
						all.RemoveAt(at);
						l.Bursts = all;
					}));
				}
			}
			SentenceView.WrapChip(settingsBox, StudioText.Get("effects.bursts.add"), "text", () => LayerChange(l =>
			{
				List<ParticleBurst> all = l.Bursts;
				ParticleBurst last = all.LastOrDefault() ?? new ParticleBurst();
				ParticleBurst next = last.Clone();
				next.Time = Math.Round(last.Time + 0.2, 2);
				all.Add(next);
				l.Bursts = all;
			})).name = "Add a burst";
		}

		private static void SetBurst(ParticleLayer layer, int index, Action<ParticleBurst> change)
		{
			List<ParticleBurst> bursts = layer.Bursts;
			if (index < bursts.Count)
			{
				change(bursts[index]);
				layer.Bursts = bursts;
			}
		}

		/// <summary>How long each particle lives, how fast and how big it starts (ranges), and its size over its life (a curve graph with presets).</summary>
		private void LifePart(ParticleLayer layer)
		{
			StartValue(layer, "main.startLifetime", StudioText.Get("effects.particles.life"), r => StudioText.Get("effects.particles.seconds_range", ("range", r.ToString())), StudioText.Get("effects.particles.life_meaning"), "life", EffectsTyped.Lifetime, new ParticleRange(1, 1), 1.25, 0.05, 10);
			StartValue(layer, "main.startSpeed", StudioText.Get("effects.particles.speed"), r => StudioText.Get("effects.particles.speed_range", ("range", r.ToString())), StudioText.Get("effects.particles.speed_meaning"), "particle speed", EffectsTyped.ParticleSpeed, new ParticleRange(1, 1), 1.25, 0.05, 20);
			if (!new[] { "main.startSizeX", "main.startSizeY", "main.startSizeZ" }.Any(a => layer.Raw(a) != null))
			{
				StartValue(layer, "main.startSize", StudioText.Get("effects.particles.size"), r => StudioText.Get("effects.particles.size_range", ("range", r.ToString())), StudioText.Get("effects.particles.size_meaning"), "particle size", EffectsTyped.ParticleSize, new ParticleRange(0.3, 0.3), 1.25, 0.02, 10);
			}
			else
			{
				Heading(StudioText.Get("effects.particles.size"));
			}
			Apart(layer, "main.startSize", new[] { "main.startSizeX", "main.startSizeY", "main.startSizeZ" }, StudioText.Get("effects.size.start_apart"));
			Heading(StudioText.Get("effects.size.over_life"));
			Note(StudioText.Get("effects.size.over_life_about"));
			OverLife(layer, "sizeOverLifetime", "sizeOverLifetime.size", ParticleWords.SizeCurve, 0, 1);
			if (layer.Has("sizeOverLifetime"))
			{
				Apart(layer, "sizeOverLifetime.size", new[] { "sizeOverLifetime.x", "sizeOverLifetime.y", "sizeOverLifetime.z" }, StudioText.Get("effects.size.apart"));
			}
		}

		/// <summary>Whether a value (a size, a speed limit, a start size) is set apart for each axis, a switch making it so (each axis the one value) or one again (the first axis's), and the axes' rows when it is.</summary>
		private void Apart(ParticleLayer layer, string whole, string[] axes, string label)
		{
			string module = whole.Substring(0, whole.IndexOf('.'));
			bool apart = axes.Any(a => layer.Raw(a) != null);
			Toggle(label, apart, on => LayerChange(l =>
			{
				if (on)
				{
					object one = l.Raw(whole) ?? (ParticleModules.Of(whole)?.Default is double d ? (object)d : 1.0);
					l.SetRaw(whole, null);
					l.SetOn(module, true);
					l.SetRaw(axes[0], one);
					l.SetRaw(axes[1], ArtJson.Parse(ArtJson.Write(one)));
				}
				else
				{
					object first = l.Raw(axes[0]) ?? l.Raw(axes[1]);
					foreach (string axis in axes)
					{
						l.SetRaw(axis, null);
					}
					l.SetOn(module, true);
					l.SetRaw(whole, first);
				}
			}));
			if (apart)
			{
				Rows(layer, axes);
			}
		}

		/// <summary>A start value of a layer (life, speed, size): its stepper and range typed while it is a number or a pick between two, its curve over the effect's time when its file makes it one.</summary>
		private void StartValue(ParticleLayer layer, string path, string heading, Func<ParticleRange, string> words, string meaning, string box, NumberRule rule, ParticleRange fallback, double factor, double least, double most)
		{
			Heading(heading);
			ParticleValue value = layer.Value(path);
			if (value != null && value.Curved)
			{
				Note(StudioText.Get("effects.curve.over_effect"));
				CurveSetting(box, value, Math.Min(0, value.Span().least), NiceTop(value.Span().most), v => LayerChange(l => l.SetValue(path, v)));
				SentenceView.WrapChip(settingsBox, StudioText.Get("effects.curve.one_value"), "text", () => LayerChange(l => l.SetValue(path, ParticleValue.Of(value.Range))));
				return;
			}
			if (value == null && layer.Raw(path) != null)
			{
				Note(StudioText.Get("effects.curve.unread"), "slotStatus");
				return;
			}
			ParticleRange range = value?.Range ?? fallback;
			Stepper(words(range), meaning, step => LayerChange(l => l.SetValue(path, ParticleValue.Of(range.Max <= 0 && step > 0 ? new ParticleRange(0.3, 0.6) : range.Times(step > 0 ? factor : 1 / factor)))), step => step > 0 ? range.Max < most : range.Max > least);
			TypeRange(box, range, rule, picked => LayerChange(l => l.SetValue(path, ParticleValue.Of(picked))));
		}

		/// <summary>A value of a module over the particle's life (size, turning, slowing ...): presets in words (off: it stays the same), and when on its curve graph (or, for a number or a pick between two, its range typed and a chip making it a curve).</summary>
		private void OverLife(ParticleLayer layer, string module, string path, Func<string, string> words, double least, double most)
		{
			ParticleValue value = layer.Has(module) ? layer.Value(path) : null;
			FlowLayout presets = SentenceView.Flow(settingsBox, "Curve presets " + module);
			if (module == "sizeOverLifetime")
			{
				UiAnchors.Register("effects.particles.size_life", presets);
			}
			presets.wordGap = 8f;
			string shape = ParticlePresets.ShapeOf(value);
			SentenceView.Chip(presets.transform, words("same"), !layer.Has(module) ? "slotNumber" : "text", () => LayerChange(l => l.SetOn(module, false)), 15f);
			foreach (string preset in ParticlePresets.CurveShapes)
			{
				string chosen = preset;
				SentenceView.Chip(presets.transform, words(preset), preset == shape ? "slotNumber" : "text", () =>
				{
					LayerChange(l => l.SetValue(path, ParticlePresets.Curve(chosen)));
					if (module == "sizeOverLifetime")
					{
						StudioEvents.Raise("particles.size_changed");
					}
				}, 15f).name = "Curve preset " + chosen;
			}
			if (!layer.Has(module))
			{
				return;
			}
			if (value == null && layer.Raw(path) == null)
			{
				value = ParticlePresets.Curve("flat");
			}
			if (value == null)
			{
				Note(StudioText.Get("effects.curve.unread"), "slotStatus");
				return;
			}
			if (value.Curved)
			{
				(double low, double high) = value.Span();
				CurveSetting(path, value, Math.Min(least, low), Math.Max(most, NiceTop(high)), v => LayerChange(l => l.SetValue(path, v)));
			}
			else
			{
				TypeRange(path, value.Range, NumberRule.Decimal(-100000, 100000, 3), picked => LayerChange(l => l.SetValue(path, ParticleValue.Of(picked))));
				SentenceView.WrapChip(settingsBox, StudioText.Get("effects.curve.make_curve"), "text", () => LayerChange(l => l.SetValue(path, ParticleValue.Curve(0, value.Min, 1, value.Max))));
			}
		}

		/// <summary>A round top for a curve's graph at least as high as a value (1, 2, 5, 10, 20, ...).</summary>
		public static double NiceTop(double value)
		{
			double top = 1;
			while (top < value - 1e-9)
			{
				top = top * (top.ToString(CultureInfo.InvariantCulture).StartsWith("2", StringComparison.Ordinal) ? 2.5 : 2);
			}
			return top;
		}

		/// <summary>A curve's graph (its keys dragged, a double click adding or taking one out), its keys typed, its multiplier, and the switch to a pick between two curves.</summary>
		private void CurveSetting(string name, ParticleValue value, double least, double most, Action<ParticleValue> changed)
		{
			ParticleCurveGraph.Make(settingsBox, value.Clone(), least, most, SettingsWidth - 46f, 140f, changed);
			Note(StudioText.Get("effects.curve.hint"));
			TypedBox.Text(settingsBox, name + " keys", StudioText.Get("effects.curve.typed"), ParticleValue.KeysText(value.Keys), typed =>
			{
				List<ParticleKey> keys = ParticleValue.ReadKeys(typed, out string problem);
				if (keys == null)
				{
					return StudioText.Sentence(problem);
				}
				ParticleValue next = value.Clone();
				next.Keys = keys;
				return Applied(() => changed(next));
			}, 190f, 16f, StudioText.Get("effects.curve.typed_hint"));
			if (value.Kind == ParticleValueKind.BetweenCurves)
			{
				TypedBox.Text(settingsBox, name + " upper keys", StudioText.Get("effects.curve.typed_upper"), ParticleValue.KeysText(value.Upper), typed =>
				{
					List<ParticleKey> keys = ParticleValue.ReadKeys(typed, out string problem);
					if (keys == null)
					{
						return StudioText.Sentence(problem);
					}
					ParticleValue next = value.Clone();
					next.Upper = keys;
					return Applied(() => changed(next));
				}, 190f, 16f, StudioText.Get("effects.curve.typed_hint"));
			}
			TypedBox.Number(settingsBox, name + " multiplier", StudioText.Get("effects.curve.multiplier"), value.Multiplier, NumberRule.Decimal(-100000, 100000, 3), number => Applied(() =>
			{
				ParticleValue next = value.Clone();
				next.Multiplier = number;
				changed(next);
			}), 120f, 17f);
			Toggle(StudioText.Get("effects.curve.two"), value.Kind == ParticleValueKind.BetweenCurves, on =>
			{
				ParticleValue next = on ? ParticleValue.Curves(value.Keys, value.Keys.Select(k => new ParticleKey(k.Time, k.Value * 1.5)), value.Multiplier) : ParticleValue.Curve(value.Keys, value.Multiplier);
				changed(next);
			});
		}

		/// <summary>Turning: how far each particle starts turned (a range of degrees, any way at all), how fast it turns over its life, and the rest of the rotation module's settings.</summary>
		private void TurningPart(ParticleLayer layer)
		{
			ParticleValue start = layer.Value("main.startRotation");
			Note(StudioText.Get("effects.turning.starts"), "text");
			FlowLayout ways = SentenceView.Flow(settingsBox, "Start turned");
			ways.wordGap = 8f;
			bool any = start != null && start.Kind == ParticleValueKind.Between && Math.Abs(start.Min) < 1e-9 && Math.Abs(start.Max - 360) < 1e-9;
			SentenceView.Chip(ways.transform, StudioText.Get("effects.turning.upright"), start == null ? "slotNumber" : "text", () => LayerChange(l => l.SetValue("main.startRotation", null)), 15f);
			SentenceView.Chip(ways.transform, StudioText.Get("effects.turning.any"), any ? "slotNumber" : "text", () => LayerChange(l => l.SetValue("main.startRotation", ParticleValue.Between(0, 360))), 15f).name = "Turned any way";
			if (start != null && !start.Curved)
			{
				TypeRange("start rotation", start.Range, NumberRule.Decimal(-3600, 3600, 1), picked => LayerChange(l => l.SetValue("main.startRotation", ParticleValue.Of(picked))));
			}
			else if (start == null)
			{
				TypeRange("start rotation", new ParticleRange(0, 0), NumberRule.Decimal(-3600, 3600, 1), picked => LayerChange(l => l.SetValue("main.startRotation", Math.Abs(picked.Min) < 1e-9 && Math.Abs(picked.Max) < 1e-9 ? null : ParticleValue.Of(picked))));
			}
			Heading(StudioText.Get("effects.turning.over_life"));
			Note(StudioText.Get("effects.turning.over_life_about"));
			ParticleValue spin = layer.Has("rotationOverLifetime") ? layer.Value("rotationOverLifetime.angularVelocity") : null;
			FlowLayout speeds = SentenceView.Flow(settingsBox, "Turning speeds");
			speeds.wordGap = 8f;
			SentenceView.Chip(speeds.transform, StudioText.Get("effects.turning.none"), !layer.Has("rotationOverLifetime") ? "slotNumber" : "text", () => LayerChange(l => l.SetOn("rotationOverLifetime", false)), 15f);
			foreach ((string words, ParticleValue speed) in new[] { ("slow", ParticleValue.Between(-45, 45)), ("fast", ParticleValue.Between(-270, 270)), ("one_way", ParticleValue.Between(90, 180)) })
			{
				SentenceView.Chip(speeds.transform, ParticleWords.Turning(words), spin != null && spin.Same(speed) ? "slotNumber" : "text", () => LayerChange(l => l.SetValue("rotationOverLifetime.angularVelocity", speed)), 15f).name = "Turning " + words;
			}
			if (layer.Has("rotationOverLifetime"))
			{
				OverLifeValue(layer, "rotationOverLifetime.angularVelocity", -360, 360);
			}
			Rows(layer, "main.flipRotation");
		}

		/// <summary>A module's value over the particle's life shown as its curve (graph and keys) or, while it is a number or a pick between two, typed with a chip making it a curve.</summary>
		private void OverLifeValue(ParticleLayer layer, string path, double least, double most)
		{
			ParticleValue value = layer.Value(path) ?? ParticleValue.Number(ParticleModules.Of(path)?.Default is double d ? d : 0);
			if (layer.Value(path) == null && layer.Raw(path) != null)
			{
				Note(StudioText.Get("effects.curve.unread"), "slotStatus");
				return;
			}
			if (value.Curved)
			{
				(double low, double high) = value.Span();
				CurveSetting(path, value, Math.Min(least, low), Math.Max(most, high), v => LayerChange(l => l.SetValue(path, v)));
				return;
			}
			TypeRange(path, value.Range, NumberRule.Decimal(-100000, 100000, 3), picked => LayerChange(l => l.SetValue(path, ParticleValue.Of(picked))));
			SentenceView.WrapChip(settingsBox, StudioText.Get("effects.curve.make_curve"), "text", () => LayerChange(l => l.SetValue(path, ParticleValue.Curve(0, value.Min, 1, value.Max))));
		}

		/// <summary>Slowing and drifting: a speed limit (clamped speed: how fast at most, how much of the rest is lost), drifting over its life (sideways, up, out from the middle, round it), a push over its life, and the speed it takes from its unit.</summary>
		private void SlowingPart(ParticleLayer layer)
		{
			Heading(StudioText.Get("effects.slowing.limit"));
			Note(StudioText.Get("effects.slowing.limit_about"));
			Toggle(StudioText.Get("effects.slowing.limit_on"), layer.Has("limitVelocityOverLifetime"), on => LayerChange(l =>
			{
				l.SetOn("limitVelocityOverLifetime", on);
				if (on)
				{
					l.SetRaw("limitVelocityOverLifetime.limit", 1.0);
					l.SetRaw("limitVelocityOverLifetime.dampen", 0.2);
				}
			}));
			if (layer.Has("limitVelocityOverLifetime"))
			{
				if (!new[] { "x", "y", "z" }.Any(a => layer.Raw("limitVelocityOverLifetime." + a) != null))
				{
					OverLifeValue(layer, "limitVelocityOverLifetime.limit", 0, 5);
				}
				Apart(layer, "limitVelocityOverLifetime.limit", new[] { "limitVelocityOverLifetime.x", "limitVelocityOverLifetime.y", "limitVelocityOverLifetime.z" }, StudioText.Get("effects.slowing.limit_apart"));
				RestOf(layer, "limitVelocityOverLifetime", "limit", "enabled", "x", "y", "z");
			}
			Heading(StudioText.Get("effects.slowing.drift"));
			Note(StudioText.Get("effects.slowing.drift_about"));
			Toggle(StudioText.Get("effects.slowing.drift_on"), layer.Has("velocityOverLifetime"), on => LayerChange(l =>
			{
				l.SetOn("velocityOverLifetime", on);
				if (on)
				{
					l.SetValue("velocityOverLifetime.y", ParticleValue.Number(0.5));
				}
			}));
			if (layer.Has("velocityOverLifetime"))
			{
				RestOf(layer, "velocityOverLifetime", "enabled");
			}
			ModulePart(layer, "forceOverLifetime");
			ModulePart(layer, "inheritVelocity");
		}

		/// <summary>Where the layer's particles start: the shape (each the game reads, in words), its size, a cone's angle, and the rest of the shape module (an arc, how filled, turned, stretched, scattered).</summary>
		private void ShapePart(ParticleLayer layer)
		{
			ChoiceChip(ShapeWords(layer.Shape), anchor => Choices(anchor, StudioText.Get("effects.ask.shape"), ParticleDraft.AllShapes.Select(s => (ShapeWords(s), (string)null, s == layer.Shape, (Action)(() => LayerChange(l => l.Shape = s)))))).name = "Layer shape";
			double radius = layer.Radius;
			Stepper(StudioText.Get("effects.particles.radius", ("value", radius.ToString("0.##", CultureInfo.InvariantCulture))), StudioText.Get("effects.particles.radius_meaning"), step => LayerChange(l => l.Radius = Math.Round(Math.Max(0.001, radius + step * 0.1), 3)), step => step > 0 ? radius < 3 : radius > 0.0011);
			TypeNumber("radius", radius, EffectsTyped.Radius, value => LayerChange(l => l.Radius = value));
			if (ParticleLayer.HasAngle(layer.Shape))
			{
				Note(StudioText.Get("effects.typed.angle", ("degrees", TypedNumber.Show(layer.Angle, EffectsTyped.Angle))), "text");
				TypeNumber("angle", layer.Angle, EffectsTyped.Angle, value => LayerChange(l => l.Angle = value));
			}
			Toggle(StudioText.Get("effects.shape.edge_only"), layer.Number("shape.radiusThickness", 1) < 0.01, on => LayerChange(l => l.SetRaw("shape.radiusThickness", on ? (object)0.0 : null)));
			Rows(layer, "shape.radiusThickness");
			RestOf(layer, "shape", "type", "radius", "angle", "radiusThickness", "enabled");
		}

		/// <summary>Its time: how long it makes particles, again and again, starting later, already going; gravity; whether its particles stay behind as its unit moves; and the rest of the main module.</summary>
		private void TimePart(ParticleLayer layer)
		{
			double duration = layer.Duration;
			Stepper(StudioText.Get("effects.how_long.seconds", ("seconds", Seconds(duration))), StudioText.Get("effects.particles.time_meaning"), step => LayerChange(l => l.Duration = Math.Round(Math.Max(0.1, duration + step * (duration >= 1 ? 0.5 : 0.1)), 2)), step => step > 0 ? duration < 10 : duration > 0.11);
			TypeNumber("particle time", duration, EffectsTyped.ParticleDuration, value => LayerChange(l => l.Duration = value));
			Toggle(StudioText.Get("effects.particles.loop"), layer.Loop, on => LayerChange(l =>
			{
				l.Loop = on;
				if (!on)
				{
					l.SetRaw("main.prewarm", null);
				}
			}));
			if (layer.Loop)
			{
				Toggle(StudioText.Get("effects.time.prewarm"), layer.Flag("main.prewarm", false), on => LayerChange(l => l.SetRaw("main.prewarm", on ? (object)true : null)));
			}
			Heading(StudioText.Get("effects.particles.gravity"));
			double gravity = layer.Gravity;
			ChoiceChip(GravityWords(gravity), anchor => Choices(anchor, StudioText.Get("effects.ask.gravity"), new[] { -0.3, -0.1, 0, 0.3, 1 }.Select(g => (GravityWords(g), (string)null, Math.Abs(g - gravity) < 0.001, (Action)(() => LayerChange(l => l.Gravity = g))))));
			TypeNumber("gravity", gravity, EffectsTyped.Gravity, value => LayerChange(l => l.Gravity = value));
			Note(StudioText.Get("effects.typed.gravity_note"));
			Toggle(StudioText.Get("effects.time.world"), layer.Text("main.simulationSpace", "local") == "world", on => LayerChange(l => l.SetRaw("main.simulationSpace", on ? "world" : null)));
			Note(StudioText.Get("effects.time.world_about"));
			RestOf(layer, "main", "duration", "looping", "prewarm", "gravityModifier", "simulationSpace", "startLifetime", "startSpeed", "startSize", "startSizeX", "startSizeY", "startSizeZ", "startColor", "startRotation", "flipRotation");
			Rows(layer, "position", "rotation");
			if (session.Particles.Layered)
			{
				Rows(layer, "scale");
			}
		}

		/// <summary>How the layer is drawn: its blend (glowing, as it is, darkening), stretched along its path or flat, its draw order, and the rest of the renderer's settings.</summary>
		private void DrawingPart(ParticleLayer layer)
		{
			ChoiceChip(BlendWords(layer.Blend), anchor => Choices(anchor, StudioText.Get("effects.ask.blend"), ParticleDraft.Blends.Select(b => (BlendWords(b), BlendAbout(b), b == layer.Blend, (Action)(() => LayerChange(l => l.Blend = b)))))).name = "Layer blend";
			Toggle(StudioText.Get("effects.drawing.stretched"), layer.Text("renderer.mode", "billboard") == "stretched", on => LayerChange(l =>
			{
				l.SetRaw("renderer.mode", on ? "stretched" : null);
				l.SetRaw("renderer.velocityScale", on ? (object)0.05 : null);
			}));
			Note(StudioText.Get("effects.drawing.stretched_about"));
			int order = (int)layer.Number("renderer.sortingOrder", 20);
			Stepper(StudioText.Get("effects.drawing.order", ("order", order)), StudioText.Get("effects.drawing.order_about"), step => LayerChange(l => l.SetRaw("renderer.sortingOrder", order + step == 20 ? null : (object)(double)(order + step))), step => true);
			TypeNumber("layer draw order", order, EffectsTyped.SortingOrder, value => LayerChange(l => l.SetRaw("renderer.sortingOrder", Math.Round(value) == 20 ? null : (object)Math.Round(value))));
			RestOf(layer, "renderer", "blend", "mode", "sortingOrder", "texture");
		}

		/// <summary>A module's own part: its switch, what it does, and a row for each of its settings (ParticleModules) when it is on.</summary>
		private void ModulePart(ParticleLayer layer, string module)
		{
			Heading(ParticleWords.ModuleTitle(module));
			Note(ParticleWords.ModuleAbout(module));
			Toggle(StudioText.Get("effects.module.on"), layer.Has(module), on => LayerChange(l => l.SetOn(module, on)));
			if (layer.Has(module))
			{
				if (module == "sizeBySpeed")
				{
					RestOf(layer, module, "enabled", "size", "x", "y", "z");
					if (!new[] { "sizeBySpeed.x", "sizeBySpeed.y", "sizeBySpeed.z" }.Any(a => layer.Raw(a) != null))
					{
						OverLifeValue(layer, "sizeBySpeed.size", 0, 1);
					}
					Apart(layer, "sizeBySpeed.size", new[] { "sizeBySpeed.x", "sizeBySpeed.y", "sizeBySpeed.z" }, StudioText.Get("effects.size.apart"));
				}
				else
				{
					RestOf(layer, module, "enabled");
				}
			}
		}

		/// <summary>A row for each of a module's settings with a control (ParticleModules) but those named, as its kind takes it: a switch, a number typed, a choice, a value (a range typed, or its curve), a colour (or its gradient), a vector typed, a name typed.</summary>
		private void RestOf(ParticleLayer layer, string module, params string[] shown)
		{
			foreach (ParticleSetting setting in ParticleModules.Of(module, false).Where(s => !shown.Contains(s.Key)))
			{
				SettingRow(layer, setting);
			}
		}

		/// <summary>A row for each of these settings (by path, ParticleModules).</summary>
		private void Rows(ParticleLayer layer, params string[] paths)
		{
			foreach (ParticleSetting setting in paths.Select(ParticleModules.Of).Where(s => s != null))
			{
				SettingRow(layer, setting);
			}
		}

		private void SettingRow(ParticleLayer layer, ParticleSetting setting)
		{
			string path = setting.Path;
			string label = ParticleWords.Setting(path);
			object raw = layer.Raw(path);
			switch (setting.Kind)
			{
				case ParticleSettingKind.Flag:
					bool fallback = setting.Default is bool b && b;
					Toggle(label, raw is bool on ? on : fallback, picked => LayerChange(l => l.SetRaw(path, picked == fallback ? null : (object)picked)));
					break;
				case ParticleSettingKind.Number:
				case ParticleSettingKind.Whole:
					Note(label, "text");
					NumberRule rule = setting.Kind == ParticleSettingKind.Whole ? NumberRule.Wholes(setting.Least, setting.Most) : NumberRule.Decimal(setting.Least, setting.Most, 3);
					TypeNumber(path, raw is double number ? number : setting.Default is double d ? d : (double?)null, rule, value => LayerChange(l => l.SetRaw(path, value)));
					break;
				case ParticleSettingKind.Choice:
					string now = raw as string ?? (string)setting.Default;
					Note(label, "text");
					ChoiceChip(ParticleWords.Choice(now), anchor => Choices(anchor, label, setting.Choices.Select(c => (ParticleWords.Choice(c), (string)null, c == now, (Action)(() => LayerChange(l => l.SetRaw(path, c == (string)setting.Default ? null : c))))))).name = "Choice " + path;
					break;
				case ParticleSettingKind.Value:
					Note(label, "text");
					ParticleValue value = layer.Value(path);
					if (raw != null && value == null)
					{
						Note(StudioText.Get("effects.curve.unread"), "slotStatus");
					}
					else if (value != null && value.Curved)
					{
						(double low, double high) = value.Span();
						CurveSetting(path, value, Math.Min(0, low), NiceTop(Math.Max(1, high)), v => LayerChange(l => l.SetValue(path, v)));
					}
					else
					{
						ParticleRange range = value?.Range ?? new ParticleRange(setting.Default is double v ? v : 0, setting.Default is double w ? w : 0);
						TypeRange(path, range, NumberRule.Decimal(setting.Least, setting.Most, 3), picked => LayerChange(l => l.SetValue(path, ParticleValue.Of(picked))));
						if (value != null && !setting.Constant)
						{
							SentenceView.WrapChip(settingsBox, StudioText.Get("effects.curve.make_curve"), "text", () => LayerChange(l => l.SetValue(path, ParticleValue.Curve(0, value.Min, 1, value.Max))));
						}
					}
					break;
				case ParticleSettingKind.Colour:
					Note(label, "text");
					ParticleColour colour = layer.Colour(path);
					if (colour != null && colour.HasGradient && colour.Gradient != null)
					{
						GradientSetting(path, colour.Gradient, g => LayerChange(l => l.SetColour(path, colour.Kind == ParticleColourKind.RandomFromGradient ? ParticleColour.RandomFrom(g) : ParticleColour.Over(g))));
					}
					else
					{
						ColourSetting(path, colour?.First ?? "#FFFFFF", picked => LayerChange(l => l.SetColour(path, ParticleColour.Plain(picked))));
						SentenceView.WrapChip(settingsBox, StudioText.Get("effects.gradient.make"), "text", () => LayerChange(l => l.SetColour(path, ParticleColour.Over(ParticlePresets.Gradient("fades")))));
					}
					break;
				case ParticleSettingKind.Vector:
					double[] vector = layer.Vector(path);
					TypedBox.Text(settingsBox, path, label, vector == null ? "" : string.Join(" ", vector.Select(ParticleValue.Show)), typed =>
					{
						string trimmed = typed.Trim();
						if (trimmed.Length == 0)
						{
							return Applied(() => LayerChange(l => l.SetVector(path, null)));
						}
						string[] parts = trimmed.Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries);
						List<double> numbers = new List<double>();
						foreach (string part in parts)
						{
							if (!double.TryParse(part, NumberStyles.Float, CultureInfo.InvariantCulture, out double n))
							{
								return StudioText.Sentence(StudioText.Get("effects.module.vector_wrong", ("typed", trimmed)));
							}
							numbers.Add(n);
						}
						if (numbers.Count < 2 || numbers.Count > 3)
						{
							return StudioText.Sentence(StudioText.Get("effects.module.vector_wrong", ("typed", trimmed)));
						}
						return Applied(() => LayerChange(l => l.SetVector(path, numbers.ToArray())));
					}, 200f, 17f, StudioText.Get("effects.module.vector_hint"));
					break;
				case ParticleSettingKind.Name when path == LayerShaderPath:
					LayerShaderRow(path, label, raw);
					break;
				case ParticleSettingKind.Name:
					TypeName(path, label, raw as string ?? "", typed => null, typed => LayerChange(l => l.SetRaw(path, typed.Trim().Length == 0 ? null : typed.Trim())), StudioText.Get("effects.module.name_hint"));
					break;
			}
		}

		/// <summary>A layer's own shader setting (the game's renderer.shader, particles.md): a shader of the game's by name, or one of the mod's own bundles ({"bundle": ...}, content API 3.27).</summary>
		public const string LayerShaderPath = "renderer.shader";

		/// <summary>A layer's own shader: a shader of the game's typed by name, with Use building blocks switching to the game's building-block shader and From your bundle to one of the mod's bundles when they hold any (else a line saying where they come from); with blocks, their stack (BlocksSettings, a particle layer's blocks), with a bundle's, its settings (BundleShaderSettings), each with Use the blend's own shader.</summary>
		private void LayerShaderRow(string path, string label, object raw)
		{
			LookShader bundle = raw is ArtJsonObject json ? LookShader.Read(json) : null;
			if (bundle != null && bundle.IsBlocks)
			{
				Note(StudioText.Get("blocks.layer_from"), "text");
				BlocksSettings("layer shader ", () => session?.Particles?.Layers.ElementAtOrDefault(particleLayer)?.Raw(path) is ArtJsonObject now ? BlockShaders.Read(now) : null, edit => LayerBlocks(path, edit), Ironhide.Legends.Model.Content.ShaderBlockTarget.ParticleLayer);
				SentenceView.WrapChip(settingsBox, StudioText.Get("effects.bundle_shader.layer_plain"), "text", () => LayerChange(l => l.SetRaw(path, null))).name = "Layer shader plain";
				return;
			}
			if (bundle == null || !bundle.IsBundle)
			{
				TypeName(path, label, raw as string ?? "", typed => null, typed => LayerChange(l => l.SetRaw(path, typed.Trim().Length == 0 ? null : typed.Trim())), StudioText.Get("effects.module.name_hint"));
				UiAnchors.Register("effects.layer.blocks", SentenceView.WrapChip(settingsBox, StudioText.Get("blocks.layer_use"), "text", () =>
				{
					LayerChange(l => l.SetRaw(path, BlockShaders.Json(new LookBlock[0])));
					StudioEvents.Raise("shader.blocks", ("on", "layer"));
				})).name = "Layer shader blocks";
				string first = BundleShaders.List(session?.Content, session?.ModRoot).FirstOrDefault()?.Name;
				if (first == null)
				{
					Note(StudioText.Get("effects.bundle_shader.layer_none"));
					return;
				}
				SentenceView.WrapChip(settingsBox, StudioText.Get("effects.bundle_shader.layer_use"), "text", () => LayerChange(l => l.SetRaw(path, LookStages.ShaderJson(new LookShader { Preset = Ironhide.Legends.Model.Content.ShaderPresetSpec.BundleKey, Bundle = first })))).name = "Layer shader from bundle";
				return;
			}
			Note(StudioText.Get("effects.bundle_shader.layer_from"), "text");
			BundleShaderSettings(bundle, "layer shader ", picked => LayerChange(l => l.SetRaw(path, LookStages.ShaderJson(picked))), (key, value) => LayerShaderValue(path, key, value));
			SentenceView.WrapChip(settingsBox, StudioText.Get("effects.bundle_shader.layer_plain"), "text", () => LayerChange(l => l.SetRaw(path, null))).name = "Layer shader plain";
		}

		/// <summary>Changes a layer's building-block shader's blocks (written as the game reads them).</summary>
		private void LayerBlocks(string path, Action<List<LookBlock>> edit)
		{
			List<LookBlock> now = session?.Particles?.Layers.ElementAtOrDefault(particleLayer)?.Raw(path) is ArtJsonObject json ? BlockShaders.Read(json) : null;
			if (now == null)
			{
				return;
			}
			edit(now);
			LayerChange(l => l.SetRaw(path, BlockShaders.Json(now)));
		}

		/// <summary>Sets one of a layer's bundle shader values (null takes it out) when the game reads it (null), else says why, nothing changed.</summary>
		private string LayerShaderValue(string path, string key, string value)
		{
			LookShader now = session?.Particles?.Layers.ElementAtOrDefault(particleLayer)?.Raw(path) is ArtJsonObject json ? LookShader.Read(json) : null;
			if (now == null || !now.IsBundle)
			{
				return null;
			}
			if (value == null)
			{
				now.Values.Remove(key);
			}
			else
			{
				try
				{
					Ironhide.Legends.Model.Content.ShaderPresetSpec.Parse(now.Settings().Where(v => v.Key != key).Concat(new[] { new KeyValuePair<string, string>(key, value) }));
				}
				catch (FormatException exception)
				{
					return StudioText.Sentence(StudioText.Get("effects.typed.shader_refused", ("why", exception.Message)));
				}
				now.Values[key] = value;
			}
			return Applied(() => LayerChange(l => l.SetRaw(path, LookStages.ShaderJson(now))));
		}

		/// <summary>More particles where each of the layer's particles dies or is born (sub-emitters): each from one of the mod's other particle effects, what it takes from the particle it comes from, how likely; + Add one.</summary>
		private void SubEmittersPart(ParticleLayer layer)
		{
			Heading(ParticleWords.ModuleTitle("subEmitters"));
			Note(ParticleWords.ModuleAbout("subEmitters"));
			List<ParticleSubEmitter> subs = layer.Raw("subEmitters") is List<object> list ? list.Select(ParticleSubEmitter.Read).ToList() : new List<ParticleSubEmitter>();
			List<string> others = ParticleFiles.List(modRoot, ParticleFiles.ParticlesFolder).Select(p => p.name).Where(n => !string.Equals(n, session.Name, StringComparison.OrdinalIgnoreCase)).ToList();
			for (int i = 0; i < subs.Count; i++)
			{
				int at = i;
				ParticleSubEmitter sub = subs[i];
				if (sub == null)
				{
					Note(StudioText.Get("effects.curve.unread"), "slotStatus");
					continue;
				}
				Note(StudioText.Get("effects.sub.card", ("number", i + 1), ("when", ParticleWords.SubType(sub.Type)), ("what", sub.Particles != null ? LookFiles.Shown(modRoot, sub.Particles) : StudioText.Get("effects.sub.own"))), "text");
				ChoiceChip(ParticleWords.SubType(sub.Type), anchor => Choices(anchor, StudioText.Get("effects.sub.ask_type"), new[] { "death", "birth" }.Select(t => (ParticleWords.SubType(t), (string)null, t == sub.Type, (Action)(() => SetSub(at, s => s.Type = t))))));
				if (sub.Particles != null)
				{
					ChoiceChip(LookFiles.Shown(modRoot, sub.Particles), anchor => Choices(anchor, StudioText.Get("effects.sub.ask_particles"), others.Select(o => (LookFiles.Shown(modRoot, o), (string)null, o == sub.Particles, (Action)(() => SetSub(at, s => s.Particles = o))))));
				}
				Toggle(StudioText.Get("effects.sub.inherit_colour"), sub.Inherit.Contains("color"), on => SetSub(at, s =>
				{
					s.Inherit.Remove("color");
					if (on)
					{
						s.Inherit.Add("color");
					}
				}));
				Toggle(StudioText.Get("effects.sub.inherit_size"), sub.Inherit.Contains("size"), on => SetSub(at, s =>
				{
					s.Inherit.Remove("size");
					if (on)
					{
						s.Inherit.Add("size");
					}
				}));
				TypedBox.Number(settingsBox, "sub probability " + (i + 1), StudioText.Get("effects.bursts.probability"), Math.Round(sub.Probability * 100), NumberRule.Wholes(0, 100), value => Applied(() => SetSub(at, s => s.Probability = value / 100)), 120f, 17f);
				SentenceView.WrapChip(settingsBox, StudioText.Get("effects.sub.remove"), "error", () => LayerChange(l =>
				{
					List<object> all = l.Raw("subEmitters") as List<object> ?? new List<object>();
					all.RemoveAt(at);
					l.SetRaw("subEmitters", all.Count == 0 ? null : all);
				}));
			}
			if (others.Count == 0)
			{
				Note(StudioText.Get("effects.sub.none_to_use"));
				return;
			}
			ChoiceChip(StudioText.Get("effects.sub.add"), anchor => Choices(anchor, StudioText.Get("effects.sub.ask_particles"), others.Select(o => (LookFiles.Shown(modRoot, o), (string)null, false, (Action)(() => LayerChange(l =>
			{
				List<object> all = l.Raw("subEmitters") as List<object> ?? new List<object>();
				all.Add(new ParticleSubEmitter { Particles = o }.Json());
				l.SetRaw("subEmitters", all);
			})))))).name = "Add a sub-emitter";
		}

		private void SetSub(int index, Action<ParticleSubEmitter> change)
		{
			LayerChange(l =>
			{
				List<object> all = l.Raw("subEmitters") as List<object>;
				ParticleSubEmitter sub = all != null && index < all.Count ? ParticleSubEmitter.Read(all[index]) : null;
				if (sub != null)
				{
					change(sub);
					all[index] = sub.Json();
					l.SetRaw("subEmitters", all);
				}
			});
		}

		/// <summary>The effect's own settings, all layers': where it shows on a unit, when, its sound, its camera shake, whether the fight waits for it, its size; what else its file sets kept.</summary>
		private void ParticleEffectSettings(ParticleDraft draft)
		{
			Heading(StudioText.Get("effects.layers.whole"));
			Heading(StudioText.Get("effects.settings.where"));
			PointChip(draft.AttachPoint, CasterName(), p => session.ChangeParticles(d => d.AttachPoint = p));
			TypeName("point", StudioText.Get("effects.typed.point"), draft.AttachPoint, EffectsTyped.PointProblem, p => session.ChangeParticles(d => d.AttachPoint = p), StudioText.Get("effects.typed.point_hint"));
			Toggle(StudioText.Get("effects.where.detached"), draft.Detached, on => session.ChangeParticles(d => d.Detached = on));
			Heading(StudioText.Get("effects.settings.when"));
			string particleEvent = KeptSettings.Get(draft.Kept, "castCreateEvent") as string;
			TypeName("event", StudioText.Get("effects.typed.event"), particleEvent ?? "", EffectsTyped.EventProblem, e => session.ChangeParticles(d => KeptSettings.Set(d.Kept, "castCreateEvent", e == "AbilityAction" ? null : e)), StudioText.Get("effects.typed.event_hint"));
			Note(StudioText.Get("effects.typed.event_note_particles", ("caster", CasterName())));
			string stops = KeptSettings.Get(draft.Kept, "removeEvent") as string ?? LookStage.AbilityEnd;
			Note(StudioText.Get("effects.stages.stops"), "text");
			ChoiceChip(ParticleStopWords(stops), anchor => Choices(anchor, StudioText.Get("effects.stages.ask_stop"), new[] { LookStage.AbilityEnd, LookStage.TakenOff, "" }.Select(e => (ParticleStopWords(e), (string)null, e == stops, (Action)(() => session.ChangeParticles(d => KeptSettings.Set(d.Kept, "removeEvent", e == LookStage.AbilityEnd ? null : e)))))));
			TypeName("particles stop event", StudioText.Get("effects.typed.event"), LookStage.IsOwn(stops) ? stops : "", EffectsTyped.EventProblem, e => session.ChangeParticles(d => KeptSettings.Set(d.Kept, "removeEvent", e == LookStage.AbilityEnd ? null : e)), StudioText.Get("effects.typed.event_hint"));
			SoundSetting(draft.Sound, picked => session.ChangeParticles(d => d.Sound = picked));
			Heading(StudioText.Get("effects.settings.shake"));
			ShakeSetting(LookShakeOf(KeptSettings.Get(draft.Kept, "shake")), StudioText.Get("effects.shake.toggle"), shake => session.ChangeParticles(d => KeptSettings.Set(d.Kept, "shake", shake == null ? null : shake.IsTheGames ? (object)true : ShakeJson(shake))));
			Heading(StudioText.Get("effects.settings.waits"));
			bool waits = KeptSettings.Get(draft.Kept, "holdsTurn") is bool held && held || KeptSettings.Get(draft.Kept, "holdsTurn") is double;
			Toggle(StudioText.Get("effects.waits.toggle"), waits, on => session.ChangeParticles(d => KeptSettings.Set(d.Kept, "holdsTurn", on ? (object)true : null)));
			Note(waits ? StudioText.Get("effects.waits.on", ("seconds", Seconds(KeptSettings.Get(draft.Kept, "holdsTurn") is double most ? most : MostWait))) : StudioText.Get("effects.waits.off"));
			Heading(StudioText.Get("effects.layers.scale"));
			object sized = KeptSettings.Get(draft.Kept, "scale");
			double width = sized is double s ? s : sized is List<object> wide && wide.Count >= 2 && wide[0] is double w ? w : 1;
			double height = sized is double t ? t : sized is List<object> tall && tall.Count >= 2 && tall[1] is double h ? h : 1;
			bool stretched = Math.Abs(width - height) > 1e-6;
			Stepper(StudioText.Get("effects.variant.times", ("value", width.ToString("0.##", CultureInfo.InvariantCulture))) + (stretched ? " " + StudioText.Get("effects.typed.by", ("value", height.ToString("0.##", CultureInfo.InvariantCulture))) : ""), StudioText.Get("effects.layers.scale_about"), step => session.ChangeParticles(d => KeptSettings.Set(d.Kept, "scale", EffectScale(Math.Round(Math.Max(0.1, width + step * 0.1), 2), stretched ? Math.Round(Math.Max(0.1, height + step * 0.1), 2) : Math.Round(Math.Max(0.1, width + step * 0.1), 2)))), step => step > 0 ? width < 10 : width > 0.11);
			Note(StudioText.Get("effects.layers.stretch"), "text");
			TypedBox.Number(settingsBox, "effect width", StudioText.Get("effects.layers.width"), width, EffectsTyped.MirroredScale, value => Applied(() => session.ChangeParticles(d => KeptSettings.Set(d.Kept, "scale", EffectScale(value, stretched ? height : value)))), 120f, 17f);
			TypedBox.Number(settingsBox, "effect height", StudioText.Get("effects.layers.height"), height, EffectsTyped.MirroredScale, value => Applied(() => session.ChangeParticles(d => KeptSettings.Set(d.Kept, "scale", EffectScale(width, value)))), 120f, 17f);
			List<string> kept = draft.Kept.Select(k => k.Key).Where(k => k != "castCreateEvent" && k != "removeEvent" && k != "shake" && k != "holdsTurn" && k != "scale").ToList();
			if (kept.Count > 0)
			{
				Note(StudioText.Get("effects.particles.kept", ("settings", string.Join(StudioText.Get("common.list_separator"), kept))));
			}
		}

		/// <summary>When a particle effect stops making particles, in words: as its caster finishes (the game's), as it is taken off, once its particles are over (its own time, ""), or on an event of its own.</summary>
		private string ParticleStopWords(string stop)
		{
			return stop.Length == 0 ? StudioText.Get("effects.stages.stop.particles_over") : LookStages.MomentWords(stop, CasterName());
		}

		/// <summary>A whole effect's "scale" as its file writes it: none at 1, one number keeping its shape, else [width, height].</summary>
		public static object EffectScale(double width, double height)
		{
			if (Math.Abs(width - height) < 1e-6)
			{
				return Math.Abs(width - 1) < 1e-6 ? null : (object)Math.Round(width, 4);
			}
			return new List<object> { Math.Round(width, 4), Math.Round(height, 4) };
		}

		/// <summary>A file's "shake" as a shake (true: the game's; an object of strength and length), or null.</summary>
		public static LookShake LookShakeOf(object json)
		{
			if (json is bool on)
			{
				return on ? new LookShake() : null;
			}
			if (json is Art.ArtJsonObject o)
			{
				return new LookShake { Strength = o.Get("strength") is double strength ? strength : 1, Length = o.Get("length") is double length ? length : LookShake.GameLength };
			}
			return null;
		}

		private static Art.ArtJsonObject ShakeJson(LookShake shake)
		{
			Art.ArtJsonObject o = new Art.ArtJsonObject();
			o.Set("strength", Math.Round(shake.Strength, 2));
			o.Set("length", Math.Round(shake.Length, 2));
			return o;
		}

		/// <summary>When a layer's particles pile up into a solid disc that hides the unit (ParticleLayer.Crowd), says so gently, with fixes: fewer at once, or smaller.</summary>
		private void CrowdWarning(ParticleLayer layer)
		{
			ParticleCrowd crowd = layer.Crowd();
			if (!crowd.Hides)
			{
				return;
			}
			string caster = CasterName();
			Note(crowd.White ? StudioText.Get("effects.particles.hides_white", ("caster", caster)) : StudioText.Get("effects.particles.hides_solid", ("caster", caster)), "slotStatus");
			FlowLayout fixes = SentenceView.Flow(settingsBox, "Crowd fixes");
			fixes.wordGap = 10f;
			if (crowd.Fewer > 0)
			{
				int fewer = crowd.Fewer;
				if (layer.Burst > 0)
				{
					SentenceView.Chip(fixes.transform, StudioText.Plural("effects.particles.fix_fewer_burst", fewer), "text", () => LayerChange(l => l.Burst = fewer), 17f);
				}
				else
				{
					double alive = Math.Max(0.05, Math.Min(layer.Lifetime.Max, layer.Loop ? layer.Lifetime.Max : Math.Max(layer.Duration, 0.01)));
					int rate = Math.Max(1, (int)Math.Floor(fewer / alive));
					SentenceView.Chip(fixes.transform, StudioText.Plural("effects.particles.fix_fewer_rate", rate), "text", () => LayerChange(l => l.Rate = rate), 17f);
				}
			}
			double smaller = crowd.Smaller;
			SentenceView.Chip(fixes.transform, StudioText.Get("effects.particles.fix_smaller"), "text", () => LayerChange(l => l.Size = l.Size.Times(smaller / Math.Max(0.001, l.Size.Max))), 17f);
		}
	}

	/// <summary>Making a particle layer's picture a sprite sheet: one picture of frames in rows and columns (typed, Browse, or the one the layer has) or a folder of separate frames (PNG files of one size, laid side by side), read at once into the mod's particles folder; why not in words otherwise.</summary>
	public sealed class ParticleSheetDialog : StudioPage
	{
		private readonly EffectsSession session;

		private readonly Action used;

		private string typed = "";

		private int columns;

		private int rows;

		/// <summary>The dialog for the picked layer's sprite sheet, used called once it is in.</summary>
		public ParticleSheetDialog(EffectsSession session, Action used)
		{
			this.session = session;
			this.used = used;
			(columns, rows) = session.PickedLayer.Tiles;
			if (columns * rows <= 1)
			{
				columns = 4;
				rows = 1;
			}
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("effects.sheet.title");

		/// <summary>Lays out the explanation, the path field with Browse, the columns and rows, Use, and Cancel.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			Ui.Text(panel, Title, 32f, true);
			Ui.Text(panel, StudioText.Get("effects.sheet.text"), WorkbenchUi.NoteSize, false, "muted");
			HorizontalLayoutGroup row = Ui.Row(panel, 12f);
			TMP_InputField field = Ui.TextField(row.transform, StudioText.Get("effects.sheet.hint"), typed, text => typed = text);
			field.name = "Sheet path";
			TextMeshProUGUI problem = Ui.Text(panel, "", WorkbenchUi.NoteSize, false, "error");
			FilePicker.Browse(row.transform, app, () => FileUse.Sheet(session.ModRoot, typed), path =>
			{
				if (field != null)
				{
					field.text = path;
				}
			});
			HorizontalLayoutGroup grid = Ui.Row(panel, 12f);
			TypedBox.Number(grid.transform, "sheet columns", StudioText.Get("effects.sheet.columns_typed"), columns, NumberRule.Wholes(1, 64), value =>
			{
				columns = (int)Math.Round(value);
				return null;
			}, 120f, 19f);
			TypedBox.Number(grid.transform, "sheet rows", StudioText.Get("effects.sheet.rows_typed"), rows, NumberRule.Wholes(1, 64), value =>
			{
				rows = (int)Math.Round(value);
				return null;
			}, 120f, 19f);
			Ui.Text(panel, StudioText.Get("effects.sheet.folder_note"), WorkbenchUi.NoteSize, false, "muted");
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.cancel"), app.CloseDialog, ButtonKind.Plain, 170f);
			ThemedButton use = Ui.Button(buttons.transform, StudioText.Get("common.use"), () => Use(app, problem), ButtonKind.Primary, 170f);
			use.name = "Use sheet";
		}

		private void Use(StudioApp app, TextMeshProUGUI problem)
		{
			string path = FilePaths.Typed(typed, session.ModRoot) ?? "";
			string why;
			if (Directory.Exists(path))
			{
				why = session.UseFrames(Directory.GetFiles(path).Where(LookFiles.IsFrame).OrderBy(f => f, StringComparer.Ordinal).ToList());
			}
			else
			{
				why = session.UseSheet(string.IsNullOrWhiteSpace(typed) ? null : Path.GetFullPath(path), columns, rows);
			}
			if (why != null)
			{
				problem.text = StudioText.Sentence(why);
				return;
			}
			app.CloseDialog();
			used?.Invoke();
		}
	}
}
