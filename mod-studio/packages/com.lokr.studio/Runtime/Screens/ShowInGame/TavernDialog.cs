using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>Meet it in a tavern (B10, parity.md "Try it in a tavern"; the Game drop-down's More, and a hero's card on the mod page): a hero picked from the roster's (the mods' and the game's; the one asked for first), then Meet it: the running game, on a test profile (the throwaway one used first when it plays the player's own; a test fight left first), starts a new run of the forest whose first node is its tavern with the hero drawn first among the recruits (the link's tavern request: a hero without a recruit offer gets one for the test, at no cost); what the game answered said under it. Close goes back.</summary>
	public sealed class TavernDialog : StudioPage
	{
		/// <summary>The height of the heroes' list, in canvas units.</summary>
		public const float ListHeight = 330f;

		private string hero;

		private string said;

		private bool problem;

		private bool asking;

		/// <summary>The dialog with a hero picked first (its roster id; null: none yet).</summary>
		public TavernDialog(string hero = null)
		{
			this.hero = hero;
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("tavern.title");

		/// <summary>The hero picked (its roster id), or null.</summary>
		public string Hero => hero;

		/// <summary>What the dialog says under Meet it (the game's answer, or why not), or null.</summary>
		public string Said => said;

		/// <summary>The hero open in the program, to meet first: the workbench's character when it is a hero (its roster id), else null.</summary>
		public static string HeroOpen(StudioApp app)
		{
			if (app?.Page is WorkbenchPage page && page.Session != null)
			{
				ShowCharacter character = ShowInGame.Of(page.Session);
				return character.Hero ? character.HeroId : null;
			}
			return null;
		}

		/// <summary>Opens the dialog over the program's page, a hero picked first when given.</summary>
		public static void Open(StudioApp app, string hero = null)
		{
			app.ShowDialog(new TavernDialog(hero));
		}

		/// <summary>Lays out the title, what it does, the heroes' list, Meet it and Close, and what the game said.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			Ui.Text(panel, Title, 32f, true);
			Ui.Text(panel, StudioText.Get("tavern.intro"), Ui.BodySize - 2f, false, "muted");
			List<PickerItem> heroes = RunChoices.For(StudioSettings.ModsFolder).Heroes;
			if (hero != null && heroes.All(h => h.Id != hero))
			{
				heroes = new[] { new PickerItem { Id = hero, Name = GameNames.HeroById(hero) ?? hero, Detail = hero, Also = hero } }.Concat(heroes).ToList();
			}
			else if (hero != null)
			{
				heroes = heroes.OrderBy(h => h.Id == hero ? 0 : 1).ToList();
			}
			SearchList list = SearchList.Build(panel, StudioText.Get("tavern.search"), heroes, ListHeight, null, picked =>
			{
				hero = picked.Id;
				said = null;
				app.ShowDialog(this);
			}, hero);
			UiAnchors.Register("tavern.heroes", list.Field);
			string why = Why(app.Link);
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f, null, "Buttons");
			TextMeshProUGUI note = Ui.Text(buttons.transform, why != null ? StudioText.Sentence(why) : StudioText.Get("tavern.will", ("hero", Name(hero))), Ui.BodySize - 4f, false, why != null ? "error" : "muted", TextAlignmentOptions.MidlineLeft);
			LayoutElement noteSize = Ui.Size(note, flexibleWidth: 1f);
			noteSize.minWidth = 0f;
			ThemedButton meet = Ui.Button(buttons.transform, StudioText.Get("tavern.meet"), () => Meet(app), ButtonKind.Go, 170f);
			meet.name = "Meet it";
			meet.interactable = why == null && !asking;
			UiAnchors.Register("tavern.meet", meet);
			Ui.Button(buttons.transform, StudioText.Get("common.close"), app.CloseDialog, ButtonKind.Plain, 140f);
			if (!string.IsNullOrEmpty(said))
			{
				Ui.Text(panel, said, Ui.BodySize - 2f, true, problem ? "error" : "text").name = "Tavern answer";
			}
		}

		/// <summary>Why Meet it can't be used now (no game connected, no hero picked), or null.</summary>
		public string Why(GameLink link)
		{
			if (link == null || !link.Connected)
			{
				return StudioText.Get("tavern.why.no_game");
			}
			if (string.IsNullOrEmpty(hero))
			{
				return StudioText.Get("tavern.why.no_hero");
			}
			return null;
		}

		/// <summary>Meet it: a test fight left first, the throwaway test profile used when the game plays the player's own, then the tavern asked for; what the game answered said.</summary>
		public void Meet(StudioApp app)
		{
			GameLink link = app.Link;
			string why = Why(link);
			if (why != null)
			{
				Say(app, why, true);
				return;
			}
			asking = true;
			Say(app, StudioText.Get("tavern.asking", ("hero", Name(hero))), false);
			Action ask = () => Ask(app, link);
			if (link.InTestFight)
			{
				link.LeavingFirst(() => OnTestProfile(app, link, ask), refused => Done(app, refused.Why, true));
				return;
			}
			OnTestProfile(app, link, ask);
		}

		private void OnTestProfile(StudioApp app, GameLink link, Action then)
		{
			ProfileContext profile = link.Context?.Profile;
			if (profile == null || profile.Kind == null || profile.Kind == ProfileContext.GameKind)
			{
				link.UseThrowawayProfile(reply =>
				{
					if (!reply.Ok)
					{
						Done(app, reply.Why, true);
						return;
					}
					then();
				});
				return;
			}
			then();
		}

		private void Ask(StudioApp app, GameLink link)
		{
			string asked = hero;
			link.Tavern(asked, null, null, reply =>
			{
				if (!reply.Ok)
				{
					Done(app, reply.Why, true);
					return;
				}
				string words = reply["offer"].Value == "trial" ? StudioText.Get("tavern.met_trial", ("hero", Name(asked)), ("seed", reply["seed"].Value)) : StudioText.Get("tavern.met", ("hero", Name(asked)), ("seed", reply["seed"].Value));
				Done(app, words, false);
			});
		}

		private void Done(StudioApp app, string words, bool refused)
		{
			asking = false;
			Say(app, words, refused);
		}

		private void Say(StudioApp app, string words, bool refused)
		{
			said = words;
			problem = refused;
			if (app != null && app.Dialog == this)
			{
				app.ShowDialog(this);
			}
		}

		private static string Name(string hero)
		{
			return string.IsNullOrEmpty(hero) ? "" : GameNames.HeroById(hero) ?? hero;
		}
	}
}
