using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.IronJSON;

namespace Lokr.Studio
{
	/// <summary>What Show in the game does for a thing a mod adds (HookShow.For): nothing (Can false, Note why: no game, or where to go in the game), already there (Here: the game shows the screen it is on), or a request opening the screen it is on (Do).</summary>
	public sealed class HookShowOffer
	{
		/// <summary>Whether Show in the game can do anything now.</summary>
		public bool Can;

		/// <summary>Whether the game already shows the screen the thing is on (nothing to ask).</summary>
		public bool Here;

		/// <summary>What it does, or why it can't, in words.</summary>
		public string Note;

		/// <summary>The request opening the screen (link, then the answer's words and whether they say a refusal), or null.</summary>
		public Action<GameLink, Action<string, bool>> Do;
	}

	/// <summary>Show in the game for the Hooks page (B10, docs/link.md): each thing a mod adds opened where the game shows it, through the link: a setting on the options window's Mods tab at the mod (show options, mods); a pause menu button in the pause menu where the game is (show options) when it shows there; the title screen's, the atlas's and the map's buttons and HUD lines on their screen (already there, or on a test profile goto title or atlas; else where to go); an ability's tooltip line in a fight on the unit details of a unit that has one of its abilities (show unitDetails), a unit's on a unit of one of its units; a hero panel on the atlas on the roster at its first hero (show rosterHero); E5: a panel dropped down (show panel; the mod's sections in the developer menu by their title searched), a command on the panel holding a row of it (its words searched), a key's panel or its command's. Needs a game connected; a game of an older protocol says so (oldGame).</summary>
	public static class HookShow
	{
		/// <summary>What Show in the game offers for an entry where the game is now.</summary>
		public static HookShowOffer For(HookEntry entry, string modId, GameLink link)
		{
			return For(entry, modId, link, null);
		}

		/// <summary>What Show in the game offers for an entry where the game is now, the mod's files given to find the panel row of a command (else none is found).</summary>
		public static HookShowOffer For(HookEntry entry, string modId, GameLink link, HookFiles files)
		{
			if (link == null || !link.Connected)
			{
				return new HookShowOffer { Note = StudioText.Get("hooks.show.no_game") };
			}
			GameContext context = link.Context ?? GameContext.None;
			string place = context.Place ?? link.State.Place ?? "";
			if (place == GameState.Busy || place.Length == 0)
			{
				return new HookShowOffer { Note = StudioText.Get("hooks.show.busy") };
			}
			bool test = context.Profile != null && context.Profile.Kind != null && context.Profile.Kind != ProfileContext.GameKind;
			switch (entry.Kind)
			{
				case HookKinds.Setting:
					return Options(place, true, modId);
				case HookKinds.Button:
				{
					string at = entry.Text("place");
					if (at == "pause")
					{
						List<string> where = entry.Words("where");
						if (where.Count > 0 && !where.Contains(place))
						{
							return new HookShowOffer { Note = StudioText.Get("hooks.show.pause_elsewhere", ("where", PlaceList(where)), ("place", PlaceWords(place))) };
						}
						return Options(place, false, null);
					}
					return Screen(at == "mainMenu" ? GameState.Title : at == "atlasBar" ? GameState.Atlas : GameState.Map, place, test);
				}
				case HookKinds.Indicator:
				{
					string at = entry.Text("place");
					if (at == "overlay")
					{
						return new HookShowOffer { Can = true, Here = true, Note = StudioText.Get("hooks.show.overlay") };
					}
					return Screen(at, place, test);
				}
				case HookKinds.Tooltip:
					return Tooltip(entry, context, place);
				case HookKinds.HeroPanel:
				{
					if (place != GameState.Atlas)
					{
						return new HookShowOffer { Note = StudioText.Get("hooks.show.panel_atlas", ("place", PlaceWords(place))) };
					}
					string hero = entry.Words("heroes").FirstOrDefault();
					if (hero == null)
					{
						return new HookShowOffer { Can = true, Here = true, Note = StudioText.Get("hooks.show.panel_any") };
					}
					return new HookShowOffer { Can = true, Note = StudioText.Get("hooks.show.panel", ("hero", GameNames.HeroById(hero) ?? hero)), Do = (l, said) => l.Show(ShowWhat.RosterHero, hero, answer => said(answer.Ok ? StudioText.Get("hooks.show.done") : answer.Reply?.Why ?? "", !answer.Ok)) };
				}
				case HookKinds.Panel:
					return entry.IntoPanel ? Panel(entry.Text("panel"), HookFiles.Children(entry.Json["sections"]).Select(s => s["title"].Value).FirstOrDefault(t => t.Length > 0), StudioText.Get("hooks.show.section", ("panel", HooksPage.PanelWords(entry.Text("panel"))))) : Panel(entry.GameId(modId), null, StudioText.Get("hooks.show.own_panel"));
				case HookKinds.Command:
					return CommandRow(entry.GameId(modId), modId, files);
				case HookKinds.Key:
				{
					string panel = entry.Text("panel");
					if (panel.Length > 0)
					{
						string id = panel.Contains(".") ? panel : modId + "." + panel;
						return Panel(id, null, StudioText.Get("hooks.show.key_panel", ("panel", HooksPage.PanelWords(id))));
					}
					string command = entry.Text("command");
					return CommandRow(command.Contains(".") ? command : modId + "." + command, modId, files);
				}
				default:
					return new HookShowOffer { Note = StudioText.Get("hooks.show.unknown") };
			}
		}

