using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.Legends.Utils;
using Lokr.Studio.Characters;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The workbench's steps in the program's pictures of itself (StudioCapture), with the base game's units (its New character, a hero and its save in a mod of its own): New character, a new hero on the workbench beside an orc warrior, its problems, an animation played, a stat changed with the size guide, the walk reach, an ability's cast and what happened, an attack out of reach, more stats, the body picker, the own-art picker, an enemy of the mod (against Gerald), the modder's own art when -capture-art names it (and its details under the animations), every section folded, leaving with changes and the mod page keeping them, and repainting Gerald's body (Repaint). Each a picture, a step that fails logged STUDIO_CAPTURE_FAILED.</summary>
	public static class WorkbenchCapture
	{
		/// <summary>The command-line option naming a Krita or Aseprite file or an art folder to show as the modder's own art.</summary>
		public const string ArtOption = "-capture-art";

		/// <summary>Shows and pictures the workbench's screens in the capture's mods folder (a new hero made in its mod without characters, the enemy of its mod with one, so the steps with the game after find that mod as they left it); failures counts the pictures and steps that failed.</summary>
		public static IEnumerator Run(StudioApp app, string folder, string modsFolder, Action<int> failures)
		{
			List<StudioMod> mods = StudioMods.In(modsFolder);
			StudioMod mod = mods.FirstOrDefault(m => m.Characters.Count == 0) ?? mods.First();
			StudioMod enemies = mods.FirstOrDefault(m => m.Characters.Count > 0) ?? mod;
			app.Show(new ModPage(StudioMods.Read(mod.Root)));
			app.ShowDialog(new NewCharacterDialog(mod, "Ana the Adventurer"));
			yield return Shot(folder, "w01-new-character", failures);
			app.CloseDialog();
			WorkbenchSession ana = WorkbenchSession.New(mod.Root, "Ana the Adventurer", CharacterKind.Hero, ContentCharacterSource.Game);
			WorkbenchPage page = new WorkbenchPage(ana);
			app.Show(page);
			yield return Settle(1.2f);
			Step(page.View != null && page.View.Character != null, "the new hero stands on the stage", failures);
			yield return Shot(folder, "w02-workbench", failures);
			page.ToggleProblems();
			yield return Shot(folder, "w03-problems", failures);
			page.ToggleProblems();
			page.PlayAnimation("Attack", WorkbenchAnimations.Label("Attack"));
			yield return Settle(0.35f);
			yield return Shot(folder, "w04-animation-attack", failures);
			page.ToggleGuide();
			yield return Settle(0.6f);
			page.StepStat(CharacterStats.Damage, 2);
			yield return Settle(0.25f);
			yield return Shot(folder, "w05-size-guide-damage", failures);
			page.StepStat(CharacterStats.Move, 1);
			yield return Settle(0.3f);
			yield return Shot(folder, "w06-walk-reach", failures);
			GiveGeraldsPicks(ana);
			yield return Settle(1.9f);
			WorkbenchSlot pick = WorkbenchAbilities.Groups(ana.Draft).SelectMany(g => g.Slots).FirstOrDefault(s => s.Kind == WorkbenchSlotKind.Pick && s.Ability != null);
			Step(pick != null, "Gerald's picks given", failures);
			if (pick != null)
			{
				page.ClickCard(pick);
				yield return Settle(0.45f);
				yield return Shot(folder, "w07-ability-cast", failures);
				yield return Until(() => page.View == null || !page.View.Casting, 10f);
				yield return Settle(0.2f);
				yield return Shot(folder, "w08-what-happened", failures);
			}
			WorkbenchSlot basic = WorkbenchAbilities.Groups(ana.Draft).SelectMany(g => g.Slots).First(s => s.Kind == WorkbenchSlotKind.Basic);
			if (page.View != null)
			{
				page.View.MoveOpponent(new BoardHex(9, 4));
			}
			page.ClickCard(basic);
			yield return Settle(0.4f);
			yield return Shot(folder, "w09-out-of-reach", failures);
			if (page.View != null)
			{
				page.View.MoveOpponent(WorkbenchSession.OpponentStart);
			}
			page.TryIt(null);
			yield return Until(() => page.View == null || !page.View.Casting, 10f);
			yield return Settle(0.2f);
			yield return Shot(folder, "w10-try-it", failures);
			page.ToggleMoreStats();
			yield return Shot(folder, "w11-more-stats", failures);
			page.ToggleMoreStats();
			app.ShowDialog(new CataloguePicker(StudioText.Get("workbench.picker.body_title"), StudioText.Get("workbench.picker.body_intro"), CataloguePicker.Units(ana.Content, ana.Source, true), item => { }));
			TMP_InputField search = app.GetComponentsInChildren<TMP_InputField>().LastOrDefault();
			if (search != null)
			{
				search.text = WorkbenchSession.Orc;
			}
			yield return Shot(folder, "w12-body-picker", failures);
			app.CloseDialog();
			app.ShowDialog(new ArtSourceDialog(ana, null));
			yield return Settle(0.3f);
			yield return Shot(folder, "w12b-art-picker", failures);
			app.CloseDialog();
			string art = ValueAfter(Environment.GetCommandLineArgs(), ArtOption);
			if (art != null)
			{
				string why = ana.UseArt(art);
				Step(why == null, "the art " + art + " read" + (why != null ? ": " + why : ""), failures);
				yield return Until(() => ana.ArtReport != null, 30f);
				yield return Settle(1.5f);
				page.FitIfFarOff(true);
				yield return Settle(1.0f);
				Step(ana.ArtReport != null && page.View != null && page.View.Character != null && page.View.Character.Body == UnitBodies.ModFlipbook, "the art drawn on the stage", failures);
				yield return Shot(folder, "w13-own-art", failures);
				ScrollRect body = app.GetComponentsInChildren<ScrollRect>().FirstOrDefault(r => r.transform.parent != null && r.transform.parent.name == "Body");
				if (body != null)
				{
					body.verticalNormalizedPosition = 0f;
					yield return Settle(0.3f);
					body.verticalNormalizedPosition = 0f;
					yield return Settle(0.2f);
					bool scaled = ana.ArtReport != null && ana.ArtReport.Scale < 1;
					Step(!scaled || app.GetComponentsInChildren<TextMeshProUGUI>().Any(t => t.gameObject.name == "Art scaled"), "the art's scale said under its animations", failures);
					yield return Shot(folder, "w13b-own-art-details", failures);
				}
			}
			page.FoldAll(true);
			yield return Settle(0.2f);
			yield return Shot(folder, "w14-folded", failures);
			page.FoldAll(false);
			page.Leave();
			yield return Shot(folder, "w15-leave", failures);
			ThemedButton keep = app.GetComponentsInChildren<ThemedButton>().FirstOrDefault(b => b.label != null && b.label.text == StudioText.Get("workbench.leave.keep"));
			Step(keep != null, "the leave dialog's Keep them for later", failures);
			keep?.onClick.Invoke();
			yield return Shot(folder, "w16-mod-page-kept", failures);
			string troll = StudioMods.Read(enemies.Root)?.Characters.FirstOrDefault();
			WorkbenchSession enemy = troll == null ? null : WorkbenchSession.Of(enemies.Root, troll, ContentCharacterSource.Game);
			Step(enemy != null, "the mod's enemy opened", failures);
			if (enemy != null)
			{
				app.Show(new WorkbenchPage(enemy));
				yield return Settle(1.2f);
				yield return Shot(folder, "w17-enemy", failures);
			}
			string saved = ana.Save();
			Step(saved == null && File.Exists(Path.Combine(mod.Root, "units", ana.Draft.Id + ".json")), "the new hero saved" + (saved != null ? ": " + saved : ""), failures);
			app.Show(new ModPage(StudioMods.Read(mod.Root)));
			yield return Settle(1.0f);
			yield return Shot(folder, "w18-mod-page-saved", failures);
			yield return Repaint(app, folder, mod, failures);
		}

		/// <summary>Repainting a game body: the body dialog's three choices, the picker of whose body, the paint file's format and the note on sharing, then a new hero with Gerald's body repainted: as made (the game's parts), and painted in Kenney's colours by code as a modder would in Aseprite (its file saved again), standing and attacking on the stage.</summary>
		private static IEnumerator Repaint(StudioApp app, string folder, StudioMod mod, Action<int> failures)
		{
			WorkbenchSession rhea = WorkbenchSession.New(mod.Root, "Rhea the Repainted", CharacterKind.Hero, ContentCharacterSource.Game);
			WorkbenchPage page = new WorkbenchPage(rhea);
			app.Show(page);
			yield return Settle(1.2f);
			app.ShowDialog(new BodyDialog(() => { }, () => { }, () => { }));
			yield return Shot(folder, "w19-body-choices", failures);
			app.CloseDialog();
			CatalogueUnit gerald = rhea.Content?.Catalogue.Unit(WorkbenchSession.Gerald);
			Step(gerald != null, "Gerald in the catalogue", failures);
			if (gerald == null)
			{
				yield break;
			}
			string name = rhea.Content.Catalogue.Text(gerald.nameKey) ?? gerald.id;
			page.RepaintBody();
			TMP_InputField search = app.GetComponentsInChildren<TMP_InputField>().LastOrDefault();
			if (search != null)
			{
				search.text = name;
			}
			yield return Shot(folder, "w20-repaint-picker", failures);
			app.CloseDialog();
			app.ShowDialog(new RepaintDialog(rhea, name, gerald.model, gerald.rig, null));
			yield return Settle(0.2f);
			yield return Shot(folder, "w21-repaint-dialog", failures);
			app.CloseDialog();
			string why = rhea.UseRepaint(gerald.model, gerald.rig, Art.Repaint.RepaintFormat.Aseprite);
			Step(why == null, "Gerald's paint file made" + (why != null ? ": " + why : ""), failures);
			if (why != null)
			{
				yield break;
			}
			yield return Until(() => rhea.ArtReport != null, 30f);
			yield return Settle(1.0f);
			yield return Shot(folder, "w22-repaint-made", failures);
			Art.Repaint.RepaintDemo.Paint(rhea.ArtSource, (part, layer) => Art.Repaint.RepaintDemo.ColourFor(part.Name) == null ? layer : Art.Repaint.RepaintDemo.Flat(layer, Art.Repaint.RepaintDemo.ColourFor(part.Name)), StudioText.Get("repaint.layer.reference"), StudioText.Get("repaint.layer.aside"));
			yield return Until(() => rhea.ArtUpdate != null && rhea.ArtUpdate.Files.Count > 0, 30f);
			yield return Settle(1.5f);
			Step(rhea.ArtReport != null && rhea.ArtReport.Repainted.Count > 10 && page.View != null && page.View.Character != null && page.View.Character.Body == UnitBodies.ModRepaint, "Gerald repainted on the stage (" + (rhea.ArtReport?.Repainted.Count ?? 0) + " parts)", failures);
			yield return Shot(folder, "w23-repainted", failures);
			page.PlayAnimation("Attack", WorkbenchAnimations.Label("Attack"));
			yield return Settle(0.35f);
			yield return Shot(folder, "w24-repainted-attack", failures);
			rhea.Forget();
		}

		/// <summary>Fills a hero's level picks with Gerald's, as the game offers them.</summary>
		private static void GiveGeraldsPicks(WorkbenchSession session)
		{
			CharacterChain chain = new CharacterChain(null, session.Source);
			Ironhide.IronJSON.JSONNode progression = chain.Field(WorkbenchSession.Gerald, "skillProgression");
			if (CharacterJson.Missing(progression) || !progression.IsObject)
			{
				return;
			}
			for (int level = 0; level < session.Draft.Picks.Count; level++)
			{
				List<string> picks = CharacterChain.Names(progression[(level + 1).ToString(System.Globalization.CultureInfo.InvariantCulture)]) ?? new List<string>();
				for (int i = 0; i < picks.Count; i++)
				{
					session.SetPick(level, i, picks[i]);
				}
			}
		}

		private static void Step(bool done, string what, Action<int> failures)
		{
			Debug.Log((done ? "STUDIO_CAPTURE_STEP " : "STUDIO_CAPTURE_FAILED ") + what);
			failures(done ? 0 : 1);
		}

		private static IEnumerator Settle(float seconds)
		{
			float until = Time.realtimeSinceStartup + seconds;
			while (Time.realtimeSinceStartup < until)
			{
				yield return null;
			}
		}

		private static IEnumerator Until(Func<bool> condition, float seconds)
		{
			float until = Time.realtimeSinceStartup + seconds;
			while (!condition() && Time.realtimeSinceStartup < until)
			{
				yield return null;
			}
		}

		/// <summary>Waits for the screen to lay itself out and writes it as name.png at the size screens are laid out for (StudioCapture.Shot; a window of another 16:9 size shows the same, scaled; failures counts one that couldn't be written).</summary>
		private static IEnumerator Shot(string folder, string name, Action<int> failures)
		{
			return StudioCapture.Shot(folder, name, ok => failures(ok ? 0 : 1));
		}

		private static string ValueAfter(IReadOnlyList<string> args, string option)
		{
			for (int i = 0; i + 1 < args.Count; i++)
			{
				if (args[i] == option)
				{
					return Path.GetFullPath(args[i + 1]);
				}
			}
			return null;
		}
	}
}
