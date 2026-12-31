using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Ironhide.Legends.Model.Content;
using Lokr.Studio.Effects;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The effects screen's building-block shader (the game's "shader": {"blocks": [...]}, BlockShaders): ready stacks to start from in words, the blocks stacked in their order as cards (switched off or on, moved up or down, taken out), each saying what it does with its settings under it (colours, numbers typed in the game's ranges, choices, a picture of the mod's or ours, a switch), what the game would leave out, and Add a block offering only what the place takes; for a look, a stage and a particle layer alike, every change written at once and played again.</summary>
	public sealed partial class EffectsScreen
	{
		/// <summary>The building-block shader of a place: its prefix names its pieces, now gives its blocks, change edits them (written into the mod), target says which blocks go on it.</summary>
		private void BlocksSettings(string prefix, Func<List<LookBlock>> now, Action<Action<List<LookBlock>>> change, ShaderBlockTarget target)
		{
			List<LookBlock> blocks = now() ?? new List<LookBlock>();
			Note(target == ShaderBlockTarget.ParticleLayer ? StudioText.Get("blocks.intro_layer") : StudioText.Get("blocks.intro"));
			FlowLayout starts = SentenceView.Flow(settingsBox, prefix + "block presets");
			starts.wordGap = 8f;
			starts.lineGap = 6f;
			Ui.Text(starts.transform, StudioText.Get("blocks.start"), 17f, false, "text");
			foreach (BlockShaders.Preset preset in BlockShaders.Presets.Where(p => p.GoesOn(target)))
			{
				string id = preset.Id;
				ThemedButton chip = SentenceView.Chip(starts.transform, BlockShaders.PresetWords(id), "text", () =>
				{
					change(list =>
					{
						list.Clear();
						list.AddRange(BlockShaders.PresetBlocks(id));
					});
					StudioEvents.Raise("shader.blocks_preset", ("preset", id));
				}, 17f);
				chip.name = prefix + "preset " + id;
				Ui.Tooltip(chip.gameObject, BlockShaders.PresetAbout(id));
			}
			UiAnchors.Register("effects.blocks.presets", starts);
			if (blocks.Count == 0)
			{
				Note(StudioText.Get("blocks.empty"), "text");
			}
			for (int i = 0; i < blocks.Count; i++)
			{
				BlockCard(prefix, blocks, i, change, target);
			}
			foreach (string problem in BlockShaders.Problems(blocks, target))
			{
				Note(StudioText.Get("blocks.left_out", ("why", problem)), "error");
			}
			foreach (string missing in BlockShaders.MissingPictures(blocks, session?.ModRoot))
			{
				Note(StudioText.Get("blocks.picture.not_found", ("name", missing)), "error");
			}
			List<string> addable = BlockShaders.For(target).Where(n => BlockShaders.Fits(blocks, n)).ToList();
			RectTransform add = ChoiceChip(StudioText.Get("blocks.add"), anchor => Choices(anchor, StudioText.Get("blocks.ask_add"), addable.Select(n => (BlockShaders.Words(n), BlockShaders.About(n), false, (Action)(() =>
			{
				change(list => list.Add(new LookBlock { Name = n }));
				StudioEvents.Raise("shader.block_added", ("block", n));
			})))));
			add.name = prefix + "Add a block";
			UiAnchors.Register("effects.blocks.add", add);
			if (addable.Count == 0)
			{
				Note(StudioText.Get("blocks.all_in"));
			}
		}

		/// <summary>One block's card (its place in the order and name, switched off said, what it does; Switch off or on, Up, Down, Take out), then its settings when it is on.</summary>
		private void BlockCard(string prefix, List<LookBlock> blocks, int index, Action<Action<List<LookBlock>>> change, ShaderBlockTarget target)
		{
			LookBlock block = blocks[index];
			bool known = ShaderBlocks.Knows(block.Name);
			Image face = Ui.Image(settingsBox, block.On ? "button" : "input", null, prefix + "block " + (index + 1));
			if (index == 0)
			{
				UiAnchors.Register("effects.blocks.first", face);
			}
			VerticalLayoutGroup words = face.gameObject.AddComponent<VerticalLayoutGroup>();
			words.padding = Ui.Pad(12, 12, 7, 9);
			words.spacing = 6f;
			words.childControlWidth = true;
			words.childControlHeight = true;
			words.childForceExpandWidth = true;
			words.childForceExpandHeight = false;
			string name = known ? BlockShaders.Words(block.Name) : block.Name;
			Ui.Text(face.transform, block.On ? StudioText.Get("blocks.card", ("number", index + 1), ("name", name)) : StudioText.Get("blocks.card_off", ("number", index + 1), ("name", name)), 18f, true, block.On ? "text" : "muted");
			Ui.Text(face.transform, known ? BlockShaders.About(block.Name) : StudioText.Get("blocks.unknown", ("name", block.Name)), 14f, false, known ? "muted" : "error");
			if (known && !ShaderBlocks.GoesOn(block.Name, target))
			{
				Ui.Text(face.transform, StudioText.Get("blocks.not_here", ("where", BlockWhere(block.Name))), 14f, false, "error");
			}
			FlowLayout tools = SentenceView.Flow(face.transform, "Block tools");
			tools.wordGap = 8f;
			ThemedButton toggle = SentenceView.Chip(tools.transform, block.On ? StudioText.Get("blocks.switch_off") : StudioText.Get("blocks.switch_on"), "text", () =>
			{
				change(list => list[index].On = !list[index].On);
				StudioEvents.Raise("shader.block_switched", ("block", block.Name), ("on", !block.On));
			}, 15f);
			toggle.name = "Switch block";
			if (index == 0)
			{
				UiAnchors.Register("effects.blocks.switch", toggle);
			}
			ThemedButton up = SentenceView.Chip(tools.transform, StudioText.Get("effects.stages.up"), "text", () =>
			{
				change(list => Move(list, index, -1));
				StudioEvents.Raise("shader.block_moved", ("block", block.Name));
			}, 15f);
			up.name = "Block up";
			up.interactable = index > 0;
			ThemedButton down = SentenceView.Chip(tools.transform, StudioText.Get("effects.stages.down"), "text", () =>
			{
				change(list => Move(list, index, 1));
				StudioEvents.Raise("shader.block_moved", ("block", block.Name));
			}, 15f);
			down.name = "Block down";
			down.interactable = index < blocks.Count - 1;
			SentenceView.Chip(tools.transform, StudioText.Get("effects.stages.remove"), "error", () => change(list => list.RemoveAt(index)), 15f).name = "Take block out";
			if (!block.On || !known)
			{
				return;
			}
			string boxes = prefix + "block " + (index + 1) + " ";
			foreach (ShaderBlocks.Setting setting in ShaderBlocks.SettingsOf(block.Name))
			{
				if (block.Name == "mask" && setting.key == "image" && block.Get("shape") != "image")
				{
					continue;
				}
				BlockSettingRow(boxes, block, setting, value => BlockValue(change, index, block.Name, setting.key, value));
			}
			if (block.Name == "layer" || block.Name == "mask")
			{
				Note(block.Name == "layer" ? StudioText.Get("blocks.picture_note.layer") : StudioText.Get("blocks.picture_note.mask"));
			}
			if (block.Name == "warp")
			{
				Note(StudioText.Get("effects.shader.warp.mask"));
			}
		}

		/// <summary>One setting of a block: its words, then a colour setting, a number typed in its range, a chip of its choices, a picture chip or a switch.</summary>
		private void BlockSettingRow(string boxes, LookBlock block, ShaderBlocks.Setting setting, Func<string, string> set)
		{
			string now = block.Get(setting.key);
			string words = BlockShaders.SettingWords(block.Name, setting.key);
			switch (setting.kind)
			{
				case ShaderBlocks.Colour:
					Note(words, "text");
					ColourSetting(boxes + setting.key, now != null && now.Length == 9 && now.EndsWith("FF", StringComparison.OrdinalIgnoreCase) ? now.Substring(0, 7) : now, picked => set(picked));
					break;
				case ShaderBlocks.Number:
				{
					NumberRule rule = NumberRule.Decimal(setting.min, setting.max, 3);
					double.TryParse(now, NumberStyles.Float, CultureInfo.InvariantCulture, out double value);
					TypedBox.Number(settingsBox, boxes + setting.key, words, value, rule, typed => set(TypedNumber.Show(typed, rule)), 120f, 17f);
					break;
				}
				case ShaderBlocks.Choice:
					Note(words, "text");
					ChoiceChip(BlockShaders.ChoiceWords(setting.key, now), anchor => Choices(anchor, words, setting.choices.Select(c => (BlockShaders.ChoiceWords(setting.key, c), (string)null, c == now, (Action)(() => set(c)))))).name = boxes + setting.key;
					break;
				case ShaderBlocks.Switch:
					ShaderBlocks.ReadSwitch(now, out bool on);
					Toggle(words, on, value => set(value ? "true" : "false"));
					break;
				default:
					Note(words, "text");
					RectTransform chip = ChoiceChip(string.IsNullOrEmpty(now) ? StudioText.Get("blocks.picture.pick") : BlockShaders.PictureWords(now), anchor => Choices(anchor, StudioText.Get("blocks.picture.ask"), BlockPictureRows(now, set), 420f, 1));
					chip.name = boxes + setting.key;
					UiAnchors.Register("effects.blocks.picture", chip);
					break;
			}
		}

		/// <summary>The pictures a block can name: ours, the mod's own (its art/), and one of the modder's own files (copied into art/).</summary>
		private List<(string, string, bool, Action)> BlockPictureRows(string now, Func<string, string> set)
		{
			List<(string, string, bool, Action)> rows = ShaderBlocks.OurPictures.Select(p => (BlockShaders.PictureWords(p), StudioText.Get("effects.picture.bundle_note"), p == now, (Action)(() => set(p)))).ToList();
			rows.AddRange(BlockShaders.Pictures(session?.ModRoot).Where(p => !ShaderBlocks.OurPictures.Contains(p)).Select(p => (p, (string)null, string.Equals(p, now, StringComparison.OrdinalIgnoreCase), (Action)(() => set(p)))));
			rows.Add((StudioText.Get("blocks.picture.own"), (string)null, false, (Action)(() => app?.ShowDialog(new BlockPictureDialog(session?.ModRoot, picked =>
			{
				set(picked);
				Changed(true);
			})))));
			return rows;
		}

		/// <summary>Sets a block's setting when the game takes the value (null), else says why, nothing changed.</summary>
		private string BlockValue(Action<Action<List<LookBlock>>> change, int index, string block, string key, string value)
		{
			string why = BlockShaders.Check(block, key, value);
			if (why != null)
			{
				return StudioText.Sentence(StudioText.Get("effects.typed.shader_refused", ("why", why)));
			}
			return Applied(() =>
			{
				change(list =>
				{
					if (index < list.Count)
					{
						list[index].Values[key] = value.Trim();
					}
				});
				StudioEvents.Raise("shader.block_changed", ("block", block), ("setting", key));
			});
		}

		/// <summary>Where a block goes, in words (for one that a place doesn't take).</summary>
		private static string BlockWhere(string block)
		{
			return ShaderBlocks.GoesOn(block, ShaderBlockTarget.Unit) ? StudioText.Get("blocks.where.everything") : ShaderBlocks.GoesOn(block, ShaderBlockTarget.ParticleLayer) ? StudioText.Get("blocks.where.not_units") : StudioText.Get("blocks.where.effects");
		}

		private static void Move(List<LookBlock> list, int index, int step)
		{
			int to = index + step;
			if (index < 0 || index >= list.Count || to < 0 || to >= list.Count)
			{
				return;
			}
			LookBlock moved = list[index];
			list.RemoveAt(index);
			list.Insert(to, moved);
		}
	}

	/// <summary>Picking a picture of the modder's own for a block of the building-block shader (a layer, a mask): a PNG or JPEG typed, pasted or picked with Browse; Use copies it into the mod's art/ folder (BlockShaders.CopyPicture) and gives its name, or says why it can't.</summary>
	public sealed class BlockPictureDialog : StudioPage
	{
		private readonly string modRoot;

		private readonly Action<string> picked;

		private string typed = "";

		/// <summary>The dialog for a mod's block picture, picked given its name once it is in.</summary>
		public BlockPictureDialog(string modRoot, Action<string> picked)
		{
			this.modRoot = modRoot;
			this.picked = picked;
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("blocks.picture.title");

		/// <summary>Lays out the explanation, the path field with Browse and Use, and Cancel.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			Ui.Text(panel, Title, 32f, true);
			Ui.Text(panel, StudioText.Get("blocks.picture.text"), WorkbenchUi.NoteSize, false, "muted");
			HorizontalLayoutGroup row = Ui.Row(panel, 12f);
			TMP_InputField field = Ui.TextField(row.transform, StudioText.Get("effects.particles.picture_hint"), typed, text => typed = text);
			TextMeshProUGUI problem = Ui.Text(panel, "", WorkbenchUi.NoteSize, false, "error");
			FilePicker.Browse(row.transform, app, () => FileUse.Picture(modRoot, typed), path =>
			{
				if (field != null)
				{
					field.text = path;
					Use(app, path, problem);
				}
			});
			TypedFirst.Needs(Ui.Button(row.transform, StudioText.Get("common.use"), () => Use(app, typed, problem), ButtonKind.Primary, 140f), field, StudioText.Sentence(StudioText.Get("icons.own.type_first")));
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.cancel"), app.CloseDialog, ButtonKind.Plain, 170f);
		}

		/// <summary>Copies the picture at a path into the mod's art/ and gives its name, or says why it can't.</summary>
		private void Use(StudioApp app, string typedPath, TextMeshProUGUI problem)
		{
			string name = BlockShaders.CopyPicture(modRoot, FilePaths.Typed(typedPath, modRoot) ?? "", out string why);
			if (name == null)
			{
				problem.text = StudioText.Sentence(why);
				return;
			}
			app.CloseDialog();
			StudioEvents.Raise("shader.block_picture", ("picture", name));
			picked?.Invoke(name);
		}
	}
}
