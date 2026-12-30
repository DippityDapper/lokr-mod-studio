using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lokr.Studio.Art;
using Lokr.Studio.Effects;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>Making a mod's sprite effect or projectile from art: its name in words, the art (an Aseprite, Krita or Photoshop file, or a folder of PNG frames, typed or pasted, picked with Browse, or one found in the mod's source folder), and, when the art holds several animations (Aseprite tags, Krita storyboard scenes, Photoshop groups, PNG folders), which one; Make writes its frames and settings into the mod (EffectsSession.Make) and hands the session on, or says why it can't.</summary>
	public sealed class NewLookDialog : StudioPage
	{
		private readonly string modRoot;

		private readonly LookKind kind;

		private readonly StudioContent content;

		private readonly Action<EffectsSession> made;

		private string words;

		private string typed = "";

		private string picked;

		private List<ArtAnimationInfo> found = new List<ArtAnimationInfo>();

		private string problem;

		private TextMeshProUGUI clashLine;

		private ThemedButton makeButton;

		/// <summary>The dialog for a new look of a kind in a mod (its stage's content given, read again once it is made), made called with its session; its name starts as the one suggested (else the kind's usual one), numbered when the mod already has a look of that name ("Spark bolt 2").</summary>
		public NewLookDialog(string modRoot, LookKind kind, StudioContent content, Action<EffectsSession> made, string suggested = null)
		{
			this.modRoot = modRoot;
			this.kind = kind;
			this.content = content;
			this.made = made;
			words = FreeName(modRoot, suggested ?? (kind == LookKind.Projectile ? StudioText.Get("effects.new.projectile_name") : StudioText.Get("effects.new.effect_name")));
		}

		/// <summary>The least width the art's path field keeps beside Browse and Read it, in canvas units: narrower (a long language's buttons), they go on the line under it.</summary>
		public const float ArtFieldLeast = 320f;

		/// <summary>The name it will have, as typed.</summary>
		public string Words => words;

		/// <summary>The names the mod's looks are shown by (sprite effects, projectiles, particle effects and variants: their own words, else their names as words).</summary>
		public static List<string> NamesIn(string modRoot)
		{
			IEnumerable<string> names = LookFiles.List(modRoot).Select(l => l.name).Concat(ParticleFiles.List(modRoot, ParticleFiles.ParticlesFolder).Select(f => f.name)).Concat(ParticleFiles.List(modRoot, ParticleFiles.VariantsFolder).Select(f => f.name));
			return names.Select(n => LookFiles.Shown(modRoot, n)).ToList();
		}

		/// <summary>A name in words the mod's looks don't have yet: the words themselves, else the words numbered from 2.</summary>
		public static string FreeName(string modRoot, string words)
		{
			List<string> taken = NamesIn(modRoot);
			string start = (words ?? "").Trim();
			string free = start;
			for (int n = 2; Taken(taken, free); n++)
			{
				free = StudioText.Get("effects.new.numbered", ("name", start), ("number", n));
			}
			return free;
		}

		private static bool Taken(IEnumerable<string> names, string words)
		{
			string wanted = (words ?? "").Trim();
			return wanted.Length > 0 && names.Any(n => string.Equals(n, wanted, StringComparison.CurrentCultureIgnoreCase));
		}

		/// <summary>The mod's look the name typed is already (null when it is free): an ability's "Fire a projectile: Spark bolt" couldn't tell two of one name apart.</summary>
		public string Clash => Taken(NamesIn(modRoot), words) ? words.Trim() : null;

		/// <summary>The art typed or picked so far.</summary>
		public string Art => typed;

		/// <summary>The animations the art holds, once read.</summary>
		public IReadOnlyList<ArtAnimationInfo> Found => found;

		/// <summary>What the dialog is.</summary>
		public override string Title => (kind == LookKind.Projectile ? StudioText.Get("effects.new.projectile_title") : StudioText.Get("effects.new.effect_title"));

		/// <summary>Lays out the explanation, the name (with a line saying when the mod already has a look of that name, Make greyed without a hover repeating it; Show me types the kind's usual name, numbered when taken), the art's path with Browse and Read (under it when beside it the path would be narrower than ArtFieldLeast), the art found in the mod's source folder, the animations to pick from, the problem (if any), Cancel and Make.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			Ui.Text(panel, Title, 32f, true);
			Ui.Text(panel, (kind == LookKind.Projectile ? StudioText.Get("effects.new.projectile_text") : StudioText.Get("effects.new.effect_text")), WorkbenchUi.NoteSize, false, "muted");
			Ui.Text(panel, StudioText.Get("effects.new.name"), 20f, true, "text");
			TMP_InputField nameField = null;
			nameField = UiAnchors.Register("new_look.name", Ui.TextField(panel, StudioText.Get("effects.new.name_hint"), words, text =>
			{
				words = text;
				ShowClash();
			}), () => nameField.text = FreeName(modRoot, kind == LookKind.Projectile ? StudioText.Get("effects.new.projectile_name") : StudioText.Get("effects.new.effect_name")));
			clashLine = Ui.Text(panel, "", WorkbenchUi.NoteSize, false, "error");
			clashLine.name = "Name taken";
			Ui.Text(panel, StudioText.Get("effects.new.art"), 20f, true, "text");
			SideOrUnder row = UiAnchors.Register("new_look.art", SideOrUnder.Make(panel, 12f, 8f, "Art"));
			row.childAlignment = TextAnchor.MiddleLeft;
			row.leadWidth = ArtFieldLeast;
			row.underRight = true;
			TMP_InputField artField = Ui.TextField(row.transform, StudioText.Get("workbench.art.hint"), typed, text => typed = text);
			HorizontalLayoutGroup artButtons = Ui.Row(row.transform, 12f, null, "Art buttons");
			FilePicker.Browse(artButtons.transform, app, () => FileUse.Art(modRoot, typed), path => Read(app, path));
			TypedFirst.Needs(Ui.Button(artButtons.transform, StudioText.Get("effects.new.read"), () => Read(app, typed), ButtonKind.Plain, 150f), artField, StudioText.Sentence(StudioText.Get("workbench.art.type_first")));
			List<string> sources = ArtSourceDialog.Found(modRoot);
			if (sources.Count > 0 && found.Count == 0)
			{
				Ui.Text(panel, StudioText.Get("workbench.art.found"), 20f, true, "text");
				foreach (string source in sources.Take(3))
				{
					HorizontalLayoutGroup suggestion = Ui.Row(panel, 12f);
					TextMeshProUGUI path = Ui.Text(suggestion.transform, source, WorkbenchUi.NoteSize, false, "text", TextAlignmentOptions.MidlineLeft);
					Ui.Size(path, flexibleWidth: 1f);
					path.overflowMode = TextOverflowModes.Ellipsis;
					string chosen = source;
					Ui.Button(suggestion.transform, StudioText.Get("effects.new.read"), () => Read(app, chosen), ButtonKind.Plain, 150f);
				}
			}
			if (found.Count > 1)
			{
				Ui.Text(panel, StudioText.Get("effects.new.which"), 20f, true, "text");
				FlowLayout choices = SentenceView.Flow(panel, "Animations");
				foreach (ArtAnimationInfo animation in found)
				{
					string name = animation.ArtistName;
					SentenceView.Chip(choices.transform, StudioText.Plural("effects.new.animation", animation.Frames, ("name", name)), name == picked ? "slotNumber" : "text", () =>
					{
						picked = name;
						app.ShowDialog(this);
					}, 19f);
				}
			}
			else if (found.Count == 1)
			{
				Ui.Text(panel, StudioText.Plural("effects.new.one_animation", found[0].Frames, ("name", found[0].ArtistName)), WorkbenchUi.NoteSize, false, "muted");
			}
			if (problem != null)
			{
				Ui.Text(panel, BugReportDialog.Breakable(StudioText.Sentence(problem)), WorkbenchUi.NoteSize, false, "error").gameObject.name = "Problem";
			}
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.cancel"), app.CloseDialog, ButtonKind.Plain, 170f);
			makeButton = UiAnchors.Register("new_look.make", Ui.Button(buttons.transform, StudioText.Get("effects.new.make"), () => Make(app), ButtonKind.Primary, 200f));
			Ui.WhyDisabled(makeButton, () => Clash != null ? null : StudioText.Sentence(StudioText.Get("effects.why.no_animation")));
			ShowClash();
		}

		/// <summary>Says under the name when the mod already has a look of that name, and keeps Make greyed while it does (or while no art is read).</summary>
		private void ShowClash()
		{
			string clash = Clash;
			if (clashLine != null)
			{
				clashLine.text = clash == null ? "" : StudioText.Sentence(StudioText.Get("effects.new.name_taken", ("name", clash), ("free", FreeName(modRoot, clash))));
				clashLine.gameObject.SetActive(clash != null);
			}
			if (makeButton != null)
			{
				makeButton.interactable = found.Count > 0 && clash == null;
			}
		}

		/// <summary>Reads the art at a path: its animations listed to pick from (the first picked), or why it can't be read.</summary>
		public void Read(StudioApp app, string path)
		{
			typed = FilePaths.Typed(path, modRoot) ?? "";
			found = new List<ArtAnimationInfo>();
			picked = null;
			problem = null;
			if (typed.Length == 0)
			{
				problem = StudioText.Get("workbench.art.type_first");
			}
			else if (!File.Exists(typed) && !Directory.Exists(typed))
			{
				problem = StudioText.Get("workbench.art.not_found", ("path", typed));
			}
			else
			{
				found = LookArt.AnimationsIn(typed);
				picked = found.FirstOrDefault()?.ArtistName;
				if (found.Count == 0)
				{
					problem = StudioText.Get("workbench.art.no_art", ("path", typed));
				}
			}
			app?.ShowDialog(this);
		}

		/// <summary>Picks one of the art's animations by the artist's name for it.</summary>
		public void Pick(string animation)
		{
			picked = animation;
		}

		/// <summary>Makes the look from the art read (its frames and settings written into the mod), closes and hands its session on; or says why it can't (a name the mod's looks already have among them).</summary>
		public EffectsSession Make(StudioApp app)
		{
			if (Clash != null)
			{
				problem = StudioText.Get("effects.new.name_taken", ("name", Clash), ("free", FreeName(modRoot, Clash)));
				app?.ShowDialog(this);
				return null;
			}
			EffectsSession session = EffectsSession.Make(modRoot, kind, words, typed, picked, content, out string why);
			if (session == null)
			{
				problem = why;
				app?.ShowDialog(this);
				return null;
			}
			app?.CloseDialog();
			StudioEvents.Raise("look.made", ("kind", kind));
			made?.Invoke(session);
			return session;
		}
	}
}
