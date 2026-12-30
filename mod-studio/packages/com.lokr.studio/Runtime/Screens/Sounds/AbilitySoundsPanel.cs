using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Abilities;
using Lokr.Studio.Sounds;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The ability screen's Sounds panel, docked over its card beside the stage: the program's loudness (kept under the heading as the rest scrolls), the sounds' problems with their fixes, its sound as it is used and as it strikes (a shot's as it lands), each with ▶, Game sound..., My own file... and No sound, and Play it with its sounds (the cast on the stage, each sound at its moment). Each change is the ability's (saved with it, live in a running game).</summary>
	public static class AbilitySoundsPanel
	{
		/// <summary>The panel's kind.</summary>
		public const string Kind = "ability_sounds";

		/// <summary>Opens the panel for the screen's ability over its root, top canvas units below its top.</summary>
		public static DockedPanel Open(AbilitySentenceScreen screen, RectTransform root, StudioApp app, float top = DockedPanel.AbilityPanelTop)
		{
			DockedPanel panel = null;
			panel = DockedPanel.Open(root, Kind, StudioText.Get("sounds.ability.title", ("name", Name(screen.Editor))), content => Fill(content, screen, app, () => panel), top, DockedPanel.AbilityWidth, VolumeControl.Build);
			return panel;
		}

		private static string Name(AbilityEditor editor)
		{
			return string.IsNullOrWhiteSpace(editor.Name) ? StudioText.Get("ability_screen.new.name") : editor.Name;
		}

		private static void Fill(RectTransform content, AbilitySentenceScreen screen, StudioApp app, Func<DockedPanel> panel)
		{
			AbilityEditor editor = screen.Editor;
			WordsUi.Note(content, StudioText.Get("sounds.ability.text"));
			if (editor.Advanced)
			{
				WordsUi.Note(content, StudioText.Get("sounds.ability.advanced"));
			}
			ThemedButton play = SentenceView.WrapChip(content, StudioText.Get("sounds.ability.play"), "onBackground", screen.Play, 19f, true);
			WorkbenchPage.Face(play, ButtonKind.Go);
			play.name = "Play with sounds";
			foreach (PanelProblem problem in SoundChecks.Of(editor.ModRoot, editor.Draft))
			{
				PanelProblem fixing = problem;
				WordsUi.Problem(content, problem, editor.Advanced ? null : (Action)(() => Fix(screen, app, panel, fixing)));
			}
			Row(content, screen, app, panel, "use");
			Row(content, screen, app, panel, "hit");
		}

		private static void Row(RectTransform content, AbilitySentenceScreen screen, StudioApp app, Func<DockedPanel> panel, string which)
		{
			AbilityEditor editor = screen.Editor;
			string label = which == "hit" && editor.Draft.Kind == AbilityKind.Shoot ? "land" : which;
			string name = which == "use" ? editor.Draft.UseSound : editor.Draft.HitSound;
			VerticalLayoutGroup card = WordsUi.Card(content, "Sound " + which);
			HorizontalLayoutGroup head = Ui.Row(card.transform, 8f, null, "Heading");
			head.childAlignment = TextAnchor.MiddleLeft;
			WordsUi.Play(head.transform, () => SoundPlayer.Play(editor.ModRoot, name));
			TextMeshProUGUI title = Ui.Text(head.transform, SoundWordsText.Moment(label), 20f, true, "text", TextAlignmentOptions.MidlineLeft);
			Ui.Size(title, flexibleWidth: 1f).minWidth = 0f;
			ModSoundGroup own = string.IsNullOrEmpty(name) ? null : ModSoundGroups.Find(editor.ModRoot, name);
			string playing = string.IsNullOrEmpty(name) ? StudioText.Get("sounds.plays_nothing") : own != null ? StudioText.Plural("sounds.plays_own", own.Files.Count, ("name", AbilityEditor.SoundWords(own.Name))) : StudioText.Get("sounds.plays_game", ("name", AbilityEditor.SoundWords(name)));
			Ui.Text(card.transform, playing, WordsUi.TextSize, false, string.IsNullOrEmpty(name) ? "muted" : "text");
			WordsUi.Note(card.transform, which == "use" ? StudioText.Get("sounds.ability.use_note") : label == "land" ? StudioText.Get("sounds.ability.land_note") : StudioText.Get("sounds.ability.hit_note"));
			if (editor.Advanced)
			{
				return;
			}
			FlowLayout buttons = WordsUi.Chips(card.transform, "Buttons");
			string what = SoundWordsText.Moment(label);
			SentenceView.Chip(buttons.transform, StudioText.Get("sounds.game_sound"), "text", () => app.ShowDialog(new SoundPickerDialog(editor.ModRoot, what, name, picked => Set(screen, panel, which, picked))), 18f).name = "Game sound";
			string ownName = own?.Name ?? ModSoundGroups.OwnName(editor.IdWhenSaved, which);
			SentenceView.Chip(buttons.transform, StudioText.Get("sounds.own_file"), "text", () => app.ShowDialog(new SoundFileDialog(editor.ModRoot, ownName, what, picked => Set(screen, panel, which, picked))), 18f).name = "Own file";
			if (!string.IsNullOrEmpty(name))
			{
				SentenceView.Chip(buttons.transform, StudioText.Get("sounds.no_sound"), "text", () => Set(screen, panel, which, null), 18f).name = "No sound";
			}
		}

		/// <summary>Sets one of the ability's sounds ("use" or "hit"; null: none).</summary>
		public static void Set(AbilitySentenceScreen screen, Func<DockedPanel> panel, string which, string name)
		{
			AbilityEditor editor = screen.Editor;
			if (which == "use")
			{
				editor.SetSounds(name, editor.Draft.HitSound);
			}
			else
			{
				editor.SetSounds(editor.Draft.UseSound, name);
			}
			panel()?.Refill();
		}

		private static void Fix(AbilitySentenceScreen screen, StudioApp app, Func<DockedPanel> panel, PanelProblem problem)
		{
			AbilityEditor editor = screen.Editor;
			switch (problem.Fix)
			{
				case PanelProblems.FixPickSound:
					string which = problem.FixValue("what");
					app.ShowDialog(new SoundPickerDialog(editor.ModRoot, SoundWordsText.Moment(which), null, picked => Set(screen, panel, which, picked)));
					break;
				case PanelProblems.FixRemoveFile:
					CharacterSoundsPanel.Fixed(app, editor.ModRoot, problem.FixValue("name"), () => ModSoundGroups.Remove(editor.ModRoot, problem.FixValue("name"), problem.FixValue("file")));
					panel()?.Refill();
					break;
				case PanelProblems.FixSettings:
					CharacterSoundsPanel.Fixed(app, editor.ModRoot, problem.FixValue("name"), () => CharacterSoundsPanel.DropSettings(editor.ModRoot, problem.FixValue("name")));
					panel()?.Refill();
					break;
			}
		}

		/// <summary>Plays an ability's sounds with its cast on a stage: the use sound now, the hit sound at its first hit (or miss) shown, at the stage's cast speed; nothing aloud in batch mode.</summary>
		public static IEnumerator WithCast(string modRoot, AbilityDraft draft, CastRecord record, float speed)
		{
			if (!string.IsNullOrWhiteSpace(draft.UseSound))
			{
				SoundPlayer.Play(modRoot, draft.UseSound);
			}
			if (string.IsNullOrWhiteSpace(draft.HitSound) || record == null)
			{
				yield break;
			}
			List<float> times = record.units.SelectMany(u => u.hits.Select(h => (float)h.frame).Concat(u.missFrame >= 0 && (u.missed || u.dodged) ? new[] { (float)u.missFrame } : new float[0])).ToList();
			float first = times.Count > 0 ? times.Min() / StageCast.FramesPerSecond : 0.3f;
			float started = Time.time;
			while ((Time.time - started) * Mathf.Max(0.05f, speed) < first)
			{
				yield return null;
			}
			SoundPlayer.Play(modRoot, draft.HitSound);
		}
	}
}
