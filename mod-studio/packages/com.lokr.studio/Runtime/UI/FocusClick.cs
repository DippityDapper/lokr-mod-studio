using UnityEngine;
using UnityEngine.EventSystems;

namespace Lokr.Studio
{
	/// <summary>Gives back the click that brings the program's window forward (C10-01): Unity's Linux player drops a press, and its release, that reaches it with its window's focus (a window manager gives the focus on the press, so the first click on Mod Studio from the game or another program did nothing, and a hands lane met it whenever its focus and press fell in one frame). So while the window is in the background, and for a moment after it comes forward, it reads the mouse from the X server itself (X11Pointer, a round trip a frame, never while the window is in front and settled; a click quicker than a frame comes from XInput's raw button events), and a press and release on the window that came with the focus (waiting up to FocusWaitSeconds for it, and a frame after it so Unity's input has had the press if it kept it), that the event system never got, is clicked where it was released (StudioInput); each is logged (STUDIO_CLICK). A click quicker than a frame counts as pressed in the frame its raw press was read (X11Pointer.PressedReadsAgo: a window manager's grab can swallow its release, known only a read later), and keys pressed while a click is decided, or in the first frames after the window comes forward (HoldsKeys), are held for the field it gives the keyboard to (Deciding). After the window comes forward the event system also goes by the X server's pointer until Unity's own moves (Unity doesn't follow a pointer that came over the window in the background, so a press without a move would land where the pointer was before). The pointer moving over the window in the background counts as input for the frame rate (StudioFrames.Hovered), so a quick click is read in time.</summary>
	[DefaultExecutionOrder(-2500)]
	public sealed class FocusClick : MonoBehaviour
	{
		/// <summary>How long after the window comes forward the X server's mouse is still read, in seconds (a click that came with the focus ends well within it).</summary>
		public const float AfterFocusSeconds = 1.5f;

		/// <summary>How long a click seen on the window waits for the focus to come with it, in seconds (the X server's raw events, and the pointer, can be read a frame or two before Unity's own input has the focus).</summary>
		public const float FocusWaitSeconds = 0.5f;

		/// <summary>For how many frames after the one the window comes forward in the keys are held even before a click that came with it is seen (a quick click's raw press is read a frame or two late, and a key pressed right after it, End, went to no field).</summary>
		public const int FocusHoldFrames = 2;

		private X11Pointer pointer;

		private StudioInput input;

		private int focusFrame = -100;

		private float focusAt = -100f;

		private bool held;

		private int pressFrame;

		private Vector2 pressAt;

		private bool pressOver;

		private bool unityPressed;

		private int releaseFrame = -1;

		private float releaseTime;

		private Vector2 releaseAt;

		private Vector2 lastAt;

		/// <summary>Whether a press that may have come with the window's focus is still being decided (held, or released and not yet given back or let go): meanwhile the keys pressed are held for the field the click gives the keyboard to (StudioTextField.HoldKeys), not taken by the one that had it.</summary>
		public static bool Deciding { get; private set; }

		/// <summary>Whether a press and release the X server saw is one to click: the window is in front now, it came forward with the press (no earlier than the frame before the press was seen), the press was on the window, the event system never got it, and it didn't move further than a drag starts.</summary>
		public static bool Gives(bool focusedNow, int focusFrame, int pressFrame, bool pressOver, bool unityPressed, Vector2 pressAt, Vector2 releaseAt, float slop)
		{
			return focusedNow && focusFrame >= pressFrame - 1 && pressOver && !unityPressed && (releaseAt - pressAt).magnitude <= slop;
		}

		/// <summary>Whether a click seen on the window is decided this frame: a frame after its release, once the window has been in front for a frame (Unity's input has then had the press if it kept it), or once it waited FocusWaitSeconds (then it stays unclicked unless the window is in front).</summary>
		public static bool Decides(int frame, int releaseFrame, bool focused, int focusFrame, float sinceRelease)
		{
			return frame > releaseFrame && (focused && frame > focusFrame || sinceRelease >= FocusWaitSeconds);
		}

