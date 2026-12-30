using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Abilities;
using Lokr.Studio.Abilities.Advanced;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The chip saying how many problems the game would find in an ability (none: a check mark's words), opening their list: each in words with where it is (a click picks that part) and what the game's content layer said reading it; the advanced view's and the flow view's.</summary>
	public static class AdvancedProblemsList
	{
		/// <summary>Lays the chip out in a parent for a session (gameErrors: what the game's content layer said, or null), its list opening in layer under anchor's piece, width wide; picked is given the part of a problem clicked; returns the chip, or null when there are no problems (the check mark's words are laid out instead).</summary>
		public static ThemedButton Chip(Transform parent, AdvancedSession session, RectTransform layer, Func<IEnumerable<string>> gameErrors, Func<RectTransform> anchor, Func<float> width, Action<OutlineNode> picked)
		{
			List<AdvancedProblem> problems = session.Problems;
			List<string> said = gameErrors?.Invoke()?.ToList() ?? new List<string>();
			if (problems.Count == 0 && said.Count == 0)
			{
				HorizontalLayoutGroup good = Ui.Row(parent, 4f, null, "No problems");
				Image mark = Ui.Image(good.transform, "icon_check", StudioTheme.Current.ColorOf("ok"));
				Ui.Size(mark, 18f, 18f);
				good.childAlignment = TextAnchor.UpperLeft;
				TextMeshProUGUI words = Ui.Text(good.transform, StudioText.Get("ability_advanced.problems.none"), 16f, false, "ok");
				words.enableWordWrapping = true;
				Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
				return null;
			}
			bool error = said.Count > 0 || problems.Any(p => p.Level == ProblemLevel.Error);
			ThemedButton chip = AdvancedFields.Small(parent, StudioText.Plural("ability_advanced.problems.count", problems.Count + said.Count), null, error ? "error" : "slotStatus", 17f);
			AdvancedChipWidth.Wrap(chip);
			chip.onClick.AddListener(() => Popover.Show(layer, anchor(), StudioText.Get("ability_advanced.problems.title"), (pop, panel) =>
			{
				ScrollRect scroll = Ui.List(panel, out RectTransform content, 6f);
				LayoutElement size = Ui.Size(scroll, height: Mathf.Min(440f, 64f * (problems.Count + said.Count) + 40f));
				Action fit = () =>
				{
					LayoutRebuilder.ForceRebuildLayoutImmediate(panel);
					LayoutRebuilder.ForceRebuildLayoutImmediate(content);
					size.preferredHeight = Mathf.Min(440f, LayoutUtility.GetPreferredHeight(content) + 4f);
				};
				foreach (AdvancedProblem problem in problems)
				{
					OutlineNode node = session.NodeFor(problem.Path);
					string where = AdvancedWords.Title(node);
					Image face = Ui.Image(content, "input", null, "Problem");
					ThemedButton go = face.gameObject.AddComponent<ThemedButton>();
					go.targetGraphic = face;
					go.navigation = new Navigation { mode = Navigation.Mode.None };
					VerticalLayoutGroup words = face.gameObject.AddComponent<VerticalLayoutGroup>();
					words.padding = Ui.Pad(12, 12, 6, 8);
					words.childControlWidth = true;
					words.childControlHeight = true;
					words.childForceExpandWidth = true;
					words.childForceExpandHeight = false;
					AdvancedFields.Note(face.transform, AdvancedWords.Problem(problem), 16f, problem.Level == ProblemLevel.Error ? "error" : "slotStatus");
					AdvancedFields.Note(face.transform, where, 14f);
					AdvancedFields.Details(face.transform, AdvancedWords.Detail(problem), fit);
					go.onClick.AddListener(() =>
					{
						StudioSound.Play("click");
						pop.Close();
						picked?.Invoke(node);
					});
				}
				if (said.Count > 0)
				{
					AdvancedFields.Heading(content, StudioText.Get("ability_advanced.problems.game"), 16f);
					foreach (string line in said)
					{
						AdvancedFields.Note(content, line, 15f, "error");
					}
				}
				fit();
			}, width()));
			return chip;
		}
	}
}
