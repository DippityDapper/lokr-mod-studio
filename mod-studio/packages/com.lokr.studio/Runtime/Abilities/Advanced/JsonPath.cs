using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Lokr.Studio.Abilities.Advanced
{
	/// <summary>Where a value is in an ability's JSON: the keys and list places from the ability's object down to it ("OnAbilityAction/0/Hit/Actions/1"), compared by value; the ability's object itself is Root.</summary>
	public sealed class JsonPath : IEquatable<JsonPath>
	{
		private readonly object[] steps;

		private JsonPath(object[] steps)
		{
			this.steps = steps;
		}

		/// <summary>The ability's object itself.</summary>
		public static readonly JsonPath Root = new JsonPath(new object[0]);

		/// <summary>A path of these steps (string keys and int places).</summary>
		public static JsonPath Of(params object[] steps)
		{
			return new JsonPath(steps.Select(s => s is int i ? (object)i : (object)Convert.ToString(s, CultureInfo.InvariantCulture)).ToArray());
		}

		/// <summary>Its steps, from the ability's object down.</summary>
		public IReadOnlyList<object> Steps => steps;

		/// <summary>How many steps it has.</summary>
		public int Depth => steps.Length;

		/// <summary>Whether it is the ability's object itself.</summary>
		public bool IsRoot => steps.Length == 0;

		/// <summary>The path one step up (Root for Root).</summary>
		public JsonPath Parent => steps.Length == 0 ? this : new JsonPath(steps.Take(steps.Length - 1).ToArray());

		/// <summary>Its last step (a key or a place), or null for Root.</summary>
		public object Last => steps.Length == 0 ? null : steps[steps.Length - 1];

		/// <summary>Its last step as a key, or null.</summary>
		public string LastKey => Last as string;

		/// <summary>Its last step as a place, or -1.</summary>
		public int LastIndex => Last is int i ? i : -1;

		/// <summary>The path to a member of the value here.</summary>
		public JsonPath Key(string key)
		{
			return new JsonPath(steps.Concat(new object[] { key }).ToArray());
		}

		/// <summary>The path to an item of the list here.</summary>
		public JsonPath Index(int index)
		{
			return new JsonPath(steps.Concat(new object[] { index }).ToArray());
		}

		/// <summary>The same path with its last step a place this far along (an action moved).</summary>
		public JsonPath Sibling(int index)
		{
			return Parent.Index(index);
		}

		/// <summary>Whether this path is the other's or under it.</summary>
		public bool Within(JsonPath other)
		{
			return other.steps.Length <= steps.Length && other.steps.Select((s, i) => Equals(s, steps[i])).All(same => same);
		}

		/// <summary>The value at this path in a JSON value, or null when there is none.</summary>
		public OrderedJson In(OrderedJson root)
		{
			OrderedJson at = root;
			foreach (object step in steps)
			{
				if (at == null)
				{
					return null;
				}
				if (step is int index)
				{
					at = at.IsArray && index >= 0 && index < at.Items.Count ? at.Items[index] : null;
				}
				else
				{
					at = at.IsObject ? at[(string)step] : null;
				}
			}
			return at;
		}

		/// <summary>Whether two paths are the same.</summary>
		public bool Equals(JsonPath other)
		{
			return other != null && other.steps.Length == steps.Length && steps.Zip(other.steps, (a, b) => Equals(a, b)).All(same => same);
		}

		/// <summary>Whether two paths are the same.</summary>
		public override bool Equals(object obj)
		{
			return obj is JsonPath other && Equals(other);
		}

		/// <summary>A hash of its steps.</summary>
		public override int GetHashCode()
		{
			int hash = 17;
			foreach (object step in steps)
			{
				hash = hash * 31 + step.GetHashCode();
			}
			return hash;
		}

		/// <summary>Its steps joined by /, places in brackets ("OnAbilityAction/[0]/Hit"), for logs, tests and keys.</summary>
		public override string ToString()
		{
			return string.Join("/", steps.Select(s => s is int i ? "[" + i.ToString(CultureInfo.InvariantCulture) + "]" : (string)s));
		}

		/// <summary>A path read back from its text (steps in brackets read as places).</summary>
		public static JsonPath Parse(string text)
		{
			if (string.IsNullOrEmpty(text))
			{
				return Root;
			}
			return new JsonPath(text.Split('/').Select(s => s.Length > 2 && s[0] == '[' && s[s.Length - 1] == ']' && int.TryParse(s.Substring(1, s.Length - 2), NumberStyles.None, CultureInfo.InvariantCulture, out int i) ? (object)i : s).ToArray());
		}
	}
}
