using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The parts of the screens a tutorial can point at, each by a stable id the screen registers when it lays itself out ("mods.new_mod"), by a literal id (the tests read them from the code, so a tutorial names only anchors there are); the latest registration of an id wins, and a part destroyed or hidden is not found. A part can come with what "Show me" does on it; without one, Show me clicks it (a button), toggles it, types into it (a text field) or clicks the first button in it.</summary>
	public static class UiAnchors
	{
		private sealed class Entry
		{
			public RectTransform Rect;

			public Action Show;
		}

		private static readonly Dictionary<string, Entry> anchors = new Dictionary<string, Entry>(StringComparer.Ordinal);

		/// <summary>Registers a part of a screen under an id (a literal: "workbench.save"), with what Show me does on it (null: the usual for its kind); returns the part, so a screen can register a part where it makes it.</summary>
		public static T Register<T>(string id, T piece, Action show = null) where T : Component
		{
			if (string.IsNullOrEmpty(id) || piece == null)
			{
				return piece;
			}
			RectTransform rect = piece.transform as RectTransform;
			if (rect != null)
			{
				anchors[id] = new Entry { Rect = rect, Show = show };
			}
			return piece;
		}

		/// <summary>Registers the sentence's chips by the anchors tutorials name (ability.chip.kind, .target, .reach, .area, .amount, .type, .status, each the first of its slot in the main sentence; ability.chip.cooldown, .projectile, .hit_effect, .sounds, of the lines under it).</summary>
		public static void RegisterChips(IReadOnlyDictionary<string, RectTransform> chips)
		{
			if (chips == null)
			{
				return;
			}
			UiAnchors.Register("ability.chip.kind", Chip(chips, "Kind"));
			UiAnchors.Register("ability.chip.target", Chip(chips, "Target"));
			UiAnchors.Register("ability.chip.reach", Chip(chips, "Reach"));
			UiAnchors.Register("ability.chip.area", Chip(chips, "Area"));
			UiAnchors.Register("ability.chip.amount", Chip(chips, "Amount"));
			UiAnchors.Register("ability.chip.type", Chip(chips, "Type"));
			UiAnchors.Register("ability.chip.status", Chip(chips, "Status"));
			UiAnchors.Register("ability.chip.cooldown", Extra(chips, "Cooldown"));
			UiAnchors.Register("ability.chip.projectile", Extra(chips, "Projectile"));
			UiAnchors.Register("ability.chip.hit_effect", Extra(chips, "HitEffect"));
			UiAnchors.Register("ability.chip.sounds", Extra(chips, "Sounds"));
		}

		/// <summary>The chip of one of the screen's own lines' slots (its key "x:Field": the cooldown, the projectile, the hit effect, the sounds), or null.</summary>
		private static RectTransform Extra(IReadOnlyDictionary<string, RectTransform> chips, string field)
		{
			return chips.TryGetValue("x:" + field, out RectTransform chip) ? chip : null;
		}

		/// <summary>The chip of a slot field in the sentence's first clause that holds one (its key "s:Field:clause:n"), or null.</summary>
		private static RectTransform Chip(IReadOnlyDictionary<string, RectTransform> chips, string field)
		{
			return chips.Where(c => c.Key.StartsWith("s:" + field + ":", StringComparison.Ordinal) && c.Value != null).OrderBy(c => c.Key, StringComparer.Ordinal).Select(c => c.Value).FirstOrDefault();
		}

		/// <summary>The part registered under an id while it is on screen (not destroyed, active), else null.</summary>
		public static RectTransform Find(string id)
		{
			if (string.IsNullOrEmpty(id) || !anchors.TryGetValue(id, out Entry entry))
			{
				return null;
			}
			if (entry.Rect == null || !entry.Rect.gameObject.activeInHierarchy)
			{
				return null;
			}
			return entry.Rect;
		}

		/// <summary>Whether a part is registered under an id and still there, shown or hidden (tests: a part only some states show, such as the bar's Start the game).</summary>
		public static bool Registered(string id)
		{
			return !string.IsNullOrEmpty(id) && anchors.TryGetValue(id, out Entry entry) && entry.Rect != null;
		}

		/// <summary>The part registered under an id while it is still there, shown or hidden (a column folded away keeps its parts hidden), else null.</summary>
		public static RectTransform Part(string id)
		{
			return !string.IsNullOrEmpty(id) && anchors.TryGetValue(id, out Entry entry) && entry.Rect != null ? entry.Rect : null;
		}

		/// <summary>Scrolls every list a part is in (the nearest first) just as far as it takes for the part to show whole in it, or as much of it as the list shows; a part in no list stays as it is.</summary>
		public static void Reveal(RectTransform part)
		{
			if (part == null)
			{
				return;
			}
			Canvas.ForceUpdateCanvases();
			for (Transform up = part.parent; up != null; up = up.parent)
			{
				ScrollRect list = up.GetComponent<ScrollRect>();
				if (list == null || list.content == null || !part.IsChildOf(list.content))
				{
					continue;
				}
				RectTransform view = list.viewport != null ? list.viewport : (RectTransform)list.transform;
				Vector3[] corners = new Vector3[4];
				part.GetWorldCorners(corners);
				Vector2 low = new Vector2(float.MaxValue, float.MaxValue);
				Vector2 high = new Vector2(float.MinValue, float.MinValue);
				foreach (Vector3 corner in corners)
				{
					Vector2 local = view.InverseTransformPoint(corner);
					low = Vector2.Min(low, local);
					high = Vector2.Max(high, local);
				}
				Rect shown = view.rect;
				Vector2 at = list.content.anchoredPosition;
				Vector2 room = Vector2.Max(Vector2.zero, list.content.rect.size - shown.size);
				if (list.vertical)
				{
					float by = high.y > shown.yMax ? high.y - shown.yMax : low.y < shown.yMin ? low.y - shown.yMin : 0f;
					by = high.y - low.y > shown.height ? high.y - shown.yMax : by;
					at.y = Mathf.Clamp(at.y - by, 0f, room.y);
				}
				if (list.horizontal)
				{
					float by = high.x > shown.xMax ? high.x - shown.xMax : low.x < shown.xMin ? low.x - shown.xMin : 0f;
					by = high.x - low.x > shown.width ? low.x - shown.xMin : by;
					at.x = Mathf.Clamp(at.x - by, -room.x, 0f);
				}
				if (at != list.content.anchoredPosition)
				{
					list.content.anchoredPosition = at;
					list.velocity = Vector2.zero;
					Canvas.ForceUpdateCanvases();
				}
			}
		}

		/// <summary>The ids whose parts are registered and still there, shown or hidden.</summary>
		public static IReadOnlyList<string> Ids => anchors.Keys.Where(Registered).OrderBy(id => id, StringComparer.Ordinal).ToList();

		/// <summary>The ids whose parts are on screen now.</summary>
		public static IReadOnlyList<string> Shown => anchors.Keys.Where(id => Find(id) != null).OrderBy(id => id, StringComparer.Ordinal).ToList();

		/// <summary>Does what Show me does on the part of an id (its own action, else clicking, toggling or typing typed into it); whether there was something to do (a disabled button, or no part on screen, is nothing).</summary>
		public static bool ShowMe(string id, string typed = null)
		{
			RectTransform rect = Find(id);
			if (rect == null)
			{
				return false;
			}
			Entry entry = anchors[id];
			if (entry.Show != null)
			{
				entry.Show();
				return true;
			}
			TMP_InputField field = rect.GetComponentInChildren<TMP_InputField>();
			if (field != null && typed != null)
			{
				if (!field.interactable)
				{
					return false;
				}
				field.text = typed;
				field.onEndEdit.Invoke(typed);
				return true;
			}
			Toggle toggle = rect.GetComponent<Toggle>();
			if (toggle != null)
			{
				if (!toggle.IsInteractable())
				{
					return false;
				}
				toggle.isOn = !toggle.isOn;
				return true;
			}
			Button button = rect.GetComponentsInChildren<Button>().FirstOrDefault(b => b.enabled && b.gameObject.activeInHierarchy);
			if (button == null || !button.IsInteractable())
			{
				return false;
			}
			button.onClick.Invoke();
			return true;
		}

		/// <summary>Forgets the part of an id (the screen no longer shows what the id names, such as the sentence while the advanced view shows).</summary>
		public static void Forget(string id)
		{
			if (!string.IsNullOrEmpty(id))
			{
				anchors.Remove(id);
			}
		}

		/// <summary>Forgets every part (tests).</summary>
		public static void Clear()
		{
			anchors.Clear();
		}
	}
}
