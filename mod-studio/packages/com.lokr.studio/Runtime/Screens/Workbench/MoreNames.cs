using System;
using Lokr.Studio.Characters;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>A character's names besides its first (CharacterDraft.MoreNames, the game's UNIT_&lt;key&gt;_NAME_0002 and on, which it picks among at random with the first), written in a language: each a field with Remove, then a box to add one; the character's change, saved with it. Shown on a hero's page (its text) and in an enemy's Words panel.</summary>
	public static class MoreNames
	{
		/// <summary>The longest name taken, in letters.</summary>
		public const int MostLength = 60;

		/// <summary>Lays out the names besides the first in a language under a heading, refill called after one is added or removed.</summary>
		public static void Build(Transform parent, WorkbenchSession session, string language, Action refill, float textSize)
		{
			CharacterDraft draft = session.Draft;
			Ui.Text(parent, StudioText.Get("workbench.more_names.heading"), textSize, true, "text");
			Ui.Text(parent, StudioText.Get("workbench.more_names.note"), textSize - 3f, false, "muted");
			for (int i = 0; i < draft.MoreNames.Count; i++)
			{
				int index = i;
				HorizontalLayoutGroup row = Ui.Row(parent, 8f, null, "More name " + (i + 2));
				TMP_InputField field = Ui.TextField(row.transform, StudioText.Get("workbench.more_names.hint"), draft.MoreNames[i][language] ?? "", null);
				field.name = "More name " + (i + 2);
				Ui.Size(field, 100f, 46f, 1f).minWidth = 80f;
				field.onEndEdit.AddListener(text => Set(session, index, language, text));
				WorkbenchUi.Small(row.transform, StudioText.Get("hero.recruit.remove"), () =>
				{
					Remove(session, index);
					refill?.Invoke();
				}, ButtonKind.Plain, 80f, 40f).name = "Remove name " + (i + 2);
			}
			if (draft.MoreNames.Count < CharacterDraft.MostMoreNames)
			{
				TypedBox.Text(parent, "name", StudioText.Get("workbench.more_names.add"), "", typed =>
				{
					string why = Add(session, language, typed);
					if (why == null)
					{
						refill?.Invoke();
					}
					return why;
				}, -1f, textSize - 1f, StudioText.Get("workbench.more_names.hint"));
			}
		}

		/// <summary>Adds a name in a language (trimmed): null when added, else why not (empty, too long, as many as it can have).</summary>
		public static string Add(WorkbenchSession session, string language, string typed)
		{
			string text = (typed ?? "").Trim();
			CharacterDraft draft = session.Draft;
			if (text.Length == 0)
			{
				return StudioText.Sentence(StudioText.Get("workbench.more_names.empty"));
			}
			if (text.Length > MostLength)
			{
				return StudioText.Sentence(StudioText.Get("workbench.more_names.long", ("most", MostLength)));
			}
			if (draft.MoreNames.Count >= CharacterDraft.MostMoreNames)
			{
				return StudioText.Sentence(StudioText.Get("workbench.more_names.most", ("most", CharacterDraft.MostMoreNames)));
			}
			CharacterText name = new CharacterText();
			name[language] = text;
			draft.MoreNames.Add(name);
			session.Touch(WorkbenchChange.Name);
			return null;
		}

		/// <summary>Sets one of the names besides the first in a language (empty takes it out of that language).</summary>
		public static void Set(WorkbenchSession session, int index, string language, string typed)
		{
			CharacterDraft draft = session.Draft;
			if (index < 0 || index >= draft.MoreNames.Count)
			{
				return;
			}
			string text = (typed ?? "").Trim();
			text = text.Length > MostLength ? text.Substring(0, MostLength) : text;
			string now = draft.MoreNames[index][language] ?? "";
			if (now == text)
			{
				return;
			}
			draft.MoreNames[index][language] = text.Length == 0 ? null : text;
			session.Touch(WorkbenchChange.Name);
		}

		/// <summary>Takes one of the names besides the first away in every language (those after it move up a number).</summary>
		public static void Remove(WorkbenchSession session, int index)
		{
			CharacterDraft draft = session.Draft;
			if (index < 0 || index >= draft.MoreNames.Count)
			{
				return;
			}
			draft.MoreNames.RemoveAt(index);
			session.Touch(WorkbenchChange.Name);
		}
	}
}
