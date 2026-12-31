using System;
using Ironhide.Legends.Services.Releases;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>Mod Studio telling a modder that a newer release of LoKR modding is out, through the game's ReleaseNotice and ReleaseCheck (it never downloads or installs anything): started with the program (not for its pictures), on its object, it tells at once what it already knows and asks GitHub at most once a day, keeping what it learnt in the settings (StudioSettings.ReleaseState); the mods page shows it (UpdateNoticeCard) with Open the Releases page and Not now, and Settings turns it off (StudioSettings.UpdateNotices). A copy naming no release (Unity's editor, Mod Studio's own builds) never tells or asks.</summary>
	public sealed class UpdateNotice : MonoBehaviour
	{
		private ReleaseCheck check;

		/// <summary>The program's notice, or null before it started.</summary>
		public static UpdateNotice Current { get; private set; }

		/// <summary>Raised when what is told changes (an answer, Not now, turned on or off).</summary>
		public static event Action Changed;

		/// <summary>The release told of now, or null.</summary>
		public static string Told => Current != null && Current.check != null ? Current.check.Tell : null;

		/// <summary>The copy's release, or null.</summary>
		public static string Copy => Current != null && Current.check != null ? Current.check.Copy : null;

		/// <summary>The check behind it, or null while it is turned off.</summary>
		public ReleaseCheck Check => check;

		/// <summary>Starts telling of a newer release on the program's object, afresh from the settings when it had started before; nothing while Settings turned it off.</summary>
		public static UpdateNotice Begin(StudioApp app)
		{
			UpdateNotice notice = app.GetComponent<UpdateNotice>();
			if (notice == null)
			{
				notice = app.gameObject.AddComponent<UpdateNotice>();
			}
			notice.check?.Dispose();
			notice.check = StudioSettings.UpdateNotices ? new ReleaseCheck(StudioSettings.ReleaseState, ReleaseNotice.CopyVersion, ReleaseNotice.Current, DateTime.UtcNow) : null;
			Current = notice;
			Changed?.Invoke();
			return notice;
		}

		/// <summary>Turns telling on or off (Settings), remembered: off drops a question going and takes the notice away; on starts it again.</summary>
		public static void Use(bool on, StudioApp app)
		{
			StudioSettings.UpdateNotices = on;
			if (app != null)
			{
				Begin(app);
			}
		}

		/// <summary>Not now: the release told of isn't told again (remembered), only a newer one.</summary>
		public static void NotNow()
		{
			if (Current == null || Current.check == null)
			{
				return;
			}
			Current.check.NotNow();
			StudioSettings.ReleaseState = Current.check.State;
			Changed?.Invoke();
		}

		/// <summary>Opens the Releases page in the browser.</summary>
		public static void OpenPage()
		{
			ReleaseNotice.Open(ReleaseNotice.Page);
		}

		/// <summary>Polls the question (each frame in Play mode; tests call it): an answer is remembered in the settings and told.</summary>
		public void Tick()
		{
			if (check != null && check.Tick(DateTime.UtcNow))
			{
				StudioSettings.ReleaseState = check.State;
				Changed?.Invoke();
			}
		}

		private void Update()
		{
			Tick();
		}

		private void OnDestroy()
		{
			check?.Dispose();
			check = null;
			if (Current == this)
			{
				Current = null;
				Changed?.Invoke();
			}
		}
	}
}
