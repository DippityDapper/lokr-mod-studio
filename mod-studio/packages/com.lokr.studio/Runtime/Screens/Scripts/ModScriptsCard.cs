using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lokr.Studio.Scripts;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The mod page's C# section: its heading with what the game does with a mod's C#, New script… (NewScriptDialog), and each script's compile results as its card (ScriptCard: the actions it declares named under its heading, Delete the script… asking first), or a card saying the mod has none; watched while the page shows (ScriptWatch), each card made again when the mod's C# compiled again after a save.</summary>
	public sealed class ModScriptsCard : MonoBehaviour
	{
		private string modRoot;

		private string modId;

		private StudioApp app;

		private RectTransform holder;

		private ScriptWatch watch;

		private bool busy;

		/// <summary>Lays the section out at the end of a page's column for a mod.</summary>
		public static ModScriptsCard Build(RectTransform column, StudioApp app, string modRoot, string modId)
		{
			HorizontalLayoutGroup section = Ui.Row(column, 16f, null, "C# section");
			section.childAlignment = TextAnchor.UpperLeft;
			VerticalLayoutGroup words = Ui.Column(section.transform, 2f);
			Ui.Size(words, flexibleWidth: 1f);
			Ui.Text(words.transform, StudioText.Get("csharp.mod.title"), 30f, true, "onBackground");
			Ui.Text(words.transform, StudioText.Get("csharp.mod.text"), Ui.BodySize, false, "onBackgroundMuted");
			VerticalLayoutGroup side = Ui.Column(section.transform, 6f, null, "New script side");
			side.childAlignment = TextAnchor.UpperRight;
			side.childForceExpandWidth = false;
			VerticalLayoutGroup list = Ui.Column(column, 12f, null, "C# scripts");
			ModScriptsCard card = list.gameObject.AddComponent<ModScriptsCard>();
			card.modRoot = modRoot;
			card.modId = modId;
			card.app = app;
			card.holder = (RectTransform)list.transform;
			ThemedButton add = UiAnchors.Register("mod.new_script", Ui.Button(side.transform, StudioText.Get("csharp.new.button"), () => app.ShowDialog(new NewScriptDialog(modRoot, modId, card.Fill)), ButtonKind.Plain));
			add.name = "New script";
			card.Fill();
			return card;
		}

		/// <summary>Makes the cards again from the mod's C# as last compiled (compiled now when its files changed).</summary>
		public void Fill()
		{
			if (holder == null)
			{
				return;
			}
			for (int i = holder.childCount - 1; i >= 0; i--)
			{
				DestroyImmediate(holder.GetChild(i).gameObject);
			}
			ScriptResult result = ScriptCompile.Of(modRoot);
			if (result == null || !result.HasScripts)
			{
				VerticalLayoutGroup empty = Ui.Card(holder, null, 8f);
				empty.name = "No C#";
				Ui.Text(empty.transform, StudioText.Get("csharp.mod.none"), 24f, true);
				Ui.Text(empty.transform, StudioText.Get("csharp.mod.none_text"), Ui.BodySize, false, "muted");
				return;
			}
			bool compiling = watch != null && watch.Busy;
			foreach (string file in result.Files)
			{
				VerticalLayoutGroup card = ScriptCard.Build(holder, modRoot, modId, file, System.IO.Path.GetFileName(file), result, compiling, Fill);
				List<ScriptAction> actions = result.Actions.Where(a => a.File == file).ToList();
				foreach (ScriptAction action in actions)
				{
					TextMeshProUGUI line = Ui.Text(card.transform, StudioText.Get("csharp.mod.action", ("name", action.Name), ("summary", action.Summary ?? "")), 15f, false, "text");
					line.richText = false;
					line.transform.SetSiblingIndex(1);
				}
				Transform buttons = card.transform.Find("Script buttons");
				if (buttons != null && app != null)
				{
					string relative = file;
					AdvancedFields.Small(buttons, StudioText.Get("csharp.card.delete"), () => AskDelete(relative, actions.Select(a => a.Name).ToList()), "error").name = "Delete script";
				}
			}
			if (Application.isPlaying)
			{
				LayoutRebuilder.MarkLayoutForRebuild(holder);
			}
		}

		/// <summary>Asks before taking a script out of the mod (ConfirmDialog), listing the abilities whose files name an action it declares (they stop loading until it is taken out of them); deleted, the mod's C# compiles again, the cards are made again and the running game is told the file changed.</summary>
		public void AskDelete(string relative, IReadOnlyList<string> actionNames)
		{
			List<string> lines = new List<string>();
			foreach (string action in actionNames ?? new List<string>())
			{
				foreach (string ability in AbilitiesNaming(action))
				{
					lines.Add(StudioText.Get("csharp.delete.used", ("ability", ability), ("action", action)));
				}
			}
			string file = Path.Combine(modRoot, relative.Replace('/', Path.DirectorySeparatorChar));
			app.ShowDialog(new ConfirmDialog(StudioText.Get("csharp.delete.title", ("file", Path.GetFileName(relative))), StudioText.Get("csharp.delete.text"), StudioText.Get("csharp.delete.go"), () => Delete(file), lines));
		}

		/// <summary>The abilities of the mod (by file name) whose files name an action, as ability files name a C# action's type.</summary>
		public List<string> AbilitiesNaming(string action)
		{
			string folder = Path.Combine(modRoot, "abilities");
			if (string.IsNullOrEmpty(action) || !Directory.Exists(folder))
			{
				return new List<string>();
			}
			string quoted = "\"" + action + "\"";
			return Directory.GetFiles(folder, "*.json", SearchOption.AllDirectories).Where(f => File.ReadAllText(f).Contains(quoted)).Select(Path.GetFileNameWithoutExtension).OrderBy(n => n, StringComparer.Ordinal).ToList();
		}

		private void Delete(string file)
		{
			try
			{
				ScriptCard.Show(file, false);
				File.Delete(file);
				LiveSources.Touch(modRoot, new[] { file });
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				Debug.LogWarning("STUDIO_SCRIPTS couldn't delete " + file + ": " + exception.Message);
				app?.ShowDialog(new ConfirmDialog(StudioText.Get("csharp.delete.failed_title"), StudioText.Get("csharp.delete.failed", ("why", exception.Message)), StudioText.Get("common.close"), () => { }));
			}
			Fill();
		}

		private void Update()
		{
			if (string.IsNullOrEmpty(modRoot))
			{
				return;
			}
			if (watch == null)
			{
				watch = ScriptWatch.For(modRoot);
				watch.Compiled += Compiled;
			}
			watch.Poll();
			if (watch.Busy != busy)
			{
				busy = watch.Busy;
				if (busy)
				{
					Fill();
				}
			}
		}

		private void Compiled(ScriptResult result)
		{
			Fill();
		}

		private void OnDestroy()
		{
			if (watch != null)
			{
				watch.Compiled -= Compiled;
			}
		}
	}
}
