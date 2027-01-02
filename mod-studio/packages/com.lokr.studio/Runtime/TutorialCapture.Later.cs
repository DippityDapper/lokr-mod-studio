using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Lokr.Studio.Abilities;
using Lokr.Studio.Abilities.Advanced;
using Lokr.Studio.Characters;
using Lokr.Studio.Scripts;
using Lokr.Studio.Sounds;
using Lokr.Studio.Texts;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Lokr.Studio
{
	/// <summary>The latest written tutorials' pictures (46, 49 to 54, 59 to 61), taken last in the same mods folder so nothing they change shows in the others: Drain life added to Fire Slash as a C# action (its name typed, compiling, a mistake on its line, the mod's C# scripts), Share this mod on Bog Raiders (its name and version, what the checks found, the zip made), the further sentence kinds (a summon, an if with an otherwise, a formula of its own, an always-on trait and its card), what the mod adds to the game's menus and settings (+ Add to the game, a title screen button, a setting formulas read, a tooltip line), its own section in the developer menu (TutorialCapture.Commands.cs: the section, its command and key, Press it and the Game panel's Commands with a stand-in game), an ability built with blocks in the flow view, Proto Marksman's languages (Writing in, its name in French, a language of the mod's own, the Languages page, its recruit offer) and a game sound replaced (after the others, so no other picture's checks name a text French lacks), the adventures tutorials' (TutorialCapture.Adventures), and last tutorial 7's recolour (TutorialCapture.Recolour). No code editor is started (ScriptEditors.Launch is replaced while they run).</summary>
	public static partial class TutorialCapture
	{
		/// <summary>The C# action tutorial 46 adds.</summary>
		public const string DrainLife = "Drain life";

		/// <summary>What tutorial 46's action does, in a line.</summary>
		public const string DrainLine = "Takes health from the unit hit and gives it to its user";

		/// <summary>The hero tutorial 52 writes in other languages (tutorial 7's, made here when that one wasn't).</summary>
		public const string MarksmanName = "Proto Marksman";

		/// <summary>The game sound tutorial 52 replaces.</summary>
		public const string GeraldHit = "krl_va_combatGerald_hit";

		/// <summary>The mods the link's captures make beside Bog Raiders (ShowInGameCapture's has a Proto Blade of its own, which the content would read in place of Bog Raiders' Proto Blade).</summary>
		public static readonly string[] LinkCaptureMods = { "show-in-game", "bog-raiders-panel" };

		/// <summary>Takes the latest tutorials' pictures, each part on its own, once the link captures' mods are taken away (LinkCaptureMods); English written and the sentence view picked again after.</summary>
		private static IEnumerator Later(StudioApp app, string folder, StudioMod raiders, string blade, string art, Action<int> failures)
		{
			foreach (string other in LinkCaptureMods)
			{
				string root = Path.Combine(Path.GetDirectoryName(raiders.Root), other);
				if (File.Exists(Path.Combine(root, "mod.json")))
				{
					Directory.Delete(root, true);
				}
			}
			Func<System.Diagnostics.ProcessStartInfo, string> launch = ScriptEditors.Launch;
			ScriptEditors.Launch = how => null;
			WritingLanguage.Set(TextLanguages.English);
			yield return Safely(CSharpPictures(app, folder, raiders, blade, failures), "your own C# action", failures);
			yield return Safely(SharePictures(app, folder, raiders, failures), "Share this mod", failures);
			yield return Safely(KindsPictures(app, folder, raiders, blade, failures), "more kinds of ability", failures);
			yield return Safely(HooksPictures(app, folder, raiders, failures), "what the mod adds to the game", failures);
			yield return Safely(DevMenuPictures(app, folder, raiders, failures), "your own section in the developer menu", failures);
			yield return Safely(FlowPictures(app, folder, raiders, blade, failures), "build with blocks", failures);
			yield return Safely(LanguagesPictures(app, folder, raiders, art, failures), "languages, a hero's words and a game sound", failures);
			WritingLanguage.Set(TextLanguages.English);
			yield return Safely(AdventurePictures(app, folder, raiders, failures), "atlases, adventures and maps", failures);
			yield return Safely(QuestPictures(app, folder, raiders, failures), "quests of your own", failures);
			yield return Safely(RecolourPictures(app, folder, raiders, failures), "recolour your own art", failures);
			yield return Safely(ContentPictures(app, folder, raiders, failures), "markers, comics, items, loot and achievements", failures);
			yield return Safely(MapStepPictures(app, folder, raiders, failures), "map steps in a quest", failures);
			yield return Safely(BattlefieldPictures(app, folder, raiders, failures), "a place to fight", failures);
			yield return Safely(FightPictures(app, folder, raiders, failures), "fights of your own and fights in quests", failures);
			ScriptEditors.Launch = launch;
			AbilitySentenceScreen.StageFolded = false;
			WritingLanguage.Set(TextLanguages.English);
			StudioSettings.AbilityView = null;
			app.CloseDialog();
			app.Show(new ModPage(StudioMods.Read(raiders.Root)));
			yield return Settle(0.3f);
		}

		/// <summary>Tutorial 46's pictures: Fire Slash in the advanced view (its stage folded away) with Add a C# action's name and line typed, Drain life added and compiling (its card and parameters), the script with a ; taken out (the card's error at its line, the script shown with it marked, scrolled into view), and the mod page's C# scripts; the script put right, then the scripts taken away and Fire Slash left unsaved, so the pictures after are as before.</summary>
		private static IEnumerator CSharpPictures(StudioApp app, string folder, StudioMod raiders, string blade, Action<int> failures)
		{
			string scripts = Path.GetDirectoryName(ScriptTemplates.FileOf(raiders.Root, "DrainLife"));
			AbilitySentenceScreen screen = AbilitySentenceScreen.Open(app, raiders.Root, "fire_slash", blade, id => { });
			yield return Until(() => screen.Editor != null && screen.Live != null, 30f);
			app.Show(screen);
			yield return Played(screen);
			screen.ShowAdvanced(true);
			screen.FoldStage(true);
			yield return Played(screen);
			CSharpActionDialog dialog = new CSharpActionDialog(screen.Advanced, JsonPath.Root.Key("OnAbilityAction"), int.MaxValue);
			app.ShowDialog(dialog);
			yield return Settle(0.2f);
			TypeIn(app, "C# action name", DrainLife);
			TypeIn(app, "C# action line", DrainLine);
			yield return Settle(0.3f);
			yield return Shot(folder, "t46-name", failures);
			dialog.Make(app, DrainLife, DrainLine, null);
			CSharpAdded added = dialog.Added;
			if (!Step(added != null && added.Result != null && added.Result.Ok, "Drain life added to Fire Slash and compiled" + (added?.Result != null ? ": " + string.Join("; ", added.Result.Messages) + added.Result.Failed : ""), failures))
			{
				app.CloseDialog();
				ForgetScripts(scripts);
				yield break;
			}
			yield return Played(screen);
			ShowAction(screen, "DrainLife");
			yield return Settle(0.5f);
			UiAnchors.Reveal(Under(app, "Script status") as RectTransform);
			yield return Settle(0.3f);
			yield return Shot(folder, "t46-compiles", failures);
			List<string> lines = File.ReadAllLines(added.File).ToList();
			int amount = lines.FindIndex(l => l.Contains("float amount ="));
			if (Step(amount >= 0 && lines[amount].TrimEnd().EndsWith(";", StringComparison.Ordinal), "the template's float amount line", failures))
			{
				string kept = lines[amount];
				lines[amount] = kept.TrimEnd().TrimEnd(';');
				File.WriteAllText(added.File, string.Join("\n", lines) + "\n");
				screen.PollScripts(true);
				yield return Played(screen);
				ScriptResult broken = ScriptCompile.Last(raiders.Root);
				Step(broken != null && !broken.Ok, "the missing ; doesn't compile: " + (broken == null ? "" : string.Join("; ", broken.Messages)), failures);
				ScriptCard.Show(added.File, true);
				ShowAction(screen, "DrainLife");
				yield return Settle(0.6f);
				UiAnchors.Reveal(Under(app, "Script code") as RectTransform);
				yield return Settle(0.3f);
				yield return Shot(folder, "t46-mistake", failures);
				ScriptCard.Show(added.File, false);
				lines[amount] = kept;
				File.WriteAllText(added.File, string.Join("\n", lines) + "\n");
				screen.PollScripts(true);
				yield return Played(screen);
			}
			app.Show(new ModPage(StudioMods.Read(raiders.Root)));
			yield return Settle(1.5f);
			ModScriptsCard card = app.GetComponentsInChildren<ModScriptsCard>().FirstOrDefault();
			Step(card != null, "the mod page's C# scripts", failures);
			ShowAtTop(card == null ? null : (RectTransform)card.transform, 8f);
			yield return Settle(0.5f);
			yield return Shot(folder, "t46-scripts", failures);
			ForgetScripts(scripts);
			AbilitySentenceScreen.StageFolded = false;
			app.Show(new ModPage(StudioMods.Read(raiders.Root)));
			yield return Settle(0.3f);
		}

		/// <summary>Takes a mod's scripts folder away and forgets what was compiled.</summary>
		private static void ForgetScripts(string scripts)
		{
			if (Directory.Exists(scripts))
			{
				Directory.Delete(scripts, true);
			}
			ScriptCompile.Forget();
			ScriptWatch.ForgetAll();
		}

		/// <summary>Picks an action by name in the screen's advanced view and lays its panel out.</summary>
		private static void ShowAction(AbilitySentenceScreen screen, string name)
		{
			OutlineNode node = screen.Advanced == null ? null : AbilityOutline.All(screen.Advanced.Outline).FirstOrDefault(n => n.Name == name);
			if (node != null)
			{
				screen.Advanced.Pick(OutlineKind.Action, node.Path);
				screen.AdvancedPanel?.Relay();
			}
		}

		/// <summary>Types into the text field of a name.</summary>
		private static void TypeIn(StudioApp app, string field, string text)
		{
			TMP_InputField box = app.GetComponentsInChildren<TMP_InputField>().FirstOrDefault(f => f.name == field);
			if (box != null)
			{
				box.text = text;
			}
		}

		/// <summary>Tutorial 49's pictures: Share this mod on Bog Raiders (at version 1.0.0, as the tutorial has it) once its checks ran (its name and version), what they found, and the zip card once the zip is made (shared anyway when only warnings are left).</summary>
		private static IEnumerator SharePictures(StudioApp app, string folder, StudioMod raiders, Action<int> failures)
		{
			ModManifestDraft manifest = ModManifestDraft.Read(raiders.Root, out string unreadable);
			string versioned = manifest == null ? unreadable : manifest.SetVersion("1.0.0") ?? manifest.Save(raiders.Root);
			Step(versioned == null, "Bog Raiders at version 1.0.0" + (versioned != null ? ": " + versioned : ""), failures);
			SharePage share = new SharePage(StudioMods.Read(raiders.Root));
			app.Show(share);
			yield return Until(() => share.Report != null && !share.Checking, 180f);
			Step(share.Report != null, "Bog Raiders' checks ran: " + share.Report?.Errors + " errors in " + share.Report?.Findings.Count + " findings: " + (share.Report == null ? "" : string.Join("; ", share.Report.Findings.Take(12))), failures);
			yield return Settle(0.8f);
			yield return Shot(folder, "t49-share", failures);
			ShowAtTop(Under(app, "Checks") as RectTransform, 8f);
			yield return Settle(0.4f);
			yield return Shot(folder, "t49-checks", failures);
			if (share.Refusal != null && share.Report != null && share.Report.Errors == 0)
			{
				share.ShareAnyway = true;
			}
			string refused = share.Refusal;
			share.Make();
			yield return Settle(0.8f);
			Step(share.Zip != null && File.Exists(share.Zip), "the zip written: " + (share.Zip ?? refused), failures);
			ShowAtTop(Under(app, "The zip") as RectTransform, 8f);
			yield return Settle(0.4f);
			yield return Shot(folder, "t49-zip", failures);
			app.Show(new ModPage(StudioMods.Read(raiders.Root)));
			yield return Settle(0.3f);
		}

		/// <summary>Tutorial 50's pictures on a new ability tried by Proto Blade: a summon, a strike with a burn then a stun if it burns, otherwise poison, its damage as a formula of its own (the amount's choices open), and an always-on trait with its card; none of them saved.</summary>
		private static IEnumerator KindsPictures(StudioApp app, string folder, StudioMod raiders, string blade, Action<int> failures)
		{
			AbilitySentenceScreen screen = AbilitySentenceScreen.Open(app, raiders.Root, null, blade, id => { });
			yield return Until(() => screen.Editor != null && screen.Live != null && app.Dialog is AbilityKindDialog, 30f);
			app.CloseDialog();
			AbilityCaster caster = screen.Editor.Caster;
			screen.UseEditor(AbilityEditor.New(raiders.Root, AbilityKind.Summon, "Bog Call", caster));
			app.Show(screen);
			yield return Played(screen);
			yield return Settle(0.5f);
			Step(screen.Editor.Draft.Kind == AbilityKind.Summon, "a summon on the ability screen", failures);
			yield return Shot(folder, "t50-summon", failures);
			screen.UseEditor(AbilityEditor.New(raiders.Root, AbilityKind.Strike, "Bog Strike", caster));
			AbilityDraft strike = screen.Editor.Draft.Clone();
			strike.Then.Add(new AbilityEffect { What = EffectKind.Status, Status = StatusKind.Burn, Turns = 2 });
			strike.Then.Add(new AbilityEffect { What = EffectKind.Status, Status = StatusKind.Stun, Turns = 1, If = new EffectCondition { Kind = ConditionKind.HasStatus, Status = StatusKind.Burn }, Otherwise = new AbilityEffect { What = EffectKind.Status, Status = StatusKind.Poison, Turns = 2 } });
			strike.Fix();
			screen.Editor.Replace(strike);
			app.Show(screen);
			yield return Played(screen);
			yield return Settle(0.5f);
			Step(screen.Editor.Draft.Then.Any(t => t.If != null && t.Otherwise != null), "an if with an otherwise", failures);
			yield return Shot(folder, "t50-if", failures);
			AbilityDraft formula = screen.Editor.Draft.Clone();
			formula.Main.Amount = AbilityAmount.Formula("stat(%CASTER, #attackDamage) * 2");
			formula.Fix();
			screen.Editor.Replace(formula);
			yield return Played(screen);
			yield return Popover(app, screen, SlotField.Amount, folder, "t50-formula", failures);
			screen.OpenPopover?.Close();
			screen.UseEditor(AbilityEditor.New(raiders.Root, AbilityKind.Passive, "Bog Hide", caster));
			AbilityDraft always = screen.Editor.Draft.Clone();
			always.Always = always.Always ?? new StatusBody();
			if (!always.Always.States.Contains("CANT_BE_KNOCKED_BACK"))
			{
				always.Always.States.Add("CANT_BE_KNOCKED_BACK");
			}
			always.Always.WhenHit = new AbilityEffect { What = EffectKind.Damage, Who = EffectWho.Caster, Amount = AbilityAmount.Flat(1), Type = Lokr.Studio.Abilities.DamageKind.True };
			always.Fix();
			screen.Editor.Replace(always);
			app.Show(screen);
			yield return Played(screen);
			yield return Settle(0.5f);
			yield return Shot(folder, "t50-always", failures);
			StatusCardDialog card = screen.OpenStatusCard(null);
			yield return Settle(0.4f);
			Step(card != null && app.Dialog == card, "the always-on trait's card", failures);
			yield return Shot(folder, "t50-always-card", failures);
			app.CloseDialog();
			app.Show(new ModPage(StudioMods.Read(raiders.Root)));
			yield return Settle(0.3f);
		}

		/// <summary>Tutorial 51's pictures: Bog Raiders' Adds to the game page with + Add to the game open, then with a title screen button (News, showing a note), a slider setting formulas read (Raid power) and a tooltip line on Fire Slash, each card in turn; ui/hooks.json taken away after.</summary>
		private static IEnumerator HooksPictures(StudioApp app, string folder, StudioMod raiders, Action<int> failures)
		{
			HooksPage page = new HooksPage(StudioMods.Read(raiders.Root));
			app.Show(page);
			yield return Settle(0.6f);
			UnityEngine.UI.Button add = app.GetComponentsInChildren<UnityEngine.UI.Button>().FirstOrDefault(b => b.name == "Add to the game");
			if (Step(add != null, "+ Add to the game", failures))
			{
				add.onClick.Invoke();
				yield return Settle(0.4f);
				yield return Shot(folder, "t51-add", failures);
			}
			HookFiles files = HookFiles.Read(raiders.Root);
			JSONObject news = files.Template(HookKinds.Button, "mainMenu");
			news["id"] = "news";
			news["text"] = "News";
			news["action"]["toast"] = "The raid season has begun!";
			string why = files.Add(news, out HookEntry _);
			JSONObject power = files.Template(HookKinds.Setting);
			power["key"] = "raidPower";
			power["type"] = "slider";
			power["text"] = "Raid power";
			power["default"] = 2;
			power["min"] = 0;
			power["max"] = 5;
			power["step"] = 1;
			why = why ?? files.Add(power, out HookEntry _);
			JSONObject tip = files.Template(HookKinds.Tooltip, null, "fire_slash");
			tip["text"] = "Hits harder in the rain";
			why = why ?? files.Add(tip, out HookEntry _);
			Step(why == null, "the button, the setting and the tooltip line written" + (why != null ? ": " + why : ""), failures);
			app.Show(new HooksPage(StudioMods.Read(raiders.Root)));
			yield return Settle(1.0f);
			foreach ((string field, string name) in new[] { (HookKinds.FieldOf(HookKinds.Button), "t51-button"), (HookKinds.FieldOf(HookKinds.Setting), "t51-setting"), (HookKinds.FieldOf(HookKinds.Tooltip), "t51-tooltip") })
			{
				ShowAtTop(Under(app, "Hook " + HookFiles.DefaultFile + " " + field + "[0]") as RectTransform, 8f);
				yield return Settle(0.4f);
				yield return Shot(folder, name, failures);
			}
			string written = Path.Combine(raiders.Root, HookFiles.DefaultFile.Replace('/', Path.DirectorySeparatorChar));
			if (File.Exists(written))
			{
				File.Delete(written);
			}
			app.Show(new ModPage(StudioMods.Read(raiders.Root)));
			yield return Settle(0.3f);
		}

		/// <summary>Tutorial 52's pictures: Proto Marksman (tutorial 7's) and its page with Writing in's languages, its name and story in French, a language of the mod's own (Ukrainian, borrowing Russian's font) before it is made, the Languages page writing in it, its recruit offer and lines, and Gerald's hurt cry replaced on the mod's Sounds page; English written again after.</summary>
		private static IEnumerator LanguagesPictures(StudioApp app, string folder, StudioMod raiders, string art, Action<int> failures)
		{
			WorkbenchSession shooter = marksman != null ? WorkbenchSession.Of(raiders.Root, marksman, ContentCharacterSource.Game) : null;
			string drawn = null;
			if (shooter == null)
			{
				shooter = WorkbenchSession.New(raiders.Root, MarksmanName, CharacterKind.Hero, ContentCharacterSource.Game);
				drawn = shooter.UseArt(Path.Combine(art, "proto-marksman"));
				yield return Read(shooter);
			}
			shooter.Draft.Lore[CharacterText.English] = "A gunslinger from the bogs who never misses twice.";
			shooter.Touch(WorkbenchChange.Name);
			string saved = shooter.Save();
			if (!Step(drawn == null && saved == null, "Proto Marksman ready for its languages" + ((drawn ?? saved) != null ? ": " + (drawn ?? saved) : ""), failures))
			{
				yield break;
			}
			HeroPage hero = new HeroPage(shooter);
			app.Show(hero);
			yield return Settle(2.0f);
			app.ShowDialog(new WritingInDialog(raiders.Root));
			yield return Settle(0.4f);
			yield return Shot(folder, "t52-writing-in", failures);
			app.CloseDialog();
			WritingLanguage.Set("fr");
			shooter.Draft.Name["fr"] = "Proto-Tireur";
			shooter.Draft.Lore["fr"] = "Un tireur des marais qui ne rate jamais deux fois.";
			shooter.Touch(WorkbenchChange.Name);
			hero = new HeroPage(shooter);
			app.Show(hero);
			yield return Settle(1.5f);
			hero.Details?.Reveal(Under(app, "Hero card preview") as RectTransform);
			yield return Settle(0.3f);
			yield return Shot(folder, "t52-french", failures);
			shooter.Save();
			ModLanguageDraft ukrainian = new ModLanguageDraft { Id = "uk", Name = "Українська", Base = "ru" };
			ukrainian.Cultures.Add("uk");
			ukrainian.Cultures.Add("uk-UA");
			NewLanguageDialog language = new NewLanguageDialog(raiders.Root, ukrainian, id => { });
			app.ShowDialog(language);
			yield return Settle(0.5f);
			yield return Shot(folder, "t52-new-language", failures);
			string made = language.Make();
			Step(made == null, "Ukrainian made" + (made != null ? ": " + made : ""), failures);
			app.CloseDialog();
			app.Show(new TranslationsPage(StudioMods.Read(raiders.Root), "uk"));
			yield return Settle(0.8f);
			yield return Shot(folder, "t52-languages", failures);
			WritingLanguage.Set(TextLanguages.English);
			hero = new HeroPage(shooter);
			app.Show(hero);
			yield return Settle(1.5f);
			hero.Details.SetRecruit(true);
			hero.Details.TypeGold(20);
			hero.Details.TypeGems(2);
			hero.Details.SetLine(RecruitLine.Text, "Need a sharpshooter?");
			hero.Details.SetLine(RecruitLine.Talk, "I never miss twice, and I know my price.");
			hero.Details.SetLine(RecruitLine.Join, "Welcome aboard.");
			hero.Details.Refresh();
			yield return Settle(0.4f);
			hero.Details.ScrollTo("Recruiting");
			yield return Settle(0.4f);
			yield return Shot(folder, "t52-recruit", failures);
			shooter.Save();
			string tone = Path.Combine(raiders.Root, "source", "my hurt cry.wav");
			File.WriteAllBytes(tone, SoundFile.Tone(0.5, 329.63));
			ModSoundsPage sounds = new ModSoundsPage(StudioMods.Read(raiders.Root));
			app.Show(sounds);
			yield return Settle(0.5f);
			sounds.GiveFiles(GeraldHit);
			yield return Settle(0.3f);
			SoundFileDialog files = app.Dialog as SoundFileDialog;
			string taken = files == null ? "no files dialog" : files.Add(tone);
			if (Step(taken == null, "my hurt cry given in place of Gerald's" + (taken != null ? ": " + taken : ""), failures))
			{
				app.ShowDialog(files);
				yield return Settle(0.3f);
				Button(app, StudioText.Get("sounds.file.use"))?.onClick.Invoke();
				yield return Settle(0.6f);
			}
			yield return Shot(folder, "t52-sounds", failures);
			app.CloseDialog();
			app.Show(new ModPage(StudioMods.Read(raiders.Root)));
			yield return Settle(0.3f);
		}

		/// <summary>Tutorial 53's pictures on a new ability tried by Proto Blade: the flow view of its strike, the palette's Hit dragged into the emptied lane (its drop mark and words), the strike built again and played (its blocks lit), a shot with a lane for where it lands, and the first Step of a cast; not saved, and the sentence view picked again after.</summary>
		private static IEnumerator FlowPictures(StudioApp app, string folder, StudioMod raiders, string blade, Action<int> failures)
		{
			AbilitySentenceScreen screen = AbilitySentenceScreen.Open(app, raiders.Root, null, blade, id => { });
			yield return Until(() => screen.Editor != null && screen.Live != null && app.Dialog is AbilityKindDialog, 30f);
			app.CloseDialog();
			screen.UseEditor(AbilityEditor.New(raiders.Root, AbilityKind.Strike, "Bog Blocks", screen.Editor.Caster));
			app.Show(screen);
			yield return Played(screen);
			screen.PickView(StudioSettings.ViewFlow);
			yield return Played(screen);
			yield return Settle(0.8f);
			if (!Step(screen.FlowPanel != null, "the strike in the flow view", failures))
			{
				yield break;
			}
			yield return Shot(folder, "t53-flow", failures);
			JsonPath main = JsonPath.Root.Key("OnAbilityAction");
			for (int guard = 0; guard < 12; guard++)
			{
				FlowBlockView first = screen.FlowPanel?.Blocks.Values.FirstOrDefault(b => b.Block.Item.Equals(main.Index(0)));
				if (first == null)
				{
					break;
				}
				screen.FlowPanel.Apply(FlowDragged.Of(first.Block), new FlowDrop { Deletes = true });
				yield return Played(screen);
			}
			FlowView flow = screen.FlowPanel;
			if (flow != null && flow.Palette != null && flow.Palette.Items.TryGetValue("Hit", out RectTransform hit) && flow.Hats.TryGetValue(main.ToString(), out RectTransform hat) && hit.GetComponent<FlowDragSource>() is FlowDragSource source && source)
			{
				flow.Canvas.Show(hat);
				yield return Settle(0.3f);
				PointerEventData data = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left, eligibleForClick = true, position = Down(hit, 0.5f) };
				source.OnBeginDrag(data);
				data.position = Down(hat, 1.4f);
				source.OnDrag(data);
				yield return Settle(0.3f);
				Step(flow.Drop != null, "the palette's Hit over the empty lane shows where it goes", failures);
				yield return Shot(folder, "t53-drag", failures);
				source.OnEndDrag(data);
				yield return Played(screen);
			}
			else
			{
				Step(false, "the palette's Hit and the empty lane", failures);
			}
			JsonPath hitPath = main.Index(0).Key("Hit");
			screen.FlowPanel?.Apply(FlowDragged.New("AddDamage", "AddDamage"), new FlowDrop { List = hitPath.Key("InitActions"), Index = 0 });
			yield return Played(screen);
			screen.FlowPanel?.Play();
			yield return Played(screen);
			yield return Settle(0.6f);
			Step(screen.FlowPanel != null && screen.FlowPanel.Lit.Traced, "the strike played with its blocks lit", failures);
			yield return Shot(folder, "t53-played", failures);
			screen.FlowPanel?.Apply(FlowDragged.New("TrackingProjectile", "TrackingProjectile"), new FlowDrop { List = main, Index = 0 });
			yield return Played(screen);
			if (screen.FlowPanel != null && screen.FlowPanel.Blocks.TryGetValue(main.Index(1).Key("Hit").ToString(), out FlowBlockView struck))
			{
				screen.FlowPanel.Apply(FlowDragged.Of(struck.Block), new FlowDrop { Deletes = true });
				yield return Played(screen);
			}
			screen.FlowPanel?.AddLane(JsonPath.Root, "OnProjectileHitUnit");
			yield return Played(screen);
			JsonPath lands = JsonPath.Root.Key("OnProjectileHitUnit");
			screen.FlowPanel?.Apply(FlowDragged.New("Hit", "Hit"), new FlowDrop { List = lands, Index = 0 });
			yield return Played(screen);
			screen.FlowPanel?.Apply(FlowDragged.New("AddDamage", "AddDamage"), new FlowDrop { List = lands.Index(0).Key("Hit").Key("InitActions"), Index = 0 });
			yield return Played(screen);
			screen.FlowPanel?.Play();
			yield return Played(screen);
			yield return Settle(0.6f);
			Step(screen.FlowPanel != null && screen.FlowPanel.Hats.ContainsKey(lands.ToString()), "the shot with a lane for where it lands", failures);
			yield return Shot(folder, "t53-shot", failures);
			screen.FlowPanel?.Step();
			yield return Settle(1.5f);
			yield return Shot(folder, "t53-step", failures);
			screen.PickView(StudioSettings.ViewSentence);
			app.Show(new ModPage(StudioMods.Read(raiders.Root)));
			yield return Settle(0.3f);
		}

		/// <summary>A screen point at a height down a piece (0 its top, 1 its bottom, past 1 below it), in its middle across.</summary>
		private static Vector2 Down(RectTransform piece, float down)
		{
			Canvas.ForceUpdateCanvases();
			Vector3[] corners = new Vector3[4];
			piece.GetWorldCorners(corners);
			Vector3 top = Vector3.Lerp(corners[1], corners[2], 0.5f);
			Vector3 bottom = Vector3.Lerp(corners[0], corners[3], 0.5f);
			return RectTransformUtility.WorldToScreenPoint(null, top + (bottom - top) * down);
		}
	}
}
