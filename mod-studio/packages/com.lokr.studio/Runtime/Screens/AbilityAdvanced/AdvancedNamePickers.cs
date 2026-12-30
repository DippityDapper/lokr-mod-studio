using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Abilities;
using Lokr.Studio.Abilities.Advanced;
using Lokr.Studio.Ai;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>F3's pickers beside the advanced view's typed names (AdvancedIdPickers opens them; typing stays): one of the ability's named brains for BrainId (with + Add a named brain), a hit's tags (the game's 18 in words, each taken off with a click, + Add a tag) and one tag (the mod's own, then the game's), the game's achievements and adventure summaries' counts in the game's words, the encounters' cinematics, the game's C# action types for CallFunction and the C# hooks, a point on the target a shot flies to (the four every body has, then the caster's own); and, in the formula help and a position's names, the points of the caster's body (unitPosition(%SOURCE, #CastPoint)) with the usual ones on the target, and an animation's moments by name (PlayActivityAnimation's Events) from the caster's body. Docs: mod-studio/docs/advanced-abilities.md.</summary>
	public static class AdvancedNamePickers
	{
		/// <summary>The parameters holding a place (a hex or a point), whose names list the bodies' points.</summary>
		public static readonly HashSet<string> PlaceParams = new HashSet<string>(StringComparer.Ordinal) { "SourcePos", "TargetPos", "Position", "Center", "Origin", "End", "From", "To", "LookAt", "Hexa", "Hex" };

		/// <summary>Whether a field naming this has one of F3's pickers.</summary>
		public static bool Has(NameKind kind)
		{
			switch (kind)
			{
				case NameKind.Brain:
				case NameKind.HitTags:
				case NameKind.HitTag:
				case NameKind.Achievement:
				case NameKind.Summary:
				case NameKind.Cinematic:
				case NameKind.Function:
				case NameKind.Hook:
				case NameKind.Point:
					return true;
				default:
					return false;
			}
		}

		/// <summary>The picker chip's words ("Pick a brain…"), or null for a kind it hasn't.</summary>
		public static string Label(NameKind kind)
		{
			switch (kind)
			{
				case NameKind.Brain:
					return StudioText.Get("ability_advanced.pick.brain");
				case NameKind.HitTags:
					return StudioText.Get("ability_advanced.pick.add_tag");
				case NameKind.HitTag:
					return StudioText.Get("ability_advanced.pick.tag");
				case NameKind.Achievement:
					return StudioText.Get("ability_advanced.pick.achievement");
				case NameKind.Summary:
					return StudioText.Get("ability_advanced.pick.summary");
				case NameKind.Cinematic:
					return StudioText.Get("ability_advanced.pick.cinematic");
				case NameKind.Function:
					return StudioText.Get("ability_advanced.pick.function");
				case NameKind.Hook:
					return StudioText.Get("ability_advanced.pick.hook");
				case NameKind.Point:
					return StudioText.Get("ability_advanced.pick.point");
				default:
					return null;
			}
		}

		/// <summary>A hit's tag in words ("Magic"), else the tag itself (a mod's own).</summary>
		public static string TagWords(string tag)
		{
			switch (tag)
			{
				case "MELEE": return StudioText.Get("ability_advanced.tag.melee");
				case "TARGETED": return StudioText.Get("ability_advanced.tag.targeted");
				case "PROJECTILE": return StudioText.Get("ability_advanced.tag.projectile");
				case "MAGICAL": return StudioText.Get("ability_advanced.tag.magical");
				case "AOE": return StudioText.Get("ability_advanced.tag.aoe");
				case "MODIFIER": return StudioText.Get("ability_advanced.tag.modifier");
				case "ENVIRONMENTAL": return StudioText.Get("ability_advanced.tag.environmental");
				case "RAY": return StudioText.Get("ability_advanced.tag.ray");
				case "REFLECTED": return StudioText.Get("ability_advanced.tag.reflected");
				case "INTERNAL": return StudioText.Get("ability_advanced.tag.internal");
				case "FREEZEDAMAGE": return StudioText.Get("ability_advanced.tag.freezedamage");
				case "BURNDAMAGE": return StudioText.Get("ability_advanced.tag.burndamage");
				case "CANTBEBLOCKED": return StudioText.Get("ability_advanced.tag.cantbeblocked");
				case "CANTBEDODGED": return StudioText.Get("ability_advanced.tag.cantbedodged");
				case "CANTBESHIELDED": return StudioText.Get("ability_advanced.tag.cantbeshielded");
				case "GLARE_SUPER_RAY": return StudioText.Get("ability_advanced.tag.glare_super_ray");
				case "GLARE_TOWER_OR_CRYSTAL": return StudioText.Get("ability_advanced.tag.glare_tower_or_crystal");
				case "HEX_BLAST_FIRST_TIME": return StudioText.Get("ability_advanced.tag.hex_blast_first_time");
				default: return tag ?? "";
			}
		}

		/// <summary>The rows a kind's picker lists for a session (the ability's named brains; the tags, the mod's own first; the game's achievements, summaries' counts, cinematics, C# action types, hooks).</summary>
		public static List<PickerItem> Items(AdvancedSession session, NameKind kind)
		{
			StudioContent content = AdvancedIdPickers.ContentOf(session);
			Func<string, string> text = content != null ? (Func<string, string>)content.Catalogue.Text : null;
			switch (kind)
			{
				case NameKind.Brain:
					bool helps = AiLookup.Helps(session.Editor.Draft);
					string ability = string.IsNullOrWhiteSpace(session.Editor.Name) ? session.Editor.Draft.Id : session.Editor.Name;
					return AiNamed.Names(session.Json).Select(n =>
					{
						AiBrain brain = AiBrain.Read(session.Json[AiNamed.Field(n)]);
						int users = AiNamed.Users(session.Json, n).Count;
						string goes = brain == null ? StudioText.Get("ai.named.unreadable") : AiWords.Gist(AiSummary.Of(brain, helps), ability);
						return new PickerItem { Id = n, Name = StudioText.Get("ai.named.brain", ("brain", n)), Detail = StudioText.Get("common.two_sentences", ("first", goes), ("second", users == 0 ? StudioText.Get("ai.named.named_none") : StudioText.Plural("ai.named.named_by", users))) };
					}).ToList();
				case NameKind.HitTags:
				case NameKind.HitTag:
					List<PickerItem> tags = new List<PickerItem>();
					if (kind == NameKind.HitTag)
					{
						tags.AddRange(TypedNames.ModHitTags(session.Editor.ModRoot, session.Json).Select(t => new PickerItem { Id = t, Name = t, Detail = StudioText.Get("ability_advanced.pick.tag_own") }));
					}
					tags.AddRange(TypedNames.HitTags.Select(t => new PickerItem { Id = t, Name = TagWords(t), Detail = StudioText.Get("ability_advanced.pick.tag_game", ("tag", t)), Also = t }));
					return tags;
				case NameKind.Achievement:
					return TypedNames.AchievementNames(text).Select(Item).ToList();
				case NameKind.Summary:
					return TypedNames.SummaryNames(text).Select(Item).ToList();
				case NameKind.Cinematic:
					return TypedNames.Cinematics(session.Editor.ModRoot, AdvancedIdPickers.ModOf(session)).Select(Item).ToList();
				case NameKind.Function:
					return TypedNames.FunctionNames().Select(Item).ToList();
				case NameKind.Hook:
					List<TypedName> hooks;
					using (content?.Use())
					{
						hooks = TypedNames.Hooks(AdvancedIdPickers.ModOf(session));
					}
					return hooks.Select(Item).ToList();
				case NameKind.Point:
					return CasterBody.UsualPoints.Concat(BodyOf(session).Points).Distinct().Select(p => new PickerItem { Id = p, Name = FlipbookWords.Point(p), Detail = CasterBody.UsualPoints.Contains(p) ? StudioText.Get("ability_advanced.pick.point_every", ("point", p)) : StudioText.Get("ability_advanced.pick.point_caster", ("point", p), ("caster", session.Editor.Caster?.Name ?? StudioText.Get("ability_advanced.points.the_caster"))), Also = p }).ToList();
				default:
					return new List<PickerItem>();
			}
		}

		private static PickerItem Item(TypedName name)
		{
			return new PickerItem { Id = name.Id, Name = name.Name, Detail = name.Detail, Also = name.Id };
		}

		/// <summary>Opens a kind's picker under its chip, the one it names now marked (a popover of rows, searched by name or id); a pick sets the field; a brain's has + Add a named brain, which adds one and names it here in one change.</summary>
		public static void Open(AdvancedSession session, RectTransform layer, RectTransform anchor, ParamSpec spec, JsonPath path, string what)
		{
			string current = AdvancedIdPickers.IdOf(spec, path.In(session.Json));
			List<PickerItem> items = Items(session, spec.Names);
			string title = Title(spec.Names);
			AdvancedPickers.Placed(Popover.Show(layer, anchor, title, (pop, panel) =>
			{
				AdvancedFields.Note(panel, Intro(spec.Names, what), 15f);
				if (spec.Names == NameKind.HitTags)
				{
					List<string> on = TypedNames.TagsOf(path.In(session.Json)?.Text);
					if (on == null)
					{
						AdvancedFields.Note(panel, StudioText.Get("ability_advanced.pick.tags_formula"), 15f, "text");
						return;
					}
					items = items.Where(i => !on.Contains(i.Id)).ToList();
				}
				if (items.Count > 0)
				{
					LookPicker.Rows(panel, items, current, item =>
					{
						pop.Close();
						Pick(session, spec, path, item.Id);
					});
				}
				else
				{
					AdvancedFields.Note(panel, StudioText.Get("ability_advanced.pick.brain_none"), 15f, "text");
				}
				if (spec.Names == NameKind.Brain)
				{
					ThemedButton add = AdvancedFields.Small(panel, StudioText.Get("ai.named.add"), () =>
					{
						pop.Close();
						AddAndName(session, path);
					}, "slotNumber", 16f);
					add.name = "Add a named brain";
				}
			}, LookPicker.Width + 80f));
		}

		/// <summary>Sets a field to a name picked: a tag added to a hit's tags (stringList; tags written as a formula are left to typing), any other written by its kind (AdvancedIdPickers.Put).</summary>
		public static void Pick(AdvancedSession session, ParamSpec spec, JsonPath path, string id)
		{
			if (spec.Names == NameKind.HitTags)
			{
				string now = path.In(session.Json)?.Text;
				List<string> tags = TypedNames.TagsOf(now);
				if (tags == null || tags.Contains(id))
				{
					return;
				}
				session.Set(path, OrderedJson.String(TypedNames.Toggled(now, id)));
				return;
			}
			AdvancedIdPickers.Put(session, spec, path, id);
		}

		/// <summary>+ Add a named brain from a BrainId's picker: a brain of the ability's own (the next free Custom) added and named at the path, in one change; returns its name.</summary>
		public static string AddAndName(AdvancedSession session, JsonPath path)
		{
			string name = AiNamed.NewName(session.Json);
			OrderedJson changed = AiNamed.Added(session.Json, name, AiNamed.Starting());
			session.Apply(AdvancedEdits.Set(changed, path, OrderedJson.String("#" + name)));
			return name;
		}

		/// <summary>A hit's tags as chips under its field (each in words, taken out with a click: the last taken out leaves the field out, the game's default of none), when they are a plain list; a line saying to type them for a formula.</summary>
		public static void TagChips(Transform box, AdvancedSession session, ParamSpec spec, JsonPath path)
		{
			string now = path.In(session.Json)?.Text;
			List<string> tags = TypedNames.TagsOf(now);
			if (tags == null)
			{
				AdvancedFields.Note(box, StudioText.Get("ability_advanced.pick.tags_formula"), 15f);
				return;
			}
			if (tags.Count == 0)
			{
				return;
			}
			FlowLayout chips = AdvancedFields.Chips(box, tags.Select(t => (StudioText.Get("ability_advanced.pick.tag_off", ("tag", TagWords(t))), true, (Action)(() => TakeOff(session, spec, path, t)))), 15f);
			chips.name = "Tags";
		}

		/// <summary>Takes a tag off a hit's tags (the last one: the field left out when it may be, else an empty list).</summary>
		public static void TakeOff(AdvancedSession session, ParamSpec spec, JsonPath path, string tag)
		{
			string next = TypedNames.Toggled(path.In(session.Json)?.Text, tag);
			if (next.Length == 0)
			{
				if (spec.Required)
				{
					session.Set(path, OrderedJson.String("stringList()"));
				}
				else
				{
					session.Remove(path);
				}
				return;
			}
			session.Set(path, OrderedJson.String(next));
		}

		/// <summary>What an id a field names is, in words, for the line under it, or null; a brain the ability hasn't is said as missing.</summary>
		public static string Said(AdvancedSession session, NameKind kind, string id)
		{
			if (kind == NameKind.Brain)
			{
				if (!AiNamed.Has(session.Json, id))
				{
					return StudioText.Get("ability_advanced.pick.brain_missing", ("brain", id));
				}
			}
			if (kind == NameKind.HitTags)
			{
				return null;
			}
			PickerItem found = Items(session, kind).FirstOrDefault(i => i.Id == id);
			return found == null ? null : string.IsNullOrEmpty(found.Detail) ? found.Name : StudioText.Get("ability_advanced.pick.said", ("name", found.Name), ("detail", found.Detail));
		}

		private static string Title(NameKind kind)
		{
			switch (kind)
			{
				case NameKind.Brain:
					return StudioText.Get("ability_advanced.pick.brain_title");
				case NameKind.HitTags:
				case NameKind.HitTag:
					return StudioText.Get("ability_advanced.pick.tag_title");
				case NameKind.Achievement:
					return StudioText.Get("ability_advanced.pick.achievement_title");
				case NameKind.Summary:
					return StudioText.Get("ability_advanced.pick.summary_title");
				case NameKind.Cinematic:
					return StudioText.Get("ability_advanced.pick.cinematic_title");
				case NameKind.Function:
					return StudioText.Get("ability_advanced.pick.function_title");
				case NameKind.Point:
					return StudioText.Get("ability_advanced.pick.point_title");
				default:
					return StudioText.Get("ability_advanced.pick.hook_title");
			}
		}

		private static string Intro(NameKind kind, string what)
		{
			switch (kind)
			{
				case NameKind.Brain:
					return StudioText.Get("ability_advanced.pick.brain_intro", ("what", what));
				case NameKind.HitTags:
					return StudioText.Get("ability_advanced.pick.tags_intro", ("add", AdvancedWords.Action("AddHitTag")));
				case NameKind.HitTag:
					return StudioText.Get("ability_advanced.pick.tag_intro");
				case NameKind.Achievement:
					return StudioText.Get("ability_advanced.pick.achievement_intro");
				case NameKind.Summary:
					return StudioText.Get("ability_advanced.pick.summary_intro");
				case NameKind.Cinematic:
					return StudioText.Get("ability_advanced.pick.cinematic_intro");
				case NameKind.Function:
					return StudioText.Get("ability_advanced.pick.function_intro");
				case NameKind.Point:
					return StudioText.Get("ability_advanced.pick.point_intro");
				default:
					return StudioText.Get("ability_advanced.pick.hook_intro");
			}
		}

		/// <summary>The caster's body of a session (its points and moments), from its content and mod.</summary>
		public static CasterBody BodyOf(AdvancedSession session)
		{
			return CasterBody.Of(AdvancedIdPickers.ContentOf(session), session?.Editor?.Caster?.UnitId, session?.Editor?.ModRoot);
		}

		/// <summary>The points a formula can name, as (what is put in, what it is in words): each point of the caster's body (unitPosition(%SOURCE, #CastPoint)), then the usual ones on the target, every body's.</summary>
		public static List<(string text, string note)> Points(AdvancedSession session)
		{
			List<(string, string)> points = new List<(string, string)>();
			string caster = session?.Editor?.Caster?.Name ?? StudioText.Get("ability_advanced.points.the_caster");
			foreach (string point in BodyOf(session).Points)
			{
				points.Add(("unitPosition(%SOURCE, #" + point + ")", StudioText.Get("ability_advanced.points.caster", ("point", FlipbookWords.Point(point)), ("caster", caster))));
			}
			foreach (string point in CasterBody.UsualPoints)
			{
				points.Add(("unitPosition(%TARGET, #" + point + ")", StudioText.Get("ability_advanced.points.target", ("point", FlipbookWords.Point(point)))));
			}
			return points;
		}

		/// <summary>The "Pick a moment…" chip beside an animation's events (PlayActivityAnimation's Events): the moments the caster's body fires on the animation the action plays (its Animation; the usual ones when not known), those it waits for already left out, each in words; a pick adds it with no actions yet, picked in the tree.</summary>
		public static void MomentChip(Transform row, AdvancedSession session, RectTransform layer, JsonPath path)
		{
			ThemedButton pick = AdvancedFields.Small(row, StudioText.Get("ability_advanced.pick.moment"), null, "slotNumber", 15f);
			pick.name = "Pick a moment";
			RectTransform anchor = (RectTransform)pick.transform;
			pick.onClick.AddListener(() =>
			{
				List<PickerItem> items = Moments(session, path);
				AdvancedPickers.Placed(Popover.Show(layer, anchor, StudioText.Get("ability_advanced.pick.moment_title"), (pop, panel) =>
				{
					AdvancedFields.Note(panel, StudioText.Get("ability_advanced.pick.moment_intro", ("caster", session.Editor.Caster?.Name ?? StudioText.Get("ability_advanced.points.the_caster"))), 15f);
					if (items.Count == 0)
					{
						AdvancedFields.Note(panel, StudioText.Get("ability_advanced.pick.moment_none"), 15f, "text");
						return;
					}
					LookPicker.Rows(panel, items, null, item =>
					{
						pop.Close();
						AddMoment(session, path, item.Id);
					});
				}, LookPicker.Width + 40f));
			});
		}

		/// <summary>The moments an animation's events can wait for (PlayActivityAnimation's Events at path): the caster's body's on the animation its action plays, those there already left out, each in words with its name.</summary>
		public static List<PickerItem> Moments(AdvancedSession session, JsonPath path)
		{
			OrderedJson events = path.In(session.Json);
			string animation = path.Parent.Key("Animation").In(session.Json)?.Text;
			CasterBody body = BodyOf(session);
			return body.MomentsOf(animation).Where(m => events == null || events[m] == null).Select(m => new PickerItem
			{
				Id = m,
				Name = FlipbookWords.Event(m),
				Detail = FlipbookWords.EventMeaning(m) is string means ? StudioText.Get("ability_advanced.pick.said", ("name", means), ("detail", m)) : m,
				Also = m
			}).ToList();
		}

		/// <summary>Adds a moment an animation's events wait for (no actions yet) and picks it.</summary>
		public static void AddMoment(AdvancedSession session, JsonPath path, string moment)
		{
			if (string.IsNullOrWhiteSpace(moment) || path.In(session.Json)?[moment.Trim()] != null)
			{
				return;
			}
			session.Apply(AdvancedEdits.Set(session.Json, path.Key(moment.Trim()), OrderedJson.Array()), OutlineKind.Handler, path.Key(moment.Trim()));
		}
	}
}
