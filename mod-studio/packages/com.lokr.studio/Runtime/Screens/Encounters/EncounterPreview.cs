using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Lokr.Studio.Characters;
using Lokr.Studio.Encounters;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The encounter screen's view of its place: a still of the battlefield as the game builds it (L3's StageBattlefield, built once a place and let go, its picture kept; with PlainPictures on, a plain board of its hexes instead of the game's art), with the fight drawn over it: the party's places, each spawn where it stands (coloured by side; a wave, a held unit and scenery marked), the sleeping groups' painted areas, the named positions and the camera's box; a click puts the spawn picked on the hex clicked, or paints the picked sleeping group's area.</summary>
	public static class EncounterPreview
	{
		/// <summary>The still's width in pixels.</summary>
		public const int StillWidth = 1100;

		/// <summary>The still's most height in pixels.</summary>
		public const int MostStillHeight = 520;

		/// <summary>The view's height on the screen, in canvas units.</summary>
		public const float ViewHeight = 300f;

		private sealed class Still
		{
			public string Key;

			public Texture2D Picture;

			public Rect Area;
		}

		private static Still kept;

		/// <summary>How many stills have been built (tests: a place is built once while it stays the same).</summary>
		public static int Built { get; private set; }

		/// <summary>The area a place's still shows, in the battlefield's space (its art, camera box and hexes).</summary>
		public static Rect AreaOf(EncounterPlace place)
		{
			Rect? area = null;
			if (place.Layout != null)
			{
				if (place.Layout.art.size.x > 0f)
				{
					area = new Rect(place.Layout.art.min, place.Layout.art.size);
				}
				if (place.Layout.camera.width > 0f)
				{
					area = area == null ? place.Layout.camera : StageBattlefield.Union(area.Value, place.Layout.camera);
				}
				foreach (Ironhide.Legends.View.Game.BoardLayout.Hex hex in place.Layout.hexes)
				{
					Rect around = new Rect(hex.centre - new Vector2(0.6f, 0.4f), new Vector2(1.2f, 0.8f));
					area = area == null ? around : StageBattlefield.Union(area.Value, around);
				}
			}
			return area ?? new Rect(0f, -5f, 13f, 5f);
		}

		/// <summary>The still of a fight's place (built now unless kept for the same place), or null with PlainPictures on or when it can't be built; its area in the battlefield's space.</summary>
		public static Texture2D StillOf(EncounterDraft draft, EncounterPlace place, out Rect area)
		{
			area = AreaOf(place);
			if (PlainPictures.On || !place.Found)
			{
				return null;
			}
			JSONNode spec = draft.NewBoard ?? OwnBoard(draft.ModRoot, draft.Battlefield);
			string key = draft.Battlefield + "|" + (spec == null ? "game" : CharacterJson.Write(spec));
			if (kept != null && kept.Key == key && kept.Picture != null)
			{
				area = kept.Area;
				return kept.Picture;
			}
			Forget();
			GameObject holder = new GameObject("Encounter preview") { hideFlags = HideFlags.HideAndDontSave };
			StageBattlefield battlefield = null;
			try
			{
				battlefield = spec != null ? StageBattlefield.FromSpec(StageBattlefield.Shown(spec), draft.Battlefield, Path.GetDirectoryName(EncounterFiles.BoardPath(draft.ModRoot, draft.Battlefield)), draft.ModRoot, Effects.SharpPixels.ModDefault(draft.ModRoot), holder.transform) : StageBattlefield.FromGame(draft.Battlefield, holder.transform);
				if (battlefield.Problem != null)
				{
					return null;
				}
				Rect drawn = battlefield.Area();
				int height = Mathf.Clamp(Mathf.RoundToInt(StillWidth * drawn.height / Mathf.Max(0.01f, drawn.width)), 16, MostStillHeight);
				Texture2D picture = battlefield.Picture(drawn, StillWidth, height, StudioTheme.Current.ColorOf("shade"));
				kept = new Still { Key = key, Picture = picture, Area = drawn };
				Built++;
				area = drawn;
				return picture;
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogWarning("STUDIO_ENCOUNTER the still of " + draft.Battlefield + " couldn't be made: " + exception.Message);
				return null;
			}
			finally
			{
				battlefield?.Dispose();
				UnityEngine.Object.DestroyImmediate(holder);
			}
		}

		/// <summary>Lets the kept still go.</summary>
		public static void Forget()
		{
			if (kept?.Picture != null)
			{
				UnityEngine.Object.DestroyImmediate(kept.Picture);
			}
			kept = null;
		}

		/// <summary>A mod's own battlefield's board.json, or null when it has none of the name.</summary>
		public static JSONNode OwnBoard(string modRoot, string battlefield)
		{
			string file = EncounterFiles.BoardPath(modRoot, battlefield);
			if (!File.Exists(file))
			{
				return null;
			}
			try
			{
				JSONNode read = CharacterJson.Read(File.ReadAllText(file));
				return CharacterJson.Missing(read) ? null : read;
			}
			catch (Exception exception) when (ModChange.IsFileProblem(exception))
			{
				return null;
			}
		}

		/// <summary>Where a spawn stands in the battlefield's space: its point, or its named position's, or null.</summary>
		public static Vector2? PointOf(JSONNode spawn, EncounterPlace place)
		{
			JSONNode position = spawn != null && spawn.IsObject && spawn.HasKey("position") ? spawn["position"] : null;
			if (position == null)
			{
				return null;
			}
			if (position.IsArray && position.Count == 2)
			{
				return new Vector2(position[0].AsFloat, position[1].AsFloat);
			}
			return position.IsString ? place.PositionOf(position.Value) : null;
		}

		/// <summary>Lays the view out under a parent: the still (or the plain board), the fight's marks over it, a click handed to the screen.</summary>
		public static RectTransform View(Transform parent, EncounterScreen screen, EncounterPlace place)
		{
			Texture2D still = StillOf(screen.Draft, place, out Rect area);
			RectTransform holder = Ui.Node("Place view", parent);
			float width = Mathf.Max(1f, area.width);
			float height = Mathf.Max(1f, area.height);
			float shown = Mathf.Min(ViewHeight * width / height, 980f);
			float shownWidth = shown;
			LayoutElement size = Ui.Size(holder, shown, shown * height / width);
			size.minHeight = shown * height / width;
			Image back = holder.gameObject.AddComponent<Image>();
			back.color = StudioTheme.Current.ColorOf("shade");
			holder.gameObject.AddComponent<RectMask2D>();
			if (still != null)
			{
				RectTransform drawn = Ui.Stretch(Ui.Node("Still", holder));
				RawImage image = drawn.gameObject.AddComponent<RawImage>();
				image.texture = still;
				image.raycastTarget = false;
			}
			PlaceClicks clicks = holder.gameObject.AddComponent<PlaceClicks>();
			clicks.Screen = screen;
			clicks.Area = area;
			Vector2 Anchor(Vector2 point) => new Vector2((point.x - area.xMin) / width, (point.y - area.yMin) / height);
			if (place.Layout != null)
			{
				Color faint = StudioTheme.Current.ColorOf("muted");
				faint.a = still == null ? 1f : 0.45f;
				foreach (Ironhide.Legends.View.Game.BoardLayout.Hex hex in place.Layout.hexes.Where(h => h.walkable))
				{
					bool painted = Painted(screen, hex.hex);
					Dot(holder, Anchor(hex.centre), painted ? StudioTheme.Current.ColorOf("accent") : faint, painted ? 14f : 7f, "Hex " + hex.hex.x + "," + hex.hex.y, null);
				}
			}
			foreach (KeyValuePair<string, Vector2> position in place.Positions)
			{
				Dot(holder, Anchor(position.Value), StudioTheme.Current.ColorOf("onBackgroundMuted"), 6f, "Position " + position.Key, null);
			}
			foreach (PlacedUnit hero in place.Units.Where(u => u.Hero && u.Variant == place.Variants.FirstOrDefault()))
			{
				Dot(holder, Anchor(hero.Point), StudioTheme.Current.ColorOf("slotStatus"), hero.Legend ? 20f : 16f, "Party place", null);
			}
			foreach ((StepPath path, JSONNode spawn, bool asleep) in screen.SpawnsShown())
			{
				Vector2? at = PointOf(spawn, place);
				if (!at.HasValue)
				{
					continue;
				}
				string arrival = FightWords.ArrivalOf(spawn);
				bool ally = FightWords.Text(spawn, "side") == "GoodSide";
				Color colour = arrival == "decorative" ? StudioTheme.Current.ColorOf("muted") : ally ? StudioTheme.Current.ColorOf("slotStatus") : StudioTheme.Current.ColorOf("error");
				bool picked = screen.PickedSpawn != null && screen.PickedSpawn.Same(path);
				string unit = screen.UnitName(FightWords.Text(spawn, "unit") ?? "");
				string label = arrival == "round" ? StudioText.Get("encounters.view.wave", ("unit", unit), ("round", (int)(FightWords.Number(spawn, "round") ?? 2))) : arrival == "held" ? StudioText.Get("encounters.view.held", ("unit", unit)) : unit;
				if (asleep)
				{
					double range = FightWords.Number(spawn, "wakeRange") ?? FightWords.WakeRange(screen.Draft.Json);
					float across = (float)(range * 2.0 + 1.0) * Ironhide.Legends.View.Game.ModBoards.HexWidth / width * shownWidth;
					Color ring = colour;
					ring.a = 0.12f;
					Dot(holder, Anchor(at.Value), ring, across, "Wake ring " + path, null);
				}
				Dot(holder, Anchor(at.Value), colour, picked ? 24f : asleep || arrival != "start" ? 14f : 18f, "Spawn " + path, label);
			}
			double[] bounds = FightWords.Bounds(screen.Draft.Json);
			if (bounds != null)
			{
				RectTransform box = Ui.Node("Camera box", holder);
				box.anchorMin = Anchor(new Vector2((float)bounds[0], (float)bounds[1]));
				box.anchorMax = Anchor(new Vector2((float)bounds[2], (float)bounds[3]));
				box.offsetMin = box.offsetMax = Vector2.zero;
				Outline(box, StudioTheme.Current.ColorOf("accent"));
			}
			UiAnchors.Register("encounter.view", holder);
			return holder;
		}

		private static bool Painted(EncounterScreen screen, Vector2Int hex)
		{
			return screen.AreaHexes().Contains(hex);
		}

		private static void Dot(RectTransform parent, Vector2 anchor, Color colour, float side, string name, string label)
		{
			RectTransform dot = Ui.Node(name, parent);
			dot.anchorMin = dot.anchorMax = anchor;
			dot.sizeDelta = new Vector2(side, side);
			Image image = dot.gameObject.AddComponent<Image>();
			image.sprite = MapBoard.Disc();
			image.color = colour;
			image.raycastTarget = false;
			if (string.IsNullOrEmpty(label))
			{
				return;
			}
			TextMeshProUGUI text = Ui.Text(dot, label, WordsUi.NoteSize - 2f, true, "onBackground", TextAlignmentOptions.Center);
			text.richText = false;
			text.raycastTarget = false;
			text.enableWordWrapping = false;
			RectTransform rect = text.rectTransform;
			rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
			rect.pivot = new Vector2(0.5f, 0f);
			rect.sizeDelta = new Vector2(220f, 24f);
			rect.anchoredPosition = new Vector2(0f, 2f);
		}

		private static void Outline(RectTransform box, Color colour)
		{
			foreach ((Vector2 min, Vector2 max) in new[] { (new Vector2(0f, 0f), new Vector2(1f, 0f)), (new Vector2(0f, 1f), new Vector2(1f, 1f)), (new Vector2(0f, 0f), new Vector2(0f, 1f)), (new Vector2(1f, 0f), new Vector2(1f, 1f)) })
			{
				RectTransform side = Ui.Node("Side", box);
				side.anchorMin = min;
				side.anchorMax = max;
				side.offsetMin = new Vector2(-1.5f, -1.5f);
				side.offsetMax = new Vector2(1.5f, 1.5f);
				Image line = side.gameObject.AddComponent<Image>();
				line.color = colour;
				line.raycastTarget = false;
			}
		}
	}

	/// <summary>Hands a click on the encounter screen's view of its place to the screen, as a point of the battlefield's space.</summary>
	public sealed class PlaceClicks : MonoBehaviour, IPointerClickHandler
	{
		/// <summary>The screen it hands clicks to.</summary>
		public EncounterScreen Screen;

		/// <summary>The area of the battlefield the view shows.</summary>
		public Rect Area;

		/// <summary>Turns the click into a point of the battlefield and hands it on.</summary>
		public void OnPointerClick(PointerEventData data)
		{
			RectTransform rect = (RectTransform)transform;
			if (Screen == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, data.position, data.pressEventCamera, out Vector2 local))
			{
				return;
			}
			Vector2 normal = new Vector2((local.x - rect.rect.xMin) / Mathf.Max(1f, rect.rect.width), (local.y - rect.rect.yMin) / Mathf.Max(1f, rect.rect.height));
			Screen.ClickPlace(new Vector2(Area.xMin + normal.x * Area.width, Area.yMin + normal.y * Area.height));
		}
	}
}
