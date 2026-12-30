using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Lokr.Studio.Characters;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The hero section's words (StudioText, keys under hero.): the places a hero is shown and what each is made from, the languages a mod's text is written in, how often a recruit is met and where, and the game's recruit quests.</summary>
	public static class HeroWords
	{
		/// <summary>The languages the game reads a mod's text in (strings/&lt;code&gt;.json), English first.</summary>
		public static readonly string[] GameLanguages = { "en", "en-gb", "de", "es", "fr", "fr-ca", "it", "nl", "pt", "ru", "tr", "ja", "ko", "zh-hans", "zh-hant", "ar" };

		/// <summary>The game's quests that meet the roster's recruits (quest-json.md, "Recruits from the hero roster"), each with the words for it.</summary>
		public static readonly string[] RecruitQuests = { "TavernNew", "SilveroakTavern", "WastelandTavern", "SecondWind", "SecondWind2", "SecondWind3", "LonesomeCamperEmergent", "HornItemEphemeral", "GreaterHornItemEphemeral" };

		/// <summary>A place's short name, as its card says it.</summary>
		public static string Place(PortraitPlace place)
		{
			switch (place)
			{
				case PortraitPlace.Mini: return StudioText.Get("hero.place.mini");
				case PortraitPlace.Big: return StudioText.Get("hero.place.big");
				case PortraitPlace.Banner: return StudioText.Get("hero.place.banner");
				case PortraitPlace.Map: return StudioText.Get("hero.place.map");
				case PortraitPlace.Initiative: return StudioText.Get("hero.place.initiative");
				case PortraitPlace.Turn: return StudioText.Get("hero.place.turn");
				case PortraitPlace.Challenge: return StudioText.Get("hero.place.challenge");
				default: return StudioText.Get("hero.place.map_figure");
			}
		}

		/// <summary>A place in a line: where the game shows it.</summary>
		public static string PlaceLong(PortraitPlace place)
		{
			switch (place)
			{
				case PortraitPlace.Mini: return StudioText.Get("hero.place_long.mini");
				case PortraitPlace.Big: return StudioText.Get("hero.place_long.big");
				case PortraitPlace.Banner: return StudioText.Get("hero.place_long.banner");
				case PortraitPlace.Map: return StudioText.Get("hero.place_long.map");
				case PortraitPlace.Initiative: return StudioText.Get("hero.place_long.initiative");
				case PortraitPlace.Turn: return StudioText.Get("hero.place_long.turn");
				case PortraitPlace.Challenge: return StudioText.Get("hero.place_long.challenge");
				default: return StudioText.Get("hero.place_long.map_figure");
			}
		}

		/// <summary>A place's size in the game: its pixels, the figure's height, or that it is a pose of the body.</summary>
		public static string Size(PortraitPlace place)
		{
			(int width, int height) size = CharacterPortraits.Size(place);
			if (CharacterPortraits.Slot(place) == null)
			{
				return StudioText.Get("hero.size.pose");
			}
			return size.width <= 0 ? StudioText.Get("hero.size.figure", ("height", size.height)) : StudioText.Get("hero.size.pixels", ("width", size.width), ("height", size.height));
		}

		/// <summary>What a place's picture is made from, under its card.</summary>
		public static string Source(WorkbenchSession session, PortraitPlace place, bool placeable, bool shown, bool painting)
		{
			CharacterDraft draft = session.Draft;
			PortraitSlot? slot = CharacterPortraits.Slot(place);
			if (slot.HasValue && draft.Portraits.TryGetValue(slot.Value, out string picture))
			{
				if (!placeable)
				{
					return StudioText.Get("hero.source.own");
				}
				return shown ? StudioText.Get("hero.source.picture", ("file", Path.GetFileName(picture))) : StudioText.Get("hero.source.unreadable", ("file", Path.GetFileName(picture)));
			}
			if (slot == null && !placeable)
			{
				return StudioText.Get("hero.source.game_pose");
			}
			if (!CharacterPortraits.DrawnFromBody(place))
			{
				return StudioText.Get("hero.source.no_emblem");
			}
			if (slot.HasValue && !draft.PortraitsFromPose)
			{
				return place == PortraitPlace.Map || place == PortraitPlace.Challenge ? StudioText.Get("hero.source.game_pose") : place == PortraitPlace.MapFigure ? StudioText.Get("hero.source.token") : StudioText.Get("hero.source.empty");
			}
			if (!painting)
			{
				return StudioText.Get("hero.source.when_drawn");
			}
			return shown ? StudioText.Get("hero.source.body") : StudioText.Get("hero.source.no_body");
		}

		/// <summary>How the picked place is used: dragged and zoomed, or why it can't be.</summary>
		public static string How(WorkbenchSession session, PortraitPlace place, bool placeable)
		{
			PortraitSlot? slot = CharacterPortraits.Slot(place);
			if (place == PortraitPlace.MapFigure)
			{
				return StudioText.Get("hero.how.figure");
			}
			if (slot == null)
			{
				return placeable ? StudioText.Get("hero.how.pose") : StudioText.Get("hero.how.game_pose");
			}
			if (!placeable)
			{
				return StudioText.Get("hero.how.own");
			}
			return session.Draft.Portraits.ContainsKey(slot.Value) ? StudioText.Get("hero.how.picture") : !CharacterPortraits.DrawnFromBody(place) ? StudioText.Get("hero.how.emblem") : StudioText.Get("hero.how.body");
		}

		/// <summary>A language's own name (the game's language codes), or its code for another.</summary>
		public static string Language(string code)
		{
			switch (CharacterFiles.Language(code))
			{
				case "en": return StudioText.Get("hero.language.en");
				case "en-gb": return StudioText.Get("hero.language.en_gb");
				case "de": return StudioText.Get("hero.language.de");
				case "es": return StudioText.Get("hero.language.es");
				case "fr": return StudioText.Get("hero.language.fr");
				case "fr-ca": return StudioText.Get("hero.language.fr_ca");
				case "it": return StudioText.Get("hero.language.it");
				case "nl": return StudioText.Get("hero.language.nl");
				case "pt": return StudioText.Get("hero.language.pt");
				case "ru": return StudioText.Get("hero.language.ru");
				case "tr": return StudioText.Get("hero.language.tr");
				case "ja": return StudioText.Get("hero.language.ja");
				case "ko": return StudioText.Get("hero.language.ko");
				case "zh-hans": return StudioText.Get("hero.language.zh_hans");
				case "zh-hant": return StudioText.Get("hero.language.zh_hant");
				case "ar": return StudioText.Get("hero.language.ar");
				default: return code;
			}
		}

		/// <summary>The game's language the program is shown in, or null when it isn't one of the game's.</summary>
		public static string ProgramLanguage()
		{
			string code = CharacterFiles.Language(StudioText.Current?.Code ?? "");
			return GameLanguages.Contains(code) ? code : null;
		}

		/// <summary>The game's heroes a tavern draws its three to talk to from (TavernNew's), each as likely as a weight of 1.</summary>
		public const int TavernHeroes = 12;

		/// <summary>The recruits a tavern draws to talk to.</summary>
		public const int TavernDraws = 3;

		/// <summary>The party's heroes the odds are said for: the game leaves a hero of the party out of the draw.</summary>
		public const int PartyHeroes = 3;

		/// <summary>How likely a recruit of a weight is among a tavern's three to talk to, from 0 to 1, as the game draws them (RecruitOffers.Draw: one at a time by weight, none put back) beside the game's heroes not in a party of three, each 1.</summary>
		public static double TavernOdds(double weight)
		{
			if (weight <= 0)
			{
				return 0;
			}
			int others = TavernHeroes - PartyHeroes;
			double missed = 1;
			for (int draw = 0; draw < TavernDraws && others - draw > 0; draw++)
			{
				missed *= (others - draw) / (others - draw + weight);
			}
			return 1 - missed;
		}

		/// <summary>How often a recruit of a weight is met in a tavern, in words: never, about 1 tavern in N, about N taverns in 10, or nearly every tavern.</summary>
		public static string Taverns(double weight)
		{
			double odds = TavernOdds(weight);
			if (odds <= 0)
			{
				return StudioText.Get("hero.recruit.taverns_never");
			}
			if (odds >= 0.95)
			{
				return StudioText.Get("hero.recruit.taverns_nearly_all");
			}
			if (odds < 0.5)
			{
				return StudioText.Get("hero.recruit.taverns_one_in", ("count", (int)Math.Round(1 / odds)));
			}
			return StudioText.Get("hero.recruit.taverns_in_ten", ("count", (int)Math.Round(odds * 10)));
		}

		/// <summary>How often a recruit is met beside the game's heroes, by its weight: in a tavern in words (Taverns), then beside the game's heroes.</summary>
		public static string Weight(double weight)
		{
			if (weight <= 0)
			{
				return StudioText.Get("hero.recruit.weight_never");
			}
			string beside = Math.Abs(weight - 1) < 1e-6 ? StudioText.Get("hero.recruit.weight_same") : weight < 1 ? StudioText.Get("hero.recruit.weight_less", ("times", Number(weight))) : StudioText.Get("hero.recruit.weight_more", ("times", Number(weight)));
			return StudioText.Get("hero.recruit.weight_words", ("taverns", Taverns(weight)), ("beside", beside));
		}

		/// <summary>The game's taverns, suggested first for where a recruit is met.</summary>
		public static readonly string[] GameTaverns = { "TavernNew", "SilveroakTavern", "WastelandTavern" };

		/// <summary>A challenge skill's name in words ("Might" for ct_might), or the tag itself when the words have none.</summary>
		public static string Skill(string tag)
		{
			switch (tag)
			{
				case "ct_might": return StudioText.Get("hero.skill.ct_might");
				case "ct_magic": return StudioText.Get("hero.skill.ct_magic");
				case "ct_athletics": return StudioText.Get("hero.skill.ct_athletics");
				case "ct_craft": return StudioText.Get("hero.skill.ct_craft");
				case "ct_survival": return StudioText.Get("hero.skill.ct_survival");
				case "ct_ranged": return StudioText.Get("hero.skill.ct_ranged");
				case "ct_social": return StudioText.Get("hero.skill.ct_social");
				case "ct_stealth": return StudioText.Get("hero.skill.ct_stealth");
				case "ct_perception": return StudioText.Get("hero.skill.ct_perception");
				case "ct_knowledge": return StudioText.Get("hero.skill.ct_knowledge");
				case "ct_wisdom": return StudioText.Get("hero.skill.ct_wisdom");
				case "ct_holy": return StudioText.Get("hero.skill.ct_holy");
				case "ct_unholy": return StudioText.Get("hero.skill.ct_unholy");
				default: return tag;
			}
		}

		/// <summary>A recruit quest's words (the game's recruit quests), else its id.</summary>
		public static string Quest(string id)
		{
			switch (id)
			{
				case "TavernNew": return StudioText.Get("hero.recruit.quest.tavern_new");
				case "SilveroakTavern": return StudioText.Get("hero.recruit.quest.silveroak_tavern");
				case "WastelandTavern": return StudioText.Get("hero.recruit.quest.wasteland_tavern");
				case "SecondWind": case "SecondWind2": case "SecondWind3": return StudioText.Get("hero.recruit.quest.second_wind", ("id", id));
				case "LonesomeCamperEmergent": return StudioText.Get("hero.recruit.quest.lonesome_camper");
				case "HornItemEphemeral": return StudioText.Get("hero.recruit.quest.horn");
				case "GreaterHornItemEphemeral": return StudioText.Get("hero.recruit.quest.greater_horn");
				default: return id;
			}
		}

		/// <summary>A number as the program writes one (up to two decimals).</summary>
		public static string Number(double value)
		{
			return Math.Round(value, 2).ToString("0.##", CultureInfo.InvariantCulture);
		}

		/// <summary>Marks a button as opening a list: a small arrow pointing down at its right end, its words kept clear of it.</summary>
		public static void Caret(ThemedButton button)
		{
			UnityEngine.UI.Image arrow = Ui.Image(button.transform, "arrow_right", StudioTheme.Current.ColorOf("muted"), "Caret");
			arrow.raycastTarget = false;
			RectTransform rect = arrow.rectTransform;
			rect.anchorMin = rect.anchorMax = new Vector2(1f, 0.5f);
			rect.pivot = new Vector2(0.5f, 0.5f);
			rect.sizeDelta = new Vector2(14f, 14f);
			rect.anchoredPosition = new Vector2(-20f, button.raise);
			rect.localRotation = Quaternion.Euler(0f, 0f, -90f);
			button.label.rectTransform.offsetMax = new Vector2(-32f, button.label.rectTransform.offsetMax.y);
			UnityEngine.UI.LayoutElement size = button.GetComponent<UnityEngine.UI.LayoutElement>();
			size.preferredWidth += 22f;
			size.minWidth = Mathf.Min(size.minWidth + 22f, size.preferredWidth);
		}

		/// <summary>A small button showing one of the theme's arrows (left or right) instead of words, named for what it does.</summary>
		public static ThemedButton Arrow(Transform parent, bool right, Action click, string name)
		{
			ThemedButton button = WorkbenchUi.Small(parent, "", click, ButtonKind.Plain, 40f, 40f);
			button.name = name;
			UnityEngine.UI.Image arrow = Ui.Image(button.transform, right ? "arrow_right" : "arrow_left", StudioTheme.Current.ColorOf("text"), "Arrow");
			arrow.raycastTarget = false;
			Ui.Stretch(arrow.rectTransform, 11f, 10f, 11f, 12f);
			return button;
		}

		/// <summary>Takes an object away, now outside Play.</summary>
		public static void Gone(UnityEngine.Object thing)
		{
			if (thing == null)
			{
				return;
			}
			if (Application.isPlaying)
			{
				UnityEngine.Object.Destroy(thing);
			}
			else
			{
				UnityEngine.Object.DestroyImmediate(thing);
			}
		}
	}
}
