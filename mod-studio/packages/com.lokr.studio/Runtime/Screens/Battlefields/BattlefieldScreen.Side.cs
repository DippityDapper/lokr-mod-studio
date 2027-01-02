using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.View.Game;
using Lokr.Studio.Adventures;
using Lokr.Studio.Battlefields;
using Lokr.Studio.Maps;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	public sealed partial class BattlefieldScreen
	{
		/// <summary>Lays the side column out again: the picked thing's card (first), the battlefield's settings (its ground, its variants, its hexes and tags, its parallax edges), its scenery, then what the game's own checks find.</summary>
		public void FillSide()
		{
			if (side == null)
			{
				return;
			}
			Clear(side);
			popover?.Close();
			popover = null;
			if (selected != null && Exists(selected))
			{
				switch (selected.kind)
				{
					case BattlefieldPick.Piece:
						LayerCard(selected.name);
						PieceCard.Fill(side, this, selected.name);
						break;
					case BattlefieldPick.Hero:
					case BattlefieldPick.Enemy:
						SpawnCard(selected);
						break;
					case BattlefieldPick.Prop:
						PropCard(selected.index);
						break;
					case BattlefieldPick.Position:
						PositionCard(selected.name);
						break;
				}
			}
			else
			{
				VerticalLayoutGroup none = WordsUi.Card(side, "Picked");
				WordsUi.Heading(none.transform, StudioText.Get("battlefield.section.picked"));
				WordsUi.Note(none.transform, tool == BattlefieldBoard.Picking ? StudioText.Get("battlefield.picked.none") : StudioText.Get("battlefield.picked.painting"));
			}
			GroundCard();
			VariantsCard();
			HexesCard();
			ParallaxCard();
			SceneryCard();
			WalkCard();
			VerticalLayoutGroup card = WordsUi.Card(side, "Checks");
			UiAnchors.Register("battlefield.checks", card);
			WordsUi.Heading(card.transform, StudioText.Get("battlefield.section.checks"));
			checks = (RectTransform)Ui.Column(card.transform, 6f, null, "Check lines").transform;
			FillChecks();
		}

		private void LayerCard(string id)
		{
			VerticalLayoutGroup card = WordsUi.Card(side, "Layer");
			UiAnchors.Register("battlefield.layer", card);
			WordsUi.Heading(card.transform, StudioText.Get("battlefield.layer.title", ("piece", id))).name = "Layer heading";
			JSONNode piece = Piece(id);
			string now = piece != null && piece.HasKey("layer") && piece["layer"].IsString ? piece["layer"].Value : BoardScenery.Units;
			FlowLayout chips = WordsUi.Chips(card.transform, "Layers");
			foreach (string layer in BoardScenery.Layers)
			{
				string which = layer;
				WordsUi.Choice(chips.transform, LayerWords(layer), now == layer, () =>
				{
					SetLayer(id, which);
					FillSide();
				}).name = "Layer " + layer;
			}
		}

		private void SpawnCard(BattlefieldPick pick)
		{
			List<JSONNode> items = draft.Items(variant, pick.List);
			JSONNode spawn = items[pick.index];
			bool hero = pick.kind == BattlefieldPick.Hero;
			VerticalLayoutGroup card = WordsUi.Card(side, hero ? "Party place" : "Enemy");
			UiAnchors.Register("battlefield.spawn", card);
			string unit = spawn.HasKey("unit") && spawn["unit"].IsString ? spawn["unit"].Value : "?";
			WordsUi.Heading(card.transform, hero ? StudioText.Get("battlefield.hero.heading", ("number", (pick.index + 1).ToString(CultureInfo.InvariantCulture))) : StudioText.Get("battlefield.enemy.heading", ("unit", unit))).name = "Spawn heading";
			WordsUi.Note(card.transform, hero ? StudioText.Get("battlefield.hero.text") : StudioText.Get("battlefield.enemy.text"));
			Vector2 at = BattlefieldDraft.Point(spawn) ?? Vector2.zero;
			Vector2Int? hex = board?.HexAt(at);
			WordsUi.Note(card.transform, !hex.HasValue ? StudioText.Get("battlefield.spawn.off_board") : board.Walkable(hex.Value) ? StudioText.Get("battlefield.spawn.on_hex", ("q", hex.Value.x.ToString(CultureInfo.InvariantCulture)), ("r", hex.Value.y.ToString(CultureInfo.InvariantCulture))) : StudioText.Get("battlefield.spawn.on_blocked", ("q", hex.Value.x.ToString(CultureInfo.InvariantCulture)), ("r", hex.Value.y.ToString(CultureInfo.InvariantCulture)))).name = "Spawn hex";
			FlowLayout chips = WordsUi.Chips(card.transform, "Spawn settings");
			if (hero)
			{
				bool legend = spawn.HasKey("legend") && spawn["legend"].IsBoolean && spawn["legend"].AsBool;
				WordsUi.Choice(chips.transform, StudioText.Get("battlefield.hero.legend"), legend, () => SetLegend(pick.index)).name = "The legend's place";
			}
			else
			{
				WorkbenchUi.Small(chips.transform, StudioText.Get("battlefield.enemy.change"), () => ChangeEnemyUnit(pick.index), ButtonKind.Plain, 170f, 40f).name = "Change the unit";
			}
			bool flipped = spawn.HasKey("flipped") && spawn["flipped"].IsBoolean && spawn["flipped"].AsBool;
			WordsUi.Choice(chips.transform, StudioText.Get("battlefield.spawn.faces_left"), flipped, () =>
			{
				draft.ChangeItem(variant, pick.List, pick.index, item =>
				{
					if (flipped)
					{
						item.Remove("flipped");
					}
					else
					{
						item["flipped"] = true;
					}
					return true;
				});
				Say(flipped ? StudioText.Get("battlefield.said.faces_right") : StudioText.Get("battlefield.said.faces_left"));
			}).name = "Faces left";
			if (!hero && spawn.HasKey("config"))
			{
				WordsUi.Note(card.transform, StudioText.Get("battlefield.enemy.config"));
			}
			WorkbenchUi.Small(card.transform, StudioText.Get("battlefield.remove"), RemovePicked, ButtonKind.Plain, 140f, 40f).name = "Take it off";
		}

		private void SetLegend(int index)
		{
			List<JSONNode> heroes = draft.Items(variant, BattlefieldDraft.Heroes);
			draft.Change(tree =>
			{
				JSONNode list = tree["variants"][variant][BattlefieldDraft.Heroes];
				for (int i = 0; i < list.Count; i++)
				{
					if (i == index)
					{
						list[i]["legend"] = true;
					}
					else if (list[i].HasKey("legend"))
					{
						list[i].Remove("legend");
					}
				}
				return true;
			});
			Say(StudioText.Get("battlefield.said.legend", ("number", (index + 1).ToString(CultureInfo.InvariantCulture))));
		}

		private void ChangeEnemyUnit(int index)
		{
			StudioContent content = Content;
			if (app == null || content == null)
			{
				return;
			}
			app.ShowDialog(new CataloguePicker(StudioText.Get("battlefield.pick_enemy.title"), StudioText.Get("battlefield.pick_enemy.text"), CataloguePicker.Units(content, null, false), item =>
			{
				draft.ChangeItem(variant, BattlefieldDraft.Enemies, index, spawn =>
				{
					spawn["unit"] = item.Id;
					return true;
				});
				Say(StudioText.Get("battlefield.said.enemy_unit", ("unit", item.Id)));
			}).WithPortraits(content));
		}

		private void PropCard(int index)
		{
			JSONNode prop = draft.Items(variant, BattlefieldDraft.Objects)[index];
			VerticalLayoutGroup card = WordsUi.Card(side, "Prop");
			UiAnchors.Register("battlefield.prop", card);
			bool image = prop.HasKey("image") && prop["image"].IsString;
			string name = image ? prop["image"].Value : prop.HasKey("prefab") && prop["prefab"].IsString ? prop["prefab"].Value : "?";
			WordsUi.Heading(card.transform, StudioText.Get("battlefield.prop.heading", ("prop", name))).name = "Prop heading";
			WordsUi.Note(card.transform, image ? StudioText.Get("battlefield.prop.image", ("words", PictureWords(name))) : StudioText.Get("battlefield.prop.game"));
			FlowLayout chips = WordsUi.Chips(card.transform, "Prop settings");
			bool flipped = prop.HasKey("flipX") && prop["flipX"].IsBoolean && prop["flipX"].AsBool;
			WordsUi.Choice(chips.transform, StudioText.Get("battlefield.prop.flip"), flipped, () =>
			{
				draft.ChangeItem(variant, BattlefieldDraft.Objects, index, item =>
				{
					if (flipped)
					{
						item.Remove("flipX");
					}
					else
					{
						item["flipX"] = true;
					}
					return true;
				});
				Say(StudioText.Get("battlefield.said.prop_flipped", ("prop", name)));
			}).name = "Flip it";
			if (prop.HasKey("parent") || prop.HasKey("config"))
			{
				WordsUi.Note(card.transform, StudioText.Get("battlefield.prop.kept"));
			}
			WorkbenchUi.Small(card.transform, StudioText.Get("battlefield.remove"), RemovePicked, ButtonKind.Plain, 140f, 40f).name = "Take it off";
		}

		private void PositionCard(string name)
		{
			bool own = draft.Positions().Any(p => p.Key == name);
			VerticalLayoutGroup card = WordsUi.Card(side, "Position");
			UiAnchors.Register("battlefield.position", card);
			WordsUi.Heading(card.transform, StudioText.Get("battlefield.position.heading", ("position", name))).name = "Position heading";
			WordsUi.Note(card.transform, own ? StudioText.Get("battlefield.position.text") : StudioText.Get("battlefield.position.base"));
			if (own)
			{
				TMP_InputField field = Ui.TextField(card.transform, StudioText.Get("battlefield.position.name_hint"), name, null);
				field.name = "Position name";
				field.onEndEdit.AddListener(typed =>
				{
					string why = draft.RenamePosition(name, typed, board?.AllPositions().Select(p => p.Key).Where(p => p != name));
					if (why != null)
					{
						Say(why, true);
						return;
					}
					string now = (typed ?? "").Trim();
					if (now.Length > 0 && now != name)
					{
						selected = new BattlefieldPick { kind = BattlefieldPick.Position, name = now };
						Say(StudioText.Get("battlefield.said.position_renamed", ("from", name), ("to", now)));
						ShowOnBoard();
						FillSide();
					}
				});
				WorkbenchUi.Small(card.transform, StudioText.Get("battlefield.remove"), RemovePicked, ButtonKind.Plain, 140f, 40f).name = "Take it off";
			}
		}

		/// <summary>Takes the picked thing off (a spawn, a prop, a piece, a named position of its own) and says so.</summary>
		public void RemovePicked()
		{
			if (selected == null)
			{
				return;
			}
			bool removed;
			switch (selected.kind)
			{
				case BattlefieldPick.Piece:
					Remove(selected.name);
					return;
				case BattlefieldPick.Position:
					removed = draft.RemovePosition(selected.name);
					break;
				default:
					removed = draft.RemoveItem(variant, selected.List, selected.index);
					break;
			}
			if (removed)
			{
				Say(StudioText.Get("battlefield.said.removed"));
				Pick(null);
			}
		}

		private void GroundCard()
		{
			VerticalLayoutGroup card = WordsUi.Card(side, "Ground");
			UiAnchors.Register("battlefield.ground", card);
			WordsUi.Heading(card.transform, StudioText.Get("battlefield.section.ground"));
			string background = draft.Background;
			string game = draft.Base;
			WordsUi.Note(card.transform, background != null ? StudioText.Get("battlefield.ground.picture", ("picture", background), ("words", PictureWords(background))) : game != null ? StudioText.Get("battlefield.ground.game", ("battlefield", game)) : StudioText.Get("battlefield.ground.plain")).name = "Ground now";
			FlowLayout chips = WordsUi.Chips(card.transform, "Ground choices");
			UiAnchors.Register("battlefield.ground.picture", WorkbenchUi.Small(chips.transform, StudioText.Get("battlefield.ground.pick_picture"), () => FilePicker.Pick(app, MapScreen.ScenePictureUse(draft.ModRoot), path => UseBackground(path)), ButtonKind.Plain, 180f, 40f)).name = "Your picture";
			if (background != null)
			{
				WorkbenchUi.Small(chips.transform, StudioText.Get("battlefield.ground.clear_picture"), () =>
				{
					if (draft.ClearBackground())
					{
						Say(StudioText.Get("battlefield.said.background_cleared"));
					}
				}, ButtonKind.Plain, 200f, 40f).name = "No picture";
			}
			UiAnchors.Register("battlefield.ground.game", WorkbenchUi.Small(chips.transform, StudioText.Get("battlefield.ground.pick_game"), () => GameBattlefieldPicker.Show(app, StudioText.Get("battlefield.pick_game.title"), StudioText.Get("battlefield.pick_game.text"), chosen => UseBase(chosen)), ButtonKind.Plain, 220f, 40f)).name = "A game battlefield's art";
			if (game != null)
			{
				WorkbenchUi.Small(chips.transform, StudioText.Get("battlefield.ground.own"), () => UseBase(null), ButtonKind.Plain, 200f, 40f).name = "Ground of its own";
			}
			JSONNode boardSpec = draft.Board;
			if (boardSpec != null && game == null)
			{
				WordsUi.Note(card.transform, StudioText.Get("battlefield.ground.size"));
				foreach (string axis in new[] { "width", "height" })
				{
					string which = axis;
					int value = boardSpec.HasKey(axis) ? boardSpec[axis].AsInt : 0;
					HorizontalLayoutGroup size = Ui.Row(card.transform, 10f, null, "Size " + axis);
					size.childAlignment = TextAnchor.MiddleLeft;
					size.childForceExpandWidth = false;
					string axisWords = axis == "width" ? StudioText.Get("battlefield.ground.width") : StudioText.Get("battlefield.ground.height");
					TextMeshProUGUI label = Ui.Text(size.transform, axisWords, WordsUi.TextSize, true, "text", TextAlignmentOptions.MidlineLeft);
					label.name = "Axis " + axis;
					Ui.Size(label, 110f, 40f).minWidth = 110f;
					WordsUi.Stepper(size.transform, value.ToString(CultureInfo.InvariantCulture), step => Resize(which, value + step)).name = "Size " + axis;
				}
			}
		}

		/// <summary>Gives the battlefield a picture of the modder's as its ground; its name, or null when the file can't be one.</summary>
		public string UseBackground(string path)
		{
			AtlasArt art = ReadPicture(path);
			if (art == null)
			{
				return null;
			}
			string name = draft.SetBackground(art, Path.GetFileName((path ?? "").TrimEnd(Path.DirectorySeparatorChar)));
			if (name != null)
			{
				Say(StudioText.Get("battlefield.said.background", ("picture", name)));
				StudioEvents.Raise("battlefield.ground_changed", ("battlefield", draft.Id), ("ground", "picture"));
			}
			return name;
		}

		/// <summary>Builds the battlefield on a game battlefield's art (null: ground of its own), its board kept.</summary>
		public bool UseBase(string game)
		{
			bool changed = draft.SetBase(game, board?.Built?.Layout);
			if (changed)
			{
				Say(game != null ? StudioText.Get("battlefield.said.base", ("battlefield", game)) : StudioText.Get("battlefield.said.own_ground"));
				StudioEvents.Raise("battlefield.ground_changed", ("battlefield", draft.Id), ("ground", game != null ? "game" : "own"));
			}
			return changed;
		}

		/// <summary>Sets a battlefield of its own's width or height in hexes (1 to 40), one step of Undo.</summary>
		public bool Resize(string axis, int value)
		{
			if (value < 1 || value > 40)
			{
				return false;
			}
			bool changed = draft.Change(tree =>
			{
				JSONNode first = tree["boards"][0];
				if (first.HasKey(axis) && first[axis].AsInt == value)
				{
					return false;
				}
				first[axis] = value;
				return true;
			});
			if (changed)
			{
				Say(StudioText.Get("battlefield.said.size", ("width", draft.Board["width"].AsInt.ToString(CultureInfo.InvariantCulture)), ("height", draft.Board["height"].AsInt.ToString(CultureInfo.InvariantCulture))));
			}
			return changed;
		}

		private void VariantsCard()
		{
			VerticalLayoutGroup card = WordsUi.Card(side, "Variants");
			UiAnchors.Register("battlefield.variants", card);
			WordsUi.Heading(card.transform, StudioText.Get("battlefield.section.variants"));
			List<string> names = draft.Variants();
			if (names.Count == 0)
			{
				WordsUi.Note(card.transform, StudioText.Get("battlefield.variants.base"));
				WorkbenchUi.Small(card.transform, StudioText.Get("battlefield.variants.own"), () =>
				{
					if (draft.OwnVariants())
					{
						Say(StudioText.Get("battlefield.said.own_variants"));
					}
				}, ButtonKind.Plain, 220f, 40f).name = "Change its variants";
				return;
			}
			WordsUi.Note(card.transform, StudioText.Get("battlefield.variants.text"));
			FlowLayout chips = WordsUi.Chips(card.transform, "Variant chips");
			for (int i = 0; i < names.Count; i++)
			{
				int index = i;
				WordsUi.Choice(chips.transform, names[i], i == variant, () => ShowVariant(index)).name = "Variant " + names[i];
			}
			WorkbenchUi.Small(chips.transform, StudioText.Get("battlefield.variants.add"), () =>
			{
				int made = draft.AddVariant(variant);
				Say(StudioText.Get("battlefield.said.variant_added", ("variant", draft.Variants().ElementAtOrDefault(made) ?? "")));
				ShowVariant(made);
			}, ButtonKind.Plain, 150f, 40f).name = "Add a variant";
			TMP_InputField field = Ui.TextField(card.transform, StudioText.Get("battlefield.variants.name_hint"), names.ElementAtOrDefault(variant) ?? "", null);
			field.name = "Variant name";
			field.onEndEdit.AddListener(typed =>
			{
				string why = draft.RenameVariant(variant, typed);
				if (why != null)
				{
					Say(why, true);
				}
			});
			int heroes = draft.Items(variant, BattlefieldDraft.Heroes).Count;
			int enemies = draft.Items(variant, BattlefieldDraft.Enemies).Count;
			string props = draft.KeepsBaseProps(variant) ? StudioText.Get("battlefield.variants.base_props") : StudioText.Plural("battlefield.variants.props", draft.Items(variant, BattlefieldDraft.Objects).Count);
			WordsUi.Note(card.transform, StudioText.Get("battlefield.variants.counts", ("heroes", StudioText.Plural("battlefield.variants.heroes", heroes)), ("enemies", StudioText.Plural("battlefield.variants.enemies", enemies)), ("props", props))).name = "Variant counts";
			if (names.Count > 1)
			{
				WorkbenchUi.Small(card.transform, StudioText.Get("battlefield.variants.remove"), () =>
				{
					if (draft.RemoveVariant(variant))
					{
						Say(StudioText.Get("battlefield.said.variant_removed"));
						ShowVariant(Mathf.Max(0, variant - 1));
					}
				}, ButtonKind.Plain, 200f, 40f).name = "Take the variant off";
			}
		}

		private void HexesCard()
		{
			VerticalLayoutGroup card = WordsUi.Card(side, "Hexes");
			UiAnchors.Register("battlefield.hexes", card);
			WordsUi.Heading(card.transform, StudioText.Get("battlefield.section.hexes"));
			BoardLayout layout = board?.Built?.Layout;
			if (layout != null)
			{
				int walkable = layout.hexes.Count(h => board.Walkable(h.hex));
				WordsUi.Note(card.transform, StudioText.Get("battlefield.hexes.counts", ("width", layout.width.ToString(CultureInfo.InvariantCulture)), ("height", layout.height.ToString(CultureInfo.InvariantCulture)), ("walkable", walkable.ToString(CultureInfo.InvariantCulture)), ("blocked", (layout.hexes.Count - walkable).ToString(CultureInfo.InvariantCulture)))).name = "Hex counts";
			}
			WordsUi.Note(card.transform, StudioText.Get("battlefield.hexes.text"));
			List<string> tags = draft.Tags();
			WordsUi.Note(card.transform, tags.Count == 0 ? StudioText.Get("battlefield.tags.none") : StudioText.Get("battlefield.tags.text"));
			foreach (string name in tags)
			{
				string which = name;
				HorizontalLayoutGroup row = Ui.Row(card.transform, 8f, null, "Tag " + name);
				row.childAlignment = TextAnchor.MiddleLeft;
				bool painting = tool == BattlefieldBoard.PaintTag && tag == name;
				TextMeshProUGUI words = Ui.Text(row.transform, StudioText.Get("battlefield.tags.line", ("tag", name), ("hexes", StudioText.Plural("battlefield.tags.hexes", draft.Tagged(name).Count))), WordsUi.TextSize, false, "text", TextAlignmentOptions.MidlineLeft);
				words.richText = false;
				Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
				WordsUi.Choice(row.transform, StudioText.Get("battlefield.tags.paint"), painting, () => UseTool(painting ? BattlefieldBoard.Picking : BattlefieldBoard.PaintTag, which)).name = "Paint " + name;
				WorkbenchUi.Small(row.transform, StudioText.Get("battlefield.tags.remove"), () =>
				{
					if (draft.RemoveTag(which))
					{
						if (tag == which)
						{
							UseTool(BattlefieldBoard.Picking, null);
						}
						Say(StudioText.Get("battlefield.said.tag_removed", ("tag", which)));
					}
				}, ButtonKind.Plain, 60f, 40f).name = "Take " + name + " off";
			}
			if (tool == BattlefieldBoard.PaintTag && tag != null)
			{
				TMP_InputField field = Ui.TextField(card.transform, StudioText.Get("battlefield.tags.name_hint"), tag, null);
				field.name = "Tag name";
				field.onEndEdit.AddListener(typed =>
				{
					string was = tag;
					string why = draft.RenameTag(was, typed);
					if (why != null)
					{
						Say(why, true);
						return;
					}
					string now = (typed ?? "").Trim();
					if (now.Length > 0 && now != was)
					{
						tag = now;
						if (board != null)
						{
							board.Tag = now;
						}
						Say(StudioText.Get("battlefield.said.tag_renamed", ("from", was), ("to", now)));
						FillSide();
					}
				});
			}
			UiAnchors.Register("battlefield.add_tag", WorkbenchUi.Small(card.transform, StudioText.Get("battlefield.tags.add"), () =>
			{
				string made = draft.AddTag(board?.Built?.Layout);
				Say(StudioText.Get("battlefield.said.tag_added", ("tag", made)));
				UseTool(BattlefieldBoard.PaintTag, made);
			}, ButtonKind.Plain, 150f, 40f)).name = "Add a tag";
		}

		/// <summary>Lays the picked floor tile on every cell of the floor, one step of Undo; whether it changed.</summary>
		public bool FillFloor()
		{
			bool changed = board != null && draft.FillFloor(board.FloorCells(), floorTile);
			if (changed)
			{
				Say(StudioText.Get("battlefield.said.floor_filled", ("tile", floorTile)));
				StudioEvents.Raise("battlefield.painted", ("battlefield", draft.Id), ("tool", "fill"));
			}
			return changed;
		}

		private void ParallaxCard()
		{
			VerticalLayoutGroup card = WordsUi.Card(side, "Parallax");
			UiAnchors.Register("battlefield.parallax", card);
			WordsUi.Heading(card.transform, StudioText.Get("battlefield.section.parallax"));
			JSONNode parallax = draft.Parallax;
			bool none = parallax != null && parallax.IsString && parallax.Value == BoardScenery.NoParallax;
			bool own = parallax != null && parallax.IsObject;
			WordsUi.Note(card.transform, StudioText.Get("battlefield.parallax.text"));
			FlowLayout chips = WordsUi.Chips(card.transform, "Parallax choices");
			WordsUi.Choice(chips.transform, draft.HasBase ? StudioText.Get("battlefield.parallax.base") : StudioText.Get("battlefield.parallax.unset"), parallax == null, () =>
			{
				if (draft.SetParallax(null))
				{
					Say(StudioText.Get("battlefield.said.parallax_base"));
				}
			}).name = "Parallax as the base's";
			WordsUi.Choice(chips.transform, StudioText.Get("battlefield.parallax.none"), none, () =>
			{
				if (!none && draft.SetParallax(new JSONString(BoardScenery.NoParallax)))
				{
					Say(StudioText.Get("battlefield.said.parallax_none"));
				}
			}).name = "No parallax";
			UiAnchors.Register("battlefield.parallax.own", WordsUi.Choice(chips.transform, StudioText.Get("battlefield.parallax.own"), own, () =>
			{
				if (!own && draft.SetParallax(new JSONObject()))
				{
					Say(StudioText.Get("battlefield.said.parallax_own"));
				}
			})).name = "Parallax of its own";
			if (!own)
			{
				return;
			}
			foreach (string edge in new[] { BoardScenery.TopBack, BoardScenery.TopFront, BoardScenery.BottomBack, BoardScenery.BottomFront })
			{
				WordsUi.Note(card.transform, EdgeWords(edge)).name = "Edge " + edge;
				for (int slot = 0; slot < BoardScenery.PerEdge; slot++)
				{
					string whichEdge = edge;
					int whichSlot = slot;
					JSONNode piece = draft.EdgePiece(edge, slot);
					VerticalLayoutGroup slotColumn = Ui.Column(card.transform, 4f, null, "Edge " + edge + " " + slot);
					string picture = piece != null && piece.HasKey("picture") && piece["picture"].IsString ? piece["picture"].Value : null;
					string what = piece == null ? StudioText.Get("battlefield.parallax.empty") : picture ?? StudioText.Get("battlefield.parallax.other");
					string line = slot == 0 ? StudioText.Get("battlefield.parallax.left", ("what", what)) : StudioText.Get("battlefield.parallax.right", ("what", what));
					TextMeshProUGUI words = Ui.Text(slotColumn.transform, line, WordsUi.TextSize, false, "text", TextAlignmentOptions.MidlineLeft);
					words.richText = false;
					FlowLayout row = WordsUi.Chips(slotColumn.transform, "Edge buttons");
					WorkbenchUi.Small(row.transform, StudioText.Get("battlefield.parallax.picture"), () => FilePicker.Pick(app, MapScreen.ScenePictureUse(draft.ModRoot), path => UseEdgePicture(whichEdge, whichSlot, path)), ButtonKind.Plain, 110f, 40f).name = "Picture for " + edge + " " + slot;
					if (piece != null)
					{
						bool flipped = piece.HasKey("flip") && piece["flip"].IsBoolean && piece["flip"].AsBool;
						WordsUi.Choice(row.transform, StudioText.Get("battlefield.parallax.flip"), flipped, () =>
						{
							draft.ChangeEdge(whichEdge, whichSlot, p =>
							{
								if (flipped)
								{
									p.Remove("flip");
								}
								else
								{
									p["flip"] = true;
								}
								return true;
							});
						}).name = "Flip " + edge + " " + slot;
						WorkbenchUi.Small(row.transform, StudioText.Get("battlefield.tags.remove"), () =>
						{
							if (draft.RemoveEdge(whichEdge, whichSlot))
							{
								Say(StudioText.Get("battlefield.said.edge_removed"));
							}
						}, ButtonKind.Plain, 50f, 40f).name = "Take " + edge + " " + slot + " off";
					}
				}
			}
		}

		/// <summary>A parallax edge in words.</summary>
		public static string EdgeWords(string edge)
		{
			switch (edge)
			{
				case BoardScenery.TopBack:
					return StudioText.Get("battlefield.parallax.edge.top_back");
				case BoardScenery.TopFront:
					return StudioText.Get("battlefield.parallax.edge.top_front");
				case BoardScenery.BottomBack:
					return StudioText.Get("battlefield.parallax.edge.bottom_back");
				default:
					return StudioText.Get("battlefield.parallax.edge.bottom_front");
			}
		}

		/// <summary>Puts a picture of the modder's on a parallax edge's slot; its name, or null when the file can't be one.</summary>
		public string UseEdgePicture(string edge, int slot, string path)
		{
			AtlasArt art = ReadPicture(path);
			if (art == null)
			{
				return null;
			}
			string name = draft.SetEdgePicture(edge, slot, art, Path.GetFileName((path ?? "").TrimEnd(Path.DirectorySeparatorChar)));
			if (name != null)
			{
				Say(StudioText.Get("battlefield.said.edge", ("picture", name)));
			}
			return name;
		}

		private void SceneryCard()
		{
			VerticalLayoutGroup card = WordsUi.Card(side, "Scenery");
			UiAnchors.Register("battlefield.scenery", card);
			WordsUi.Heading(card.transform, StudioText.Get("battlefield.section.scenery"));
			List<string> ids = draft.Host.Map.PieceIds;
			WordsUi.Note(card.transform, ids.Count == 0 ? StudioText.Get("battlefield.scenery.none") : StudioText.Get("battlefield.scenery.text"));
			if (ids.Count > 0)
			{
				FlowLayout pieces = WordsUi.Chips(card.transform, "Pieces");
				foreach (string id in ids)
				{
					string picked = id;
					WordsUi.Choice(pieces.transform, id, SelectedPiece == id, () => Pick(new BattlefieldPick { kind = BattlefieldPick.Piece, name = picked })).name = "Pick " + id;
				}
			}
			List<string> groups = draft.Host.GroupNames;
			foreach (string group in groups)
			{
				string name = group;
				HorizontalLayoutGroup row = Ui.Row(card.transform, 8f, null, "Group " + group);
				row.childAlignment = TextAnchor.MiddleLeft;
				int members = draft.Host.Map.Pieces.Count(p => p.HasKey("group") && p["group"].Value == group);
				TextMeshProUGUI words = Ui.Text(row.transform, StudioText.Get("map.scenery.group_line", ("group", group), ("percent", Mathf.RoundToInt(draft.Host.GroupChance(group) * 100f).ToString(CultureInfo.InvariantCulture)), ("pieces", StudioText.Plural("map.scenery.group_pieces", members))), WordsUi.TextSize, false, "text", TextAlignmentOptions.MidlineLeft);
				words.richText = false;
				Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
				WorkbenchUi.Small(row.transform, StudioText.Get("map.scenery.group_remove"), () =>
				{
					if (draft.Host.RemoveGroup(name))
					{
						Say(StudioText.Get("map.said.group_removed", ("group", name)));
					}
				}, ButtonKind.Plain, 110f, 40f).name = "Take the group off";
			}
			WordsUi.Note(card.transform, StudioText.Get("battlefield.scenery.note"));
		}

		private string checkedKey;

		private List<string> checkedLines = new List<string>();

		/// <summary>What the game's own checks find in the battlefield now (BattlefieldDraft.Problems: ModBoards.Check), worked out again only when it changed.</summary>
		public List<string> CheckLines()
		{
			string key = draft.Text() + "|" + draft.Host.PicturesVersion;
			if (key != checkedKey)
			{
				checkedLines = draft.Problems();
				checkedKey = key;
			}
			return new List<string>(checkedLines);
		}

		private void FillChecks()
		{
			if (checks == null)
			{
				return;
			}
			Clear(checks);
			List<string> found = CheckLines();
			if (found.Count == 0)
			{
				WordsUi.Note(checks, StudioText.Get("battlefield.checks.none")).name = "No problems";
				return;
			}
			foreach (string problem in found)
			{
				HorizontalLayoutGroup row = Ui.Row(checks, 8f, null, "Error");
				row.childAlignment = TextAnchor.UpperLeft;
				Image mark = Ui.Image(row.transform, "icon_cross", StudioTheme.Current.ColorOf("error"));
				Ui.Size(mark, 18f, 18f);
				TextMeshProUGUI words = Ui.Text(row.transform, StudioText.Sentence(problem), WordsUi.TextSize, false, "text");
				words.richText = false;
				Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			}
		}
	}

	/// <summary>Picking one of the game's battlefields (its templates bundle's): a search over their names, grouped as the arena's, the emergent fights' and the story's.</summary>
	public static class GameBattlefieldPicker
	{
		/// <summary>The game's battlefields as the picker offers them.</summary>
		public static List<PickerItem> Items()
		{
			return StageBattlefield.GameBattlefields().Select(name =>
			{
				string group = name.StartsWith("combatArena", StringComparison.OrdinalIgnoreCase) ? StudioText.Get("battlefield.pick_game.arena") : name.StartsWith("combat_emergent", StringComparison.OrdinalIgnoreCase) ? StudioText.Get("battlefield.pick_game.emergent") : StudioText.Get("battlefield.pick_game.fight");
				return new PickerItem { Id = name, Name = name, Detail = group, Group = group };
			}).OrderBy(i => i.Group, StringComparer.Ordinal).ThenBy(i => i.Name, StringComparer.OrdinalIgnoreCase).ToList();
		}

		/// <summary>Opens the pick with a heading and a line of text, calling picked with the battlefield's name.</summary>
		public static CataloguePicker Show(StudioApp app, string title, string text, Action<string> picked)
		{
			CataloguePicker picker = new CataloguePicker(title, text, Items(), item => picked?.Invoke(item.Id));
			app?.ShowDialog(picker);
			return picker;
		}
	}
}
