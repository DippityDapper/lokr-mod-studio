using UnityEngine;
using UnityEngine.EventSystems;

namespace Lokr.Studio
{
	/// <summary>The event system's input (its input module's inputOverride): Unity's own, but for two things after the window comes forward (FocusClick): the pointer is where the X server has it until Unity's own pointer moves (Unity doesn't follow a pointer that came over its window while the window was in the background, so a press without a move after would land where the pointer was before, on nothing or on another button), and a click given back is pressed and released in one frame at its place, which the input module then clicks as any other.</summary>
	public sealed class StudioInput : BaseInput
	{
		private int clickFrame = -1;

		private Vector2 clickAt;

		private bool following;

		private bool known;

		private Vector2 knownAt;

		private Vector3 unityAtFocus;

		/// <summary>The StudioInput of an event system's object (added when it has none), made the input of each input module there; returns it.</summary>
		public static StudioInput On(GameObject events)
		{
			StudioInput input = events.GetComponent<StudioInput>();
			if (input == null)
			{
				input = events.AddComponent<StudioInput>();
			}
			foreach (BaseInputModule module in events.GetComponents<BaseInputModule>())
			{
				module.inputOverride = input;
			}
			return input;
		}

		/// <summary>Whether a frame is the one a click given back is pressed and released in.</summary>
		public static bool Clicks(int frame, int clickFrame)
		{
			return clickFrame >= 0 && frame == clickFrame;
		}

		/// <summary>The pointer the event system goes by: the X server's from the window coming forward until Unity's own moves, else Unity's.</summary>
		public static Vector2 PointerFor(bool following, bool known, Vector2 knownAt, Vector2 unity)
		{
			return following && known ? knownAt : unity;
		}

		/// <summary>The event system's pointer now (its input module's input), or Unity's when there is none.</summary>
		public static Vector2 Pointer()
		{
			BaseInputModule module = EventSystem.current != null ? EventSystem.current.currentInputModule : null;
			return module != null && module.input != null ? module.input.mousePosition : (Vector2)Input.mousePosition;
		}

		/// <summary>The window came forward: Unity's pointer counts again only once it moves, and until then the X server's is used (Follow).</summary>
		public void Focused()
		{
			following = true;
			known = false;
			unityAtFocus = Input.mousePosition;
		}

		/// <summary>Where the X server has the pointer now (Unity's screen pixels).</summary>
		public void Follow(Vector2 at)
		{
			known = true;
			knownAt = at;
		}

		/// <summary>Gives the input module a click at a screen point (Unity's screen pixels) in this frame, the pointer there until Unity's own moves.</summary>
		public void Click(Vector2 at)
		{
			clickFrame = Time.frameCount;
			clickAt = at;
			if (!following)
			{
				following = true;
				unityAtFocus = Input.mousePosition;
			}
			Follow(at);
		}

		/// <summary>The pointer: the X server's after the window came forward until Unity's own moves (PointerFor), else Unity's.</summary>
		public override Vector2 mousePosition
		{
			get
			{
				if (following && Input.mousePosition != unityAtFocus)
				{
					following = false;
				}
				return Clicks(Time.frameCount, clickFrame) ? clickAt : PointerFor(following, known, knownAt, Input.mousePosition);
			}
		}

		/// <summary>Whether there is a mouse: Unity's answer, and always in the frame of a click given back.</summary>
		public override bool mousePresent => Clicks(Time.frameCount, clickFrame) || base.mousePresent;

		/// <summary>Pressed this frame: Unity's, or the click given back.</summary>
		public override bool GetMouseButtonDown(int button)
		{
			return button == 0 && Clicks(Time.frameCount, clickFrame) || base.GetMouseButtonDown(button);
		}

		/// <summary>Released this frame: Unity's, or the click given back.</summary>
		public override bool GetMouseButtonUp(int button)
		{
			return button == 0 && Clicks(Time.frameCount, clickFrame) || base.GetMouseButtonUp(button);
		}

		/// <summary>Held: Unity's, never in the frame of a click given back (it is pressed and released in that frame).</summary>
		public override bool GetMouseButton(int button)
		{
			return !(button == 0 && Clicks(Time.frameCount, clickFrame)) && base.GetMouseButton(button);
		}
	}
}
