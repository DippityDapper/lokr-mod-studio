using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Lokr.Studio
{
	/// <summary>The program's text field (TMP's, Ui.TextField and the screens' own make it): one of several lines shows whole lines (its text area cut to a whole number of its lines, the wheel scrolling by whole lines), so a text scrolled inside it never shows a sliver of the line above at its top (WholeLines); a letter typed while the Control key is still reported held but no longer down (typing straight after ctrl+a, faster than the system tells the key went up) comes as the letter's control character, or with Control still in its modifiers; it is typed as the letter instead of being lost (an "a" not taken for ctrl+a again), and a control character of a real Control shortcut the field has no use for (ctrl+b, ctrl+s) is dropped rather than typed invisibly into the text. A key is taken as typed after Control went up when the field saw Control's key go up before it in the same batch of keys (Released). Each frame's keys are first put back as they were pressed (Untangled: Unity's Linux player hands a frame's characters to its first key-downs, so End and a letter in one frame lost the End); keys pressed in the frame of the click that gives the field the keyboard (before it takes them, a frame later on its own), and keys held while a click that came with the window's focus is decided (FocusClick, HoldKeys), go to the field that click gives the keyboard to (L11-02).</summary>
	public class StudioTextField : TMP_InputField
	{
		private static readonly FieldInfo WasCanceled = typeof(TMP_InputField).GetField("m_WasCanceled", BindingFlags.NonPublic | BindingFlags.Instance);

		private static readonly FieldInfo UpdateRequired = typeof(TMP_InputField).GetField("m_IsTextComponentUpdateRequired", BindingFlags.NonPublic | BindingFlags.Instance);

		private static readonly FieldInfo CompositionActive = typeof(TMP_InputField).GetField("m_IsCompositionActive", BindingFlags.NonPublic | BindingFlags.Instance);

		/// <summary>Keys above 255 whose key-down a character typed after it in the same frame can take on Unity's Linux player (its key code then made the character's): the arrows, Insert, Home, End, Page Up and Down, and the modifier keys.</summary>
		public static readonly KeyCode[] Wide =
		{
			KeyCode.UpArrow, KeyCode.DownArrow, KeyCode.RightArrow, KeyCode.LeftArrow, KeyCode.Insert, KeyCode.Home, KeyCode.End, KeyCode.PageUp, KeyCode.PageDown,
			KeyCode.LeftShift, KeyCode.RightShift, KeyCode.LeftControl, KeyCode.RightControl, KeyCode.LeftAlt, KeyCode.RightAlt, KeyCode.LeftCommand, KeyCode.RightCommand, KeyCode.AltGr,
		};

		/// <summary>How many frames after the last frame keys were held (HoldKeys: the click decided then) a field may still take them before they are let go unused.</summary>
		public const int HeldFrames = 2;

		private static readonly List<Event> held = new List<Event>();

		private static int heldFrame = -100;

		private readonly Event processing = new Event();

		private float builtBottom = float.NaN;

		private int pressedFrame = -1;

		/// <summary>Whether its edit is ending now (Enter or Escape: its submit and end of edit being sent), so what they lay out again doesn't give it the keyboard back (FieldTab.Keep).</summary>
		public bool Ending { get; private set; }

		/// <summary>Whether a key is a Control (or Command) key.</summary>
		public static bool IsControl(KeyCode key)
		{
			return key == KeyCode.LeftControl || key == KeyCode.RightControl || key == KeyCode.LeftCommand || key == KeyCode.RightCommand;
		}

		/// <summary>Whether a key below 256 types nothing, its key-down coming without a character on Unity's Linux player, or with its own control character (SilentCharacter): Backspace, Tab, Escape, Delete.</summary>
		public static bool Silent(KeyCode key)
		{
			return key == KeyCode.Backspace || key == KeyCode.Tab || key == KeyCode.Escape || key == KeyCode.Delete;
		}

		/// <summary>Whether a character is a Silent key's own (Backspace's, Tab's, Escape's, Delete's), which Unity's Linux player sometimes sends with the key: it types nothing, so Untangled doesn't count it as a typed character.</summary>
		public static bool SilentCharacter(char character)
		{
			return character == '\b' || character == '\t' || character == (char)27 || character == (char)127;
		}

		/// <summary>Whether a key is one of the Wide keys.</summary>
		public static bool IsWide(KeyCode key)
		{
			return Array.IndexOf(Wide, key) >= 0;
		}

		/// <summary>A key pressed after Control's key went up in the same batch of keys, made as it was typed: Control (and Command) taken out of its modifiers, a letter's control character made the letter (upper case with Shift).</summary>
		public static void Released(Event key)
		{
			key.modifiers &= ~(EventModifiers.Control | EventModifiers.Command);
			key.character = Typed(key.character, false, (key.modifiers & EventModifiers.Shift) != 0);
		}

		/// <summary>One frame's events as they were pressed (wentDown: the keys Unity's input says went down in that frame). Unity's Linux player gives each character typed in a frame to the frame's first key-downs in turn, whatever their keys: End and a letter in one frame came as the letter on End's key-down (its key code made the letter's) and nothing on the letter's own, so the field lost End and typed the letter over its selection; Backspace and a letter kept Backspace and lost the letter; ctrl+a and 14.286 in one long frame (a busy stage) came as 1 on Control's key-down and 4 on ctrl+a's, so the 1 was typed, ctrl+a selected it and .286 replaced it. This gives each character back to its own key's key-down and each key that types nothing (a Silent key, a Wide key, a Control or Command shortcut: Shortcut) its key-down without one (a Silent key's own control character, which it sometimes carries, not counted as typed: End, Backspace and a letter in one frame lost End and the letter, F12-03), a Wide key that lost its key code getting it back (on the key-down before its key-up in the frame, else on the first that can be it; a Wide key pressed twice in the frame, the second taken, is found by the count when it is the frame's only one), a shortcut keeping its key and modifiers so the field still does it. A frame with Alt held, or whose keys it can't account for, is left as it came.</summary>
		public static List<Event> Untangled(List<Event> batch, Func<KeyCode, bool> wentDown)
		{
			List<int> downs = new List<int>();
			List<char> characters = new List<char>();
			for (int i = 0; i < batch.Count; i++)
			{
				Event key = batch[i];
				if (key.rawType != EventType.KeyDown)
				{
					continue;
				}
				if ((key.modifiers & EventModifiers.Alt) != 0)
				{
					return batch;
				}
				downs.Add(i);
				if (key.character != '\0' && !SilentCharacter(key.character))
				{
					characters.Add(key.character);
				}
			}
			if (characters.Count == 0 || downs.Count < 2 || wentDown == null)
			{
				return batch;
			}
			List<KeyCode> lost = Wide.Where(k => wentDown(k) && !downs.Any(i => batch[i].keyCode == k)).ToList();
			int shortcuts = downs.Count(i => Shortcut(batch[i]) && !Takeable(batch[i], null));
			int typeless = downs.Count(i => Silent(batch[i].keyCode) || IsWide(batch[i].keyCode)) + lost.Count + shortcuts;
			int missing = downs.Count - typeless - characters.Count;
			List<KeyCode> wideDown = Wide.Where(wentDown).ToList();
			if (missing > 0 && wideDown.Count == 1)
			{
				lost.AddRange(Enumerable.Repeat(wideDown[0], missing));
				typeless += missing;
			}
			bool silentTook = downs.Any(i => Silent(batch[i].keyCode) && batch[i].character != '\0' && !SilentCharacter(batch[i].character));
			bool shortcutTook = downs.Any(i => Shortcut(batch[i]) && !Takeable(batch[i], null) && batch[i].character != '\0' && !SilentCharacter(batch[i].character));
			if (lost.Count == 0 && !silentTook && !shortcutTook || downs.Count - typeless != characters.Count)
			{
				return batch;
			}
			KeyCode?[] given = new KeyCode?[downs.Count];
			foreach (KeyCode key in lost.OrderBy(k => UpAt(batch, k)))
			{
				int up = UpAt(batch, key);
				int pick = -1;
				for (int j = 0; j < downs.Count; j++)
				{
					if (!Takeable(batch[downs[j]], given[j]))
					{
						continue;
					}
					if (pick < 0 || downs[j] < up && up != int.MaxValue)
					{
						pick = j;
					}
				}
				if (pick < 0)
				{
					return batch;
				}
				given[pick] = key;
			}
			for (int j = 0; j < downs.Count; j++)
			{
				if (!given[j].HasValue && Shortcut(batch[downs[j]]) && Takeable(batch[downs[j]], null))
				{
					return batch;
				}
			}
			List<Event> pressed = new List<Event>(batch.Count);
			int next = 0;
			int slot = 0;
			foreach (Event key in batch)
			{
				if (key.rawType != EventType.KeyDown)
				{
					pressed.Add(key);
					continue;
				}
				Event made = new Event(key);
				KeyCode? own = given[slot++];
				if (own.HasValue)
				{
					made.keyCode = own.Value;
					made.character = '\0';
				}
				else if (Silent(key.keyCode) || IsWide(key.keyCode) || Shortcut(key))
				{
					made.character = '\0';
				}
				else
				{
					made.character = characters[next++];
				}
				pressed.Add(made);
			}
			return pressed;
		}

		/// <summary>Whether a key-down is a Control or Command shortcut (ctrl+a, cmd+c), which types nothing: Control or Command held, its key neither a Silent nor a Wide one.</summary>
		public static bool Shortcut(Event key)
		{
			return (key.modifiers & (EventModifiers.Control | EventModifiers.Command)) != 0 && !Silent(key.keyCode) && !IsWide(key.keyCode);
		}

		/// <summary>Where a key's key-up is in a frame's events, or past their end without one.</summary>
		private static int UpAt(List<Event> batch, KeyCode key)
		{
			int at = batch.FindIndex(e => e.rawType == EventType.KeyUp && e.keyCode == key);
			return at < 0 ? int.MaxValue : at;
		}

		/// <summary>Whether a key-down can be one whose Wide key's code a character took: it carries a character, its key code is that character's, and no lost key was given it yet.</summary>
		private static bool Takeable(Event key, KeyCode? given)
		{
			return !given.HasValue && key.character != '\0' && !Silent(key.keyCode) && (int)key.keyCode == key.character;
		}

		/// <summary>This frame's key events, put back as pressed (Untangled), popped and held for the field the click being decided gives the keyboard to (FocusClick, a press that came with the window's focus: the field that had the keyboard before must not take them); keys held before and not taken within HeldFrames are let go first.</summary>
		public static void HoldKeys()
		{
			if (Time.frameCount - heldFrame > HeldFrames)
			{
				held.Clear();
			}
			heldFrame = Time.frameCount;
			List<Event> frame = new List<Event>();
			Event popped = new Event();
			while (Event.PopEvent(popped))
			{
				if (popped.rawType == EventType.KeyDown || popped.rawType == EventType.KeyUp)
				{
					frame.Add(new Event(popped));
				}
			}
			if (frame.Count > 0)
			{
				held.AddRange(Untangled(frame, Input.GetKeyDown));
			}
		}

		/// <summary>The keys held (HoldKeys) taken for a field, emptied; none once HeldFrames have passed since they were held.</summary>
		private static List<Event> TakeHeld()
		{
			List<Event> taken = held.Count > 0 && Time.frameCount - heldFrame <= HeldFrames ? new List<Event>(held) : new List<Event>();
			held.Clear();
			return taken;
		}

		/// <summary>The keys of this frame, as TMP's own field takes them (keys held for it first, unless a click that came with the window's focus is still being decided), put back as pressed (Untangled), and a key pressed after Control's key went up earlier in the same batch taken as typed without Control (Released); TMP's own handling when its fields can't be reached.</summary>
		public override void OnUpdateSelected(BaseEventData eventData)
		{
			if (!isFocused || WasCanceled == null || UpdateRequired == null || CompositionActive == null)
			{
				base.OnUpdateSelected(eventData);
				return;
			}
			List<Event> keys = FocusClick.Deciding ? new List<Event>() : TakeHeld();
			keys.AddRange(Untangled(Popped(false), Input.GetKeyDown));
			Take(keys);
			eventData.Use();
		}

		/// <summary>The events left in this frame's queue, popped (copies); afterPress: only those after its last mouse press, when it has one.</summary>
		private List<Event> Popped(bool afterPress)
		{
			List<Event> events = new List<Event>();
			while (Event.PopEvent(processing))
			{
				if (afterPress && processing.rawType == EventType.MouseDown)
				{
					events.Clear();
					continue;
				}
				events.Add(new Event(processing));
			}
			return events;
		}

		/// <summary>Takes key events as TMP's own field does (a key pressed after Control's key went up earlier among them typed without Control, Released).</summary>
		private void Take(List<Event> events)
		{
			bool typed = false;
			bool released = false;
			foreach (Event key in events)
			{
				if (!isFocused)
				{
					break;
				}
				if (IsControl(key.keyCode))
				{
					released = key.rawType == EventType.KeyUp || released && key.rawType != EventType.KeyDown;
				}
				switch (key.rawType)
				{
					case EventType.KeyDown:
						typed = true;
						if ((bool)CompositionActive.GetValue(this) && Input.compositionString.Length == 0 && key.character == '\0' && key.modifiers == EventModifiers.None)
						{
							break;
						}
						if (released && !IsControl(key.keyCode))
						{
							Released(key);
						}
						if (Intercept(key))
						{
							UpdateRequired.SetValue(this, true);
							UpdateLabel();
							break;
						}
						if (KeyPressed(key) == EditState.Finish)
						{
							Ending = true;
							try
							{
								if (!(bool)WasCanceled.GetValue(this))
								{
									SendOnSubmit();
								}
								DeactivateInputField();
							}
							finally
							{
								Ending = false;
							}
						}
						else
						{
							UpdateRequired.SetValue(this, true);
							UpdateLabel();
						}
						break;
					case EventType.ValidateCommand:
					case EventType.ExecuteCommand:
						if (key.commandName == "SelectAll")
						{
							SelectAll();
							typed = true;
						}
						break;
				}
			}
			if (typed)
			{
				UpdateLabel();
			}
		}

		/// <summary>A key pressed in the field (after the fixes above), before TMP's own field takes it: true when the field used it itself (Tab and Shift+Tab moving to the next field, FieldTab; a code box's Tab, Enter, brackets, its own Undo), so TMP doesn't; false leaves it to TMP.</summary>
		protected virtual bool Intercept(Event key)
		{
			return FieldTab.Key(this, key);
		}

		/// <summary>A press on the field: noted, so the keys pressed after it in the same frame go to it once it takes the keyboard (LateUpdate).</summary>
		public override void OnPointerDown(PointerEventData eventData)
		{
			pressedFrame = Time.frameCount;
			base.OnPointerDown(eventData);
		}

		/// <summary>The mouse wheel over the field: a field of several lines whose text is taller than it scrolls its lines; otherwise (one line, the text fits, or already at its top or bottom that way) the wheel goes on to what it is in, so a scrolling column still scrolls with the pointer over a field (TMP's own field of several lines kept the wheel to itself).</summary>
		public override void OnScroll(PointerEventData eventData)
		{
			if (lineType != LineType.SingleLine && textComponent != null && textViewport != null && Scrolls(eventData.scrollDelta.y))
			{
				base.OnScroll(eventData);
				ToWholeLine();
				return;
			}
			if (transform.parent != null)
			{
				ExecuteEvents.ExecuteHierarchy(transform.parent.gameObject, eventData, ExecuteEvents.scrollHandler);
			}
		}

		/// <summary>Keeps a field of several lines showing whole lines (WholeLines) after TMP's own work of the frame; in the frame a press gave the field the keyboard, takes the keys held for it (HoldKeys) and those pressed after the press in the frame (a click given back has no press in the queue: all of the frame's), which TMP would only have read a frame later and so lost.</summary>
		protected override void LateUpdate()
		{
			bool before = isFocused;
			base.LateUpdate();
			if (isFocused && !before && pressedFrame == Time.frameCount && WasCanceled != null && UpdateRequired != null && CompositionActive != null)
			{
				List<Event> keys = TakeHeld();
				keys.AddRange(Untangled(Popped(true), Input.GetKeyDown));
				Take(keys);
			}
			if (lineType != LineType.SingleLine)
			{
				WholeLines();
			}
		}

		/// <summary>The height of the first of a text's lines and the step from one line to the next, in its font and size.</summary>
		public static (float first, float pitch) LineSizes(TMP_Text text)
		{
			float first = text.GetPreferredValues("Ag", 10000f, 0f).y;
			return (first, Mathf.Max(1f, text.GetPreferredValues("Ag\nAg", 10000f, 0f).y - first));
		}

		/// <summary>The height of the most whole lines of a text that fit a height (at least one).</summary>
		public static float WholeLinesIn(TMP_Text text, float height)
		{
			(float first, float pitch) = LineSizes(text);
			int lines = Mathf.Max(1, Mathf.FloorToInt((height - first) / pitch + 0.001f) + 1);
			return first + (lines - 1) * pitch;
		}

		/// <summary>Cuts the text area of a field of several lines down to a whole number of its lines (the rest of its room kept under them; its bottom inset as built otherwise), so TMP, which keeps the caret's line at the area's bottom edge, starts the area at a line's top; true when it changed.</summary>
		public bool WholeLines()
		{
			RectTransform view = textViewport;
			if (view == null || textComponent == null || !(view.parent is RectTransform))
			{
				return false;
			}
			if (float.IsNaN(builtBottom))
			{
				builtBottom = view.offsetMin.y;
			}
			float room = view.rect.height + view.offsetMin.y - builtBottom;
			if (room <= 1f)
			{
				return false;
			}
			float bottom = builtBottom + room - WholeLinesIn(textComponent, room);
			if (Mathf.Abs(bottom - view.offsetMin.y) < 0.01f)
			{
				return false;
			}
			view.offsetMin = new Vector2(view.offsetMin.x, bottom);
			if (isFocused)
			{
				ForceLabelUpdate();
			}
			return true;
		}

		/// <summary>Moves the text scrolled inside the field to the nearest line's top (between its first line and its last line at the bottom).</summary>
		private void ToWholeLine()
		{
			TMP_Text text = textComponent;
			if (text == null || textViewport == null || text.textInfo == null || text.textInfo.lineCount == 0)
			{
				return;
			}
			float pitch = LineSizes(text).pitch;
			float most = Mathf.Max(0f, text.preferredHeight - textViewport.rect.height);
			float scrolled = text.textInfo.lineInfo[0].ascender - textViewport.rect.yMax + text.rectTransform.anchoredPosition.y;
			float snapped = Mathf.Clamp(Mathf.Round(scrolled / pitch) * pitch, 0f, most);
			text.rectTransform.anchoredPosition += new Vector2(0f, snapped - scrolled);
		}

		/// <summary>Whether the field's lines can scroll the way the wheel turned (up for a positive turn): its text taller than it and not already at that end.</summary>
		private bool Scrolls(float turn)
		{
			float room = textComponent.preferredHeight - textViewport.rect.height;
			if (room <= 0.5f || textComponent.textInfo == null || textComponent.textInfo.lineCount == 0)
			{
				return false;
			}
			float scrolled = textComponent.textInfo.lineInfo[0].ascender - textViewport.rect.yMax + textComponent.rectTransform.anchoredPosition.y;
			return turn > 0f ? scrolled > 1f : scrolled < room - 1f;
		}

		/// <summary>The character to type for one the field was given: a letter's control character as the letter when Control is up (upper case with Shift held), nothing for it when Control is down, any other character as it is.</summary>
		public static char Typed(char input, bool control, bool shift)
		{
			if (input < '\u0001' || input > '\u001a' || input == '\t' || input == '\n' || input == '\v' || input == '\r')
			{
				return input;
			}
			if (control)
			{
				return '\0';
			}
			char letter = (char)('a' + input - 1);
			return shift ? char.ToUpperInvariant(letter) : letter;
		}

		/// <summary>Types a character, a stray control character first made the letter it stands for (Typed).</summary>
		protected override void Append(char input)
		{
			bool control = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) || Input.GetKey(KeyCode.LeftCommand) || Input.GetKey(KeyCode.RightCommand);
			bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
			char typed = Typed(input, control, shift);
			if (typed != '\0')
			{
				base.Append(typed);
			}
		}
	}
}