		/// <summary>A panel dropped down in the game (show panel), its search filled when given.</summary>
		private static HookShowOffer Panel(string panel, string search, string note)
		{
			return new HookShowOffer
			{
				Can = true,
				Note = note,
				Do = (link, said) => link.ShowPanel(panel, search, reply => said(reply.Ok ? StudioText.Get("hooks.show.panel_done", ("rows", StudioText.List(HookFiles.Children(reply["rows"]).Select(r => r.Value).Take(6)))) : reply.Why, !reply.Ok))
			};
		}

		/// <summary>A command shown on the panel holding the first row of it among the mod's panels (its words searched there), or why not: none of the mod's panels has a row of it.</summary>
		private static HookShowOffer CommandRow(string command, string modId, HookFiles files)
		{
			foreach (HookEntry panel in files?.Entries.Where(e => e.Kind == HookKinds.Panel) ?? Enumerable.Empty<HookEntry>())
			{
				foreach (JSONNode row in HookFiles.Children(panel.Json["sections"]).SelectMany(s => HookFiles.Children(s["rows"])))
				{
					string named = row["command"].Value;
					if ((named.Contains(".") ? named : modId + "." + named) != command)
					{
						continue;
					}
					string id = panel.IntoPanel ? panel.Text("panel") : panel.GameId(modId);
					string words = row["text"].Value.Length > 0 ? row["text"].Value : files.Entries.FirstOrDefault(e => e.Kind == HookKinds.Command && e.GameId(modId) == command)?.Text("text") ?? "";
					return Panel(id, words, StudioText.Get("hooks.show.command", ("panel", HooksPage.PanelWords(id))));
				}
			}
			return new HookShowOffer { Note = StudioText.Get("hooks.show.command_no_row") };
		}

		private static HookShowOffer Options(string place, bool mods, string modId)
		{
			if (place != GameState.Title && place != GameState.Atlas && place != GameState.Map && place != GameState.Fight)
			{
				return new HookShowOffer { Note = StudioText.Get("hooks.show.no_options", ("place", PlaceWords(place))) };
			}
			return new HookShowOffer
			{
				Can = true,
				Note = mods ? StudioText.Get("hooks.show.mods_tab") : StudioText.Get("hooks.show.pause_menu", ("place", PlaceWords(place))),
				Do = (link, said) => link.ShowOptions(mods, modId, reply => said(reply.Ok ? StudioText.Get("hooks.show.done") : reply.Why, !reply.Ok))
			};
		}

		private static HookShowOffer Screen(string wanted, string place, bool test)
		{
			if (place == wanted)
			{
				return new HookShowOffer { Can = true, Here = true, Note = StudioText.Get("hooks.show.here", ("place", PlaceWords(wanted))) };
			}
			if (test && (wanted == GameState.Title || wanted == GameState.Atlas) && place != GameState.Fight && place != GameState.AfterFight)
			{
				return new HookShowOffer
				{
					Can = true,
					Note = StudioText.Get("hooks.show.go", ("place", PlaceWords(wanted))),
					Do = (link, said) => (wanted == GameState.Title ? (Func<Action<GameReply>, int>)link.GoToTitle : link.GoToAtlas)(reply => said(reply.Ok ? StudioText.Get("hooks.show.done") : reply.Why, !reply.Ok))
				};
			}
			return new HookShowOffer { Note = StudioText.Get("hooks.show.go_yourself", ("place", PlaceWords(wanted)), ("now", PlaceWords(place))) };
		}

		private static HookShowOffer Tooltip(HookEntry entry, GameContext context, string place)
		{
			bool units = entry.Text("on") == "unit";
			List<string> ids = entry.Words(units ? "units" : "abilities");
			FightContext fight = context.Fight;
			if (place != GameState.Fight || fight == null)
			{
				return new HookShowOffer { Note = units ? StudioText.Get("hooks.show.tooltip_unit_fight") : StudioText.Get("hooks.show.tooltip_ability_fight") };
			}
			FightUnit unit = fight.Units.OrderBy(u => u.Side == FightSides.Player ? 0 : 1).FirstOrDefault(u => !u.Dead && (ids.Count == 0 || (units ? ids.Contains(u.Def) : u.Skills.Any(s => ids.Contains(s.Ability)))));
			if (unit == null)
			{
				return new HookShowOffer { Note = units ? StudioText.Get("hooks.show.tooltip_no_unit") : StudioText.Get("hooks.show.tooltip_no_ability") };
			}
			string name = GameWords.UnitName(context, unit.Unit);
			return new HookShowOffer
			{
				Can = true,
				Note = StudioText.Get("hooks.show.tooltip", ("unit", name)),
				Do = (link, said) => link.Show(ShowWhat.UnitDetails, unit.Unit, answer => said(answer.Ok ? StudioText.Get("hooks.show.done") : answer.Reply?.Why ?? "", !answer.Ok), name)
			};
		}

		/// <summary>A place of the game in words (the title screen, the atlas, the map, a fight, ...).</summary>
		public static string PlaceWords(string place)
		{
			switch (place)
			{
				case GameState.Title:
					return StudioText.Get("hooks.place.title");
				case GameState.Atlas:
					return StudioText.Get("hooks.place.atlas");
				case GameState.Map:
					return StudioText.Get("hooks.place.map");
				case GameState.Fight:
					return StudioText.Get("hooks.place.fight");
				case "overlay":
					return StudioText.Get("hooks.place.overlay");
				default:
					return StudioText.Get("hooks.place.elsewhere");
			}
		}

		private static string PlaceList(IEnumerable<string> places)
		{
			return StudioText.List(places.Select(PlaceWords));
		}
	}
}
