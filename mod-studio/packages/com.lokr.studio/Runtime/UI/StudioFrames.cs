using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;

namespace Lokr.Studio
{
	/// <summary>How often the program draws: ActiveRate while the modder does something (input in the last AwakeSeconds; in the background, the pointer moving over the window, Hovered) or something moves (Wake: a stage's animation, effect or number, a chip's pulse, the quick fight, the game's link talking) or a text field has the keyboard in front (Typing: keys typed quickly then fall in frames of their own), IdleRate otherwise and whenever its window is in the background without the pointer moving over it (the modder in the game), then drawn only every IdleDrawEvery frames, so a window left alone doesn't keep the computer's cores busy (each change logged, STUDIO_FRAMES); vertical sync is off, as the frame rate cap only holds without it and a virtual display or a desktop without sync would otherwise draw as fast as it can.</summary>
	public sealed class StudioFrames : MonoBehaviour
	{
		/// <summary>Frames a second while something happens.</summary>
		public const int ActiveRate = 60;

		/// <summary>Frames a second while nothing happens (a looping idle animation still moves, more coarsely).</summary>
		public const int IdleRate = 20;

		/// <summary>At IdleRate, the window (and the stages, which draw only on frames that are shown) is drawn every this many frames: the input is still read at IdleRate, so a click or a key wakes it at once.</summary>
		public const int IdleDrawEvery = 2;

		/// <summary>How long after the last input or Wake the program stays at ActiveRate, in seconds.</summary>
		public const float AwakeSeconds = 2f;

		private static float awakeUntil;

		private static float hoveredUntil;

		private Vector3 lastMouse;

		/// <summary>Whether the program draws at IdleRate now.</summary>
		public static bool Idle => Time.realtimeSinceStartup >= awakeUntil;

		/// <summary>Whether the pointer moved over the window in the background in the last AwakeSeconds.</summary>
		public static bool HoveredNow => Time.realtimeSinceStartup < hoveredUntil;

		/// <summary>Whether a text field has the keyboard (selected and focused).</summary>
		public static bool Typing
		{
			get
			{
				EventSystem events = EventSystem.current;
				GameObject chosen = events != null ? events.currentSelectedGameObject : null;
				TMP_InputField field = chosen != null ? chosen.GetComponent<TMP_InputField>() : null;
				return field != null && field.isFocused;
			}
		}

		/// <summary>The frame rate: ActiveRate in front while something happens or a text field has the keyboard (F12-03: at IdleRate a frame is 50 ms, and keys typed in one frame came tangled), and in the background while the pointer moves over the window (a click on it is coming, FocusClick reads it); IdleRate otherwise.</summary>
		public static int RateFor(bool idle, bool focused, bool hovered, bool typing = false)
		{
			return (focused ? !idle || typing : hovered) ? ActiveRate : IdleRate;
		}

		/// <summary>The pointer moved over the window while it is in the background: ActiveRate for AwakeSeconds, as input in front would.</summary>
		public static void Hovered()
		{
			hoveredUntil = Time.realtimeSinceStartup + AwakeSeconds;
		}

		/// <summary>Keeps the program at ActiveRate for at least these seconds from now (something is moving or about to).</summary>
		public static void Wake(float seconds = AwakeSeconds)
		{
			awakeUntil = Mathf.Max(awakeUntil, Time.realtimeSinceStartup + seconds);
		}

		/// <summary>Runs work that holds its frame (a save that reads the mod again) once what was just put on screen has been drawn and shown: in Play mode on the frame after the next drawn one (the program woken), so a click shows its words at once rather than after the work; at once outside Play mode (tests) or without an active host to run it on.</summary>
		public static void AfterDrawn(MonoBehaviour host, Action work)
		{
			if (work == null)
			{
				return;
			}
			if (!Application.isPlaying || host == null || !host.isActiveAndEnabled)
			{
				work();
				return;
			}
			Wake();
			host.StartCoroutine(Drawn(work));
		}

		/// <summary>Waits for the end of a frame that is drawn, then a frame more (the drawn one shown), and runs the work.</summary>
		private static IEnumerator Drawn(Action work)
		{
			bool drawn = false;
			while (!drawn)
			{
				drawn = OnDemandRendering.willCurrentFrameRender;
				yield return new WaitForEndOfFrame();
			}
			yield return null;
			work();
		}

		private void Awake()
		{
			QualitySettings.vSyncCount = 0;
			Application.targetFrameRate = ActiveRate;
			lastMouse = Input.mousePosition;
			Wake();
		}

		private void Update()
		{
			Vector3 mouse = Input.mousePosition;
			if (Input.anyKey || Input.anyKeyDown || Input.mouseScrollDelta != Vector2.zero || mouse != lastMouse || Input.compositionString.Length > 0)
			{
				Wake();
			}
			lastMouse = mouse;
			bool typing = Application.isFocused && Typing;
			int rate = RateFor(Idle, Application.isFocused, HoveredNow, typing);
			if (Application.targetFrameRate != rate)
			{
				Application.targetFrameRate = rate;
				OnDemandRendering.renderFrameInterval = rate == IdleRate ? IdleDrawEvery : 1;
				Debug.Log("STUDIO_FRAMES " + rate + " a second" + (rate == IdleRate ? ", drawn every " + IdleDrawEvery + (Application.isFocused ? ": nothing happening" : ": in the background") : typing && Idle ? ": a text field has the keyboard" : ""));
			}
		}
	}
}
