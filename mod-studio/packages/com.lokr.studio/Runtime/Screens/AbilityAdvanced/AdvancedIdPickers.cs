using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.Legends.Model.Content;
using Lokr.Studio.Abilities;
using Lokr.Studio.Abilities.Advanced;
using Lokr.Studio.Effects;
using Lokr.Studio.Sounds;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The advanced view's pickers for a field or parameter naming one of the game's things (AdvancedFormat's NameKind), beside its typed entry: a unit (the mod's own first, then the game's, then the other loaded mods'), an ability or a modifier (the mod's, then the game's, then the other loaded mods'), an effect or a projectile (LookPicker, with the sentence's ways to make a new look from art), a sound (the sound picker, with My own file), an icon (the icon picker, with My own picture), an animation (the caster's, by name), or one of F3's (AdvancedNamePickers: a named brain, hit tags, an achievement, a summary's count, a cinematic, a C# action type, a hook); what is picked is written as the game's parser reads that field (an expression's #id, a text's id, added to a comma list). Docs: mod-studio/docs/advanced-abilities.md.</summary>
	public static class AdvancedIdPickers
	{
		/// <summary>Whether a field naming this has a picker.</summary>
		public static bool Has(NameKind kind)
		{
			switch (kind)
			{
				case NameKind.Unit:
				case NameKind.Ability:
				case NameKind.Modifier:
				case NameKind.Effect:
				case NameKind.Projectile:
				case NameKind.Sound:
				case NameKind.Icon:
				case NameKind.Animation:
					return true;
				default:
					return AdvancedNamePickers.Has(kind);
			}
		}

		/// <summary>The picker chip's words ("Pick a unit…").</summary>
		public static string Label(NameKind kind)
		{
			switch (kind)
			{
				case NameKind.Unit:
					return StudioText.Get("ability_advanced.pick.unit");
				case NameKind.Ability:
					return StudioText.Get("ability_advanced.pick.ability");
				case NameKind.Modifier:
					return StudioText.Get("ability_advanced.pick.modifier");
				case NameKind.Effect:
					return StudioText.Get("ability_advanced.pick.effect");
				case NameKind.Projectile:
					return StudioText.Get("ability_advanced.pick.projectile");
				case NameKind.Sound:
					return StudioText.Get("ability_advanced.pick.sound");
				case NameKind.Icon:
					return StudioText.Get("ability_advanced.pick.icon");
				case NameKind.Animation:
					return StudioText.Get("ability_advanced.pick.animation");
				default:
					return AdvancedNamePickers.Label(kind);
			}
		}

		/// <summary>The id a value names as its picker reads it: an expression's (or a hit tag's) #id without its #, a text's as it is; null when it names none (a formula, a %name, a comma list, nothing).</summary>
		public static string IdOf(ParamSpec spec, OrderedJson value)
		{
			string text = value != null && value.IsString ? value.Text?.Trim() : null;
			if (string.IsNullOrEmpty(text) || spec == null || spec.Kind == ParamKind.CommaList)
			{
				return null;
			}
			if (spec.Kind == ParamKind.Expression || spec.Names == NameKind.HitTag)
			{
				return text.Length > 1 && text[0] == '#' && IsId(text.Substring(1)) ? text.Substring(1) : null;
			}
			return IsId(text) ? text : null;
		}

		private static bool IsId(string text)
		{
			return text.Length > 0 && text.All(c => char.IsLetterOrDigit(c) || c == '_' || c == '-' || c == '.' || c == ' ');
		}

		/// <summary>The value written for an id picked into a field as its kind reads it: #id for an expression (how the game's abilities name a unit, a sound, a skill) and for a hit tag (AddHitTag's, as the game writes it), the id for a text, the comma list with it added once for a comma list (now: what the field holds).</summary>
		public static OrderedJson Written(ParamSpec spec, OrderedJson now, string id)
		{
			string picked = (id ?? "").Trim();
			if (spec != null && (spec.Kind == ParamKind.Expression || spec.Names == NameKind.HitTag))
			{
				return OrderedJson.String("#" + picked);
			}
			if (spec != null && spec.Kind == ParamKind.CommaList)
			{
				List<string> listed = (now != null && now.IsString ? now.Text : "").Split(',').Select(p => p.Trim()).Where(p => p.Length > 0).ToList();
				if (!listed.Contains(picked, StringComparer.Ordinal))
				{
					listed.Add(picked);
				}
				return OrderedJson.String(string.Join(",", listed));
			}
			return OrderedJson.String(picked);
		}

		private static StudioContent gameContent;

		/// <summary>The content a session's pickers list from: its own, else the game's alone (read once).</summary>
		public static StudioContent ContentOf(AdvancedSession session)
		{
			return session?.Content?.Invoke() ?? gameContent ?? (gameContent = StudioContent.Load(null));
		}

		/// <summary>The id of the mod a session's ability is in (null when it can't be read).</summary>
		public static string ModOf(AdvancedSession session)
		{
			string root = session?.Editor?.ModRoot;
			if (string.IsNullOrEmpty(root) || !File.Exists(Path.Combine(root, StudioMods.ManifestFile)))
			{
				return null;
			}
			try
			{
				return StudioMods.Read(root)?.Id;
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogWarning("STUDIO_ADVANCED the mod's id couldn't be read: " + exception.Message);
				return null;
			}
		}

		/// <summary>Where something of a content comes from, for ordering a picker: 0 the mod's own (modId), 1 the game's (no mod), 2 another loaded mod's.</summary>
		private static int Order(string mod, string modId)
		{
			return mod == null ? 1 : mod == modId ? 0 : 2;
		}

		/// <summary>The units a SpawnUnit can name, as picker rows: those with a body the game can draw (the program's stand-ins left out), the mod's own first, then the game's, then the other loaded mods', each by name with where it comes from (and its level in a line), units reading the same told apart.</summary>
		public static List<PickerItem> Units(StudioContent content, string modId)
		{
			ContentCatalogue catalogue = content.Catalogue;
			List<(int order, PickerItem item)> all = new List<(int, PickerItem)>();
			foreach (CatalogueUnit unit in catalogue.Units)
			{
				if (string.IsNullOrEmpty(unit.model) || WorkbenchPreview.IsPreview(unit.id) || unit.id == "Base" || unit.id == "Hero")
				{
					continue;
				}
				string name = catalogue.UnitName(unit) ?? EncounterWords.Readable(unit.id);
				all.Add((Order(unit.mod, modId), new PickerItem { Id = unit.id, Name = name, Detail = CataloguePicker.UnitDetail(catalogue, unit) }));
			}
			List<PickerItem> items = all.OrderBy(a => a.order).ThenBy(a => a.item.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(a => a.item.Id, StringComparer.Ordinal).Select(a => a.item).ToList();
			return CataloguePicker.TellApart(items, catalogue);
		}

		/// <summary>The abilities a field can name (a skill to trigger, a parent), as picker rows: the mod's first, then the game's, then the other loaded mods', each by name with its id and where it comes from.</summary>
		public static List<PickerItem> Abilities(StudioContent content, string modId)
		{
			ContentCatalogue catalogue = content.Catalogue;
			return CataloguePicker.Abilities(content).Select((item, i) => (item, i, order: Order(catalogue.Ability(item.Id)?.mod, modId))).OrderBy(x => x.order).ThenBy(x => x.i).Select(x => x.item).ToList();
		}

		/// <summary>The modifiers a field can name, as picker rows: the ability's own and the mod's other abilities' first, then the game's, then the other loaded mods', each by the name players read (or its id in words) with its id and where it comes from; text gives a key's words in the ability's own texts (null: none).</summary>
		public static List<PickerItem> Modifiers(StudioContent content, string modId, IEnumerable<string> own, IEnumerable<string> mods, Func<string, string> text = null)
		{
			ContentCatalogue catalogue = content.Catalogue;
			List<PickerItem> items = new List<PickerItem>();
			HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
			string modName = modId != null ? catalogue.ModName(modId) : null;
			Action<string, string> add = (id, source) =>
			{
				if (string.IsNullOrEmpty(id) || !seen.Add(id))
				{
					return;
				}
				string key = "COMBAT_MODIFIER_" + id + "_TITLE";
				string name = text?.Invoke(key) ?? catalogue.Text(key) ?? GameWords.Capitalized(CastWords.StatusWords(id));
				items.Add(new PickerItem { Id = id, Name = string.IsNullOrEmpty(name) ? id : name, Detail = StudioText.Get("ability_advanced.pick.id_from", ("id", id), ("source", source)) });
			};
			foreach (string id in own ?? Enumerable.Empty<string>())
			{
				add(id, StudioText.Get("ability_advanced.pick.this_ability"));
			}
			foreach (string id in (mods ?? Enumerable.Empty<string>()).OrderBy(i => i, StringComparer.Ordinal))
			{
				add(id, StudioText.Get("unit_picker.from_mod", ("mod", modName ?? modId ?? "")));
			}
			foreach (string id in GameAbilityUsage.Game.Modifiers.OrderBy(i => i, StringComparer.Ordinal))
			{
				add(id, StudioText.Get("ability_advanced.pick.game"));
			}
			foreach ((string id, string mod) in OtherModsModifiers(content, modId).OrderBy(m => catalogue.ModName(m.mod), StringComparer.CurrentCultureIgnoreCase).ThenBy(m => m.id, StringComparer.Ordinal))
			{
				add(id, StudioText.Get("unit_picker.from_mod", ("mod", catalogue.ModName(mod))));
			}
			return items;
		}

		/// <summary>The modifiers the other loaded mods' abilities define (their Modifiers), each with its mod's id, read from their ability files.</summary>
		public static List<(string id, string mod)> OtherModsModifiers(StudioContent content, string modId)
		{
			List<(string, string)> found = new List<(string, string)>();
			if (content?.ModsRoot == null)
			{
				return found;
			}
			using (content.Use())
			{
				foreach (ModPack mod in ContentFileSystem.Mods.Where(m => m.Loaded && !string.IsNullOrEmpty(m.Id) && m.Id != modId))
				{
					foreach (string folder in ContentPackages.ModFoldersOnDisk(ModAbilities.Folder, mod.root).Where(Directory.Exists))
					{
						foreach (string file in Directory.GetFiles(folder, "*.json", SearchOption.AllDirectories))
						{
							try
							{
								OrderedJson root = OrderedJson.Parse(File.ReadAllText(file));
								foreach (KeyValuePair<string, OrderedJson> ability in root.Members.Where(m => m.Value.IsObject))
								{
									OrderedJson table = ability.Value[AdvancedFormat.ModifiersField];
									found.AddRange((table?.Members ?? Array.Empty<KeyValuePair<string, OrderedJson>>()).Select(m => (m.Key, mod.Id)));
								}
							}
							catch (Exception exception) when (exception is FormatException || exception is IOException || exception is InvalidOperationException)
							{
								Debug.LogWarning("STUDIO_ADVANCED " + file + " couldn't be read for its modifiers: " + exception.Message);
							}
						}
					}
				}
			}
			return found;
		}

		/// <summary>The animations a field can name, as picker rows (B13's roles): those the caster's body plays once the stage has drawn it (every role the game has when not), in the roles' order (ArtAnimationRoles: Main, then More; the ability's own animations, Attack, Special attack and the casts, first), then the caster's own-named ones, portraits left out; each in everyday words with the artist's name of the caster's own art playing as it (ArtWords.AnimationOf, FlipbookChoices.ArtistNamesOf in modRoot), its name in the file under it.</summary>
		public static List<PickerItem> Animations(AbilityCaster caster, string modRoot = null)
		{
			string[] first = { "Attack", "SpecialAttack", "SpellCastA", "SpellCastB", "SpellCastC", "SpellCastD" };
			List<string> roles = first.Concat(Art.ArtAnimationRoles.All.Where(r => Array.IndexOf(first, r) < 0)).ToList();
			bool known = caster?.Animations != null;
			IEnumerable<string> plays = known ? (IEnumerable<string>)caster.Animations : roles;
			List<string> ordered = plays.Where(n => !string.IsNullOrEmpty(n) && !n.StartsWith("Portrait", StringComparison.Ordinal)).Distinct(StringComparer.Ordinal).OrderBy(n => roles.IndexOf(n) < 0 ? roles.Count : roles.IndexOf(n)).ThenBy(n => n, StringComparer.Ordinal).ToList();
			Dictionary<string, string> artists = Art.FlipbookChoices.ArtistNamesOf(modRoot, caster?.Rig);
			return ordered.Select(n => new PickerItem
			{
				Id = n,
				Name = ArtWords.AnimationOf(n, artists),
				Detail = known ? StudioText.Get("ability_advanced.pick.animation_caster", ("name", n), ("caster", caster.Name)) : StudioText.Get("ability_advanced.pick.animation_game", ("name", n)),
				Also = n + " " + (artists.TryGetValue(n, out string artist) ? artist : "")
			}).ToList();
		}

		/// <summary>What an id a field names is, in words, for the line under it ("Orc warrior · a unit of the game"), or null when the content has none of that id (or the kind has no such words).</summary>
		public static string Said(AdvancedSession session, NameKind kind, string id)
		{
			if (string.IsNullOrEmpty(id))
			{
				return null;
			}
			try
			{
				StudioContent content = ContentOf(session);
				ContentCatalogue catalogue = content.Catalogue;
				switch (kind)
				{
					case NameKind.Unit:
						CatalogueUnit unit = catalogue.Unit(id);
						return unit == null ? null : Line(catalogue.UnitName(unit) ?? EncounterWords.Readable(unit.id), CataloguePicker.UnitDetail(catalogue, unit));
					case NameKind.Ability:
						CatalogueAbility ability = catalogue.Ability(id);
						return ability == null ? null : Line(catalogue.Text(ability.nameKey) ?? WorkbenchAbilities.Readable(ability.id), ability.mod != null ? StudioText.Get("unit_picker.from_mod", ("mod", catalogue.ModName(ability.mod))) : StudioText.Get("ability_advanced.pick.game"));
					case NameKind.Modifier:
						PickerItem modifier = Modifiers(content, ModOf(session), OwnModifiers(session), session?.ModModifiers, session?.Editor != null ? (Func<string, string>)session.Editor.TextOf : null).FirstOrDefault(i => i.Id == id);
						return modifier == null ? null : Line(modifier.Name, modifier.Detail);
					case NameKind.Effect:
					case NameKind.Projectile:
						PickerItem look = LookPicker.Items(content, kind == NameKind.Projectile ? LookKind.Projectile : LookKind.Effect, false).FirstOrDefault(i => string.Equals(i.Id, id, StringComparison.OrdinalIgnoreCase));
						return look == null ? null : Line(look.Name, look.Detail);
					case NameKind.Sound:
						ModSoundGroup own = session?.Editor != null ? ModSoundGroups.Find(session.Editor.ModRoot, id) : null;
						return own != null ? StudioText.Plural("sounds.plays_own", own.Files.Count, ("name", AbilityEditor.SoundWords(own.Name))) : GameSounds.Has(id) ? StudioText.Get("sounds.plays_game", ("name", AbilityEditor.SoundWords(id))) : null;
					case NameKind.Animation:
						return Line(ArtWords.AnimationOf(id, Art.FlipbookChoices.ArtistNamesOf(session?.Editor?.ModRoot, session?.Editor?.Caster?.Rig)), session?.Editor?.Caster?.Animations != null && !session.Editor.Caster.Animations.Contains(id) ? StudioText.Get("ability_advanced.pick.animation_missing", ("caster", session.Editor.Caster.Name)) : null);
					default:
						return session != null && AdvancedNamePickers.Has(kind) ? AdvancedNamePickers.Said(session, kind, id) : null;
				}
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogWarning("STUDIO_ADVANCED what " + id + " is couldn't be said: " + exception.Message);
				return null;
			}
		}

		private static string Line(string name, string detail)
		{
			return string.IsNullOrEmpty(detail) ? name : StudioText.Get("ability_advanced.pick.said", ("name", name), ("detail", detail));
		}

		/// <summary>The ability's own modifiers (its Modifiers table's ids).</summary>
		public static List<string> OwnModifiers(AdvancedSession session)
		{
			OrderedJson table = session?.Json[AdvancedFormat.ModifiersField];
			return (table?.Members ?? Array.Empty<KeyValuePair<string, OrderedJson>>()).Select(m => m.Key).ToList();
		}

		/// <summary>The picker's chips for a field (its kind's Pick chip; a sound's My own file too) in a row under it, and, with said, the line saying what it names now; picking sets the field at path (written by its kind), None takes an optional one out.</summary>
		public static void Row(Transform box, AdvancedSession session, RectTransform layer, ParamSpec spec, JsonPath path, string what, bool said)
		{
			if (spec.Names == NameKind.HitTags)
			{
				AdvancedNamePickers.TagChips(box, session, spec, path);
			}
			FlowLayout row = SentenceView.Flow(box, "Pickers");
			row.wordGap = 6f;
			ThemedButton pick = AdvancedFields.Small(row.transform, Label(spec.Names), null, "slotNumber", 15f);
			pick.name = "Pick " + spec.Names;
			RectTransform anchor = (RectTransform)pick.transform;
			pick.onClick.AddListener(() => Open(session, layer, anchor, spec, path, what));
			if (spec.Names == NameKind.Sound)
			{
				ThemedButton own = AdvancedFields.Small(row.transform, StudioText.Get("sounds.own_file"), () => OwnSound(session, layer, spec, path, what), "text", 15f);
				own.name = "Own sound";
			}
			string id = said ? IdOf(spec, path.In(session.Json)) : null;
			if (spec.Names == NameKind.Icon && id != null)
			{
				Sprite icon = AbilityIconDialog.Load(id, session.Editor?.ModRoot, IconSetOf(path));
				if (icon != null)
				{
					Image picture = new GameObject("Icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
					picture.transform.SetParent(row.transform, false);
					picture.sprite = icon;
					picture.preserveAspect = true;
					picture.raycastTarget = false;
					Ui.Size(picture, 28f, 28f).minWidth = 28f;
				}
			}
			string words = Said(session, spec.Names, id);
			if (!string.IsNullOrEmpty(words))
			{
				TextMeshProUGUI line = Ui.Text(row.transform, words, 15f, false, "muted");
				line.richText = false;
				line.name = "Picked";
			}
		}

		/// <summary>Sets the field at a path to an id picked (written by its kind; null takes an optional field out and leaves a needed one as it is); a modifier's icon gets its order beside it when it has none (the game doesn't load a modifier's icon without it), in the same change.</summary>
		public static void Put(AdvancedSession session, ParamSpec spec, JsonPath path, string id)
		{
			if (string.IsNullOrWhiteSpace(id))
			{
				if (!spec.Required)
				{
					session.Remove(path);
				}
				return;
			}
			OrderedJson changed = AdvancedEdits.Set(session.Json, path, Written(spec, path.In(session.Json), id));
			JsonPath modifier = path.Parent;
			if (spec.Names == NameKind.Icon && path.LastKey == "Icon" && AdvancedSession.ModifierOf(path) != null && path.Depth == 3 && modifier.Key("IconPriority").In(changed) == null)
			{
				int icon = modifier.In(changed).Members.ToList().FindIndex(m => m.Key == "Icon");
				changed = AdvancedEdits.InsertMember(changed, modifier, icon + 1, "IconPriority", OrderedJson.NumberText("1"));
			}
			session.Apply(changed);
		}

		/// <summary>Opens the picker of a field's kind (anchored on its chip; a dialog for units, abilities, modifiers, sounds and icons, a popover for looks and animations), the one it names now marked; a pick sets the field.</summary>
		public static void Open(AdvancedSession session, RectTransform layer, RectTransform anchor, ParamSpec spec, JsonPath path, string what)
		{
			StudioApp app = layer != null ? layer.GetComponentInParent<StudioApp>() : null;
			string current = IdOf(spec, path.In(session.Json));
			Action<string> picked = id => Put(session, spec, path, id);
			StudioContent content = ContentOf(session);
			string modId = ModOf(session);
			switch (spec.Names)
			{
				case NameKind.Unit:
					Dialog(app, new CataloguePicker(StudioText.Get("ability_advanced.pick.unit_title"), StudioText.Get("ability_advanced.pick.unit_intro", ("what", what)), Units(content, modId), item => picked(item.Id)));
					break;
				case NameKind.Ability:
					Dialog(app, new CataloguePicker(StudioText.Get("ability_advanced.pick.ability_title"), StudioText.Get("ability_advanced.pick.ability_intro", ("what", what)), Abilities(content, modId), item => picked(item.Id)));
					break;
				case NameKind.Modifier:
					Dialog(app, new CataloguePicker(StudioText.Get("ability_advanced.pick.modifier_title"), StudioText.Get("ability_advanced.pick.modifier_intro", ("what", what)), Modifiers(content, modId, OwnModifiers(session), session.ModModifiers, session.Editor.TextOf), item => picked(item.Id)));
					break;
				case NameKind.Effect:
				case NameKind.Projectile:
					Look(session, layer, anchor, spec, current, what, picked);
					break;
				case NameKind.Sound:
					Dialog(app, new SoundPickerDialog(session.Editor.ModRoot, what, current, picked));
					break;
				case NameKind.Icon:
					Dialog(app, new AbilityIconDialog(GameIcons(content, path), current, picked, session.Editor.ModRoot, AdvancedSession.ModifierOf(path) ?? session.Editor.IdWhenSaved, IconSetOf(path)));
					break;
				case NameKind.Animation:
					AdvancedPickers.Placed(Popover.Show(layer, anchor, StudioText.Get("ability_advanced.pick.animation_title"), (pop, panel) => LookPicker.Rows(panel, Animations(session.Editor.Caster, session.Editor.ModRoot), current, item =>
					{
						pop.Close();
						picked(item.Id);
					}), LookPicker.Width));
					break;
				default:
					if (AdvancedNamePickers.Has(spec.Names))
					{
						AdvancedNamePickers.Open(session, layer, anchor, spec, path, what);
					}
					break;
			}
		}

		/// <summary>The pictures an icon field at a path names: a modifier's own Icon a status's (Asst_EncounterModifierIcons_, which the game's unit details and health bars draw), every other (the ability's, a raised message's, a modifier's IncompatibleIcon popup) a skill's.</summary>
		public static IconSet IconSetOf(JsonPath path)
		{
			return path != null && path.LastKey == "Icon" && path.Depth == 3 && AdvancedSession.ModifierOf(path) != null ? IconSet.Status : IconSet.Skill;
		}

		/// <summary>The game's icons an icon field at a path offers, in name order: a status's those the game's statuses show (their modifiers' Icon that its images draw), a modifier's IncompatibleIcon the game's refusal popups (PopupImmuneBurning, ...) before the skill icons its abilities use, every other those skill icons.</summary>
		public static List<string> GameIcons(StudioContent content, JsonPath path)
		{
			GameAbilityUsage game = GameAbilityUsage.Game;
			if (IconSetOf(path) == IconSet.Status)
			{
				return AbilityIconDialog.GameStatusIcons();
			}
			List<string> skills = (content?.Catalogue.Abilities ?? new List<CatalogueAbility>()).Where(a => a.mod == null && !string.IsNullOrEmpty(a.icon)).Select(a => a.icon).Distinct().OrderBy(i => i, StringComparer.Ordinal).ToList();
			if (path != null && path.LastKey == "IncompatibleIcon" && AdvancedSession.ModifierOf(path) != null)
			{
				return game.ValuesOf(GameAbilityUsage.ModifierKey, "IncompatibleIcon", int.MaxValue).OrderBy(i => i, StringComparer.Ordinal).Concat(skills).Distinct(StringComparer.Ordinal).ToList();
			}
			return skills;
		}

		/// <summary>Shows a picker's dialog (nothing without the program's window).</summary>
		private static void Dialog(StudioApp app, StudioPage dialog)
		{
			if (app != null)
			{
				app.ShowDialog(dialog);
			}
		}

		/// <summary>The look picker for an effect or a projectile field: the mods' and the game's of its kind, None for an optional effect (a projectile left out is the game's arrow: its field's Use the default), and the sentence's ways to make one (new from art, a particle effect, a variant; changing the mod's one named now), each going to the effects screen and back with the look made.</summary>
		private static void Look(AdvancedSession session, RectTransform layer, RectTransform anchor, ParamSpec spec, string current, string what, Action<string> picked)
		{
			LookKind kind = spec.Names == NameKind.Projectile ? LookKind.Projectile : LookKind.Effect;
			List<(string, Action)> extras = new List<(string, Action)>();
			if (session.MakeLook != null)
			{
				string modRoot = session.Editor.ModRoot;
				extras.Add((kind == LookKind.Projectile ? StudioText.Get("effects.picker.new_projectile") : StudioText.Get("effects.picker.new_effect"), () => session.MakeLook(kind, LookForm.Sprite, null, picked)));
				if (kind == LookKind.Effect)
				{
					extras.Add((StudioText.Get("effects.picker.new_particles"), () => session.MakeLook(kind, LookForm.Particles, null, picked)));
				}
				extras.Add((kind == LookKind.Projectile ? StudioText.Get("effects.picker.new_variant_projectile") : StudioText.Get("effects.picker.new_variant_effect"), () => session.MakeLook(kind, LookForm.Variant, null, picked)));
				if (!string.IsNullOrEmpty(current) && (LookFiles.Has(modRoot, current) || ParticleFiles.LoadParticles(modRoot, current) != null || ParticleFiles.LoadVariant(modRoot, current) != null))
				{
					extras.Insert(0, (StudioText.Get("effects.picker.change", ("name", LookFiles.Shown(modRoot, current))), () => session.MakeLook(kind, LookForm.Sprite, current, picked)));
				}
			}
			AdvancedPickers.Placed(LookPicker.Show(layer, anchor, what, kind, current, ContentOf(session), false, kind == LookKind.Effect && !spec.Required, false, picked, extras));
		}

		/// <summary>The mod's own sound for a sound field (its files picked in the sound file dialog), named after the ability and the action or field (the one it names now when that is the mod's own).</summary>
		private static void OwnSound(AdvancedSession session, RectTransform layer, ParamSpec spec, JsonPath path, string what)
		{
			StudioApp app = layer != null ? layer.GetComponentInParent<StudioApp>() : null;
			string current = IdOf(spec, path.In(session.Json));
			string modRoot = session.Editor.ModRoot;
			ModSoundGroup own = string.IsNullOrEmpty(current) ? null : ModSoundGroups.Find(modRoot, current);
			string action = path.Depth > 1 ? path.Parent.LastKey : null;
			string name = own?.Name ?? ModSoundGroups.OwnName(session.Editor.IdWhenSaved, AdvancedWalk.Plain(action ?? spec.Name).ToLowerInvariant());
			Dialog(app, new SoundFileDialog(modRoot, name, what, used => Put(session, spec, path, used)));
		}
	}
}
