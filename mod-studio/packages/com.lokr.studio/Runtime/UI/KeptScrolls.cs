using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>A page's or dialog's scrolling lists kept where they were scrolled to as it is laid out again (a pick that shows the same page anew: the effects screen's list after a look is picked): each list by a name, its offset from its top followed as it is scrolled and as it is put away (ScrollPlace) and put back on the list of that name laid out next; Forget starts a list at its top again (its lines are others now).</summary>
	public sealed class KeptScrolls
	{
		private readonly Dictionary<string, float> offsets = new Dictionary<string, float>();

		private readonly Dictionary<string, ScrollPlace> places = new Dictionary<string, ScrollPlace>();

		/// <summary>Puts a list where the last list of its name was scrolled to (its top for the first), a line of it (show, when given) brought into sight from there as little as it takes, and follows it from now on; returns the list.</summary>
		public ScrollRect Keep(string name, ScrollRect list, RectTransform show = null)
		{
			offsets.TryGetValue(name, out float at);
			places[name] = ScrollPlace.Keep(list, at, now => offsets[name] = now, show);
			return list;
		}

		/// <summary>Brings a line of the list of a name into sight from where it is (as little as it takes); whether the list was laid out to tell (false: try again on a later frame).</summary>
		public bool Show(string name, RectTransform line)
		{
			return !places.TryGetValue(name, out ScrollPlace place) || place == null || place.Show(line);
		}

		/// <summary>How far down the list of a name is scrolled, in canvas units from its top (0 for one not kept).</summary>
		public float Offset(string name)
		{
			if (places.TryGetValue(name, out ScrollPlace place) && place != null)
			{
				return place.Offset;
			}
			return offsets.TryGetValue(name, out float at) ? at : 0f;
		}

		/// <summary>The list of a name starts at its top when it is next laid out.</summary>
		public void Forget(string name)
		{
			offsets.Remove(name);
			if (places.TryGetValue(name, out ScrollPlace place) && place != null)
			{
				place.Drop();
			}
			places.Remove(name);
		}
	}
}