		/// <summary>Whether the keys pressed this frame are held for the field a click gives the keyboard to: a press is held or a release waits to be decided, or, in front, the window came forward no more than FocusHoldFrames ago (F12-03: the click that brought it is read late).</summary>
		public static bool HoldsKeys(bool pressHeld, bool releaseWaiting, bool focused, int frame, int focusFrame)
		{
			return pressHeld || releaseWaiting || focused && frame - focusFrame <= FocusHoldFrames;
		}

		/// <summary>The input module's input that clicks given back go through (StudioApp gives it).</summary>
		public void Use(StudioInput into)
		{
			input = into;
		}

		private void Start()
		{
			pointer = X11Pointer.Open();
			if (pointer == null)
			{
				enabled = false;
			}
		}

		private void OnDestroy()
		{
			pointer?.Dispose();
			pointer = null;
		}

		private void OnApplicationFocus(bool focus)
		{
			if (focus)
			{
				focusFrame = Time.frameCount;
				focusAt = Time.realtimeSinceStartup;
				if (input != null)
				{
					input.Focused();
				}
			}
		}

		private void Update()
		{
			EventSystem events = EventSystem.current;
			bool eventsPress = Input.GetMouseButtonDown(0) && events != null && events.isFocused;
			if ((held || releaseFrame >= 0) && eventsPress)
			{
				unityPressed = true;
			}
			bool focused = Application.isFocused;
			if (releaseFrame >= 0 && Decides(Time.frameCount, releaseFrame, focused, focusFrame, Time.realtimeSinceStartup - releaseTime))
			{
				releaseFrame = -1;
				float slop = events != null ? events.pixelDragThreshold : 10f;
				if (input != null && Gives(focused, focusFrame, pressFrame, pressOver, unityPressed || eventsPress, pressAt, releaseAt, slop))
				{
					Debug.Log("STUDIO_CLICK gave back the click that brought the window forward, at " + releaseAt.x.ToString("F0") + "," + releaseAt.y.ToString("F0") + " (Unity's input dropped it with the focus)");
					StudioFrames.Wake();
					input.Click(releaseAt);
				}
			}
			if (!focused || held || Time.realtimeSinceStartup - focusAt < AfterFocusSeconds)
			{
				Read(focused, eventsPress);
			}
			else
			{
				pointer?.Skip();
			}
			Deciding = HoldsKeys(held, releaseFrame >= 0, focused, Time.frameCount, focusFrame);
			if (Deciding && focused)
			{
				StudioTextField.HoldKeys();
			}
		}

		private void OnDisable()
		{
			Deciding = false;
		}

		/// <summary>Reads the X server's mouse once and follows its left button.</summary>
		private void Read(bool focused, bool eventsPress)
		{
			if (pointer == null || !pointer.Read(out Vector2 at, out bool down, out bool over, out bool quick, out int quickPressedReadsAgo))
			{
				return;
			}
			if (!focused && over && at != lastAt)
			{
				StudioFrames.Hovered();
			}
			if (focused && input != null)
			{
				input.Follow(at);
			}
			lastAt = at;
			if (down && !held)
			{
				releaseFrame = -1;
				held = true;
				pressFrame = Time.frameCount;
				pressAt = at;
				pressOver = over;
				unityPressed = eventsPress;
			}
			else if (!down && held)
			{
				held = false;
				releaseFrame = Time.frameCount;
				releaseTime = Time.realtimeSinceStartup;
				releaseAt = at;
			}
			else if (quick && !held)
			{
				pressFrame = Time.frameCount - quickPressedReadsAgo;
				pressAt = at;
				pressOver = over;
				unityPressed = eventsPress;
				releaseFrame = Time.frameCount;
				releaseTime = Time.realtimeSinceStartup;
				releaseAt = at;
			}
		}
	}
}
