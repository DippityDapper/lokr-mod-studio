using System.Linq;

namespace Lokr.Studio.Abilities
{
	/// <summary>An ability's two sounds as its JSON holds them (ability-unit-reference.md, PlaySound): the sound as it is used, a PlaySound first in OnAbilityStart (sent as the ability starts, before its animation), and the sound as it strikes, a PlaySound first in OnAbilityAction (as its animation strikes) or, for a shot, first in OnProjectileHitUnit (as the shot lands); each {"PlaySound": {"Sound": "#name"}}, taken out before the rest is read and put back after it is written.</summary>
	public static class AbilitySounds
	{
		/// <summary>The event the sound as it is used plays in.</summary>
		public const string UseEvent = "OnAbilityStart";

		/// <summary>The event a strike's sound plays in.</summary>
		public const string StrikeEvent = "OnAbilityAction";

		/// <summary>The event a shot's sound as it lands plays in.</summary>
		public const string LandEvent = "OnProjectileHitUnit";

		/// <summary>The event the sound as it strikes plays in for a draft: a shot's as it lands, any other's as its animation strikes.</summary>
		public static string HitEvent(AbilityDraft draft)
		{
			return draft.Kind == AbilityKind.Shoot ? LandEvent : StrikeEvent;
		}

		/// <summary>The ability without its two sounds (the same object when it has neither, else a copy), and their names: the use sound a PlaySound first in OnAbilityStart (the event taken out when nothing else is in it); the hit sound a PlaySound first in OnProjectileHitUnit, else first in OnAbilityAction when no shot follows it there.</summary>
		public static OrderedJson Strip(OrderedJson ability, out string use, out string hit)
		{
			use = null;
			hit = null;
			if (ability == null || !ability.IsObject)
			{
				return ability;
			}
			OrderedJson copy = null;
			string found = SoundOf(First(ability[UseEvent]));
			if (found != null)
			{
				copy = ability.Clone();
				use = found;
				OrderedJson rest = Rest(copy[UseEvent]);
				if (rest.Items.Count == 0)
				{
					copy.Remove(UseEvent);
				}
				else
				{
					copy.Set(UseEvent, rest);
				}
			}
			found = SoundOf(First(ability[LandEvent]));
			string from = LandEvent;
			if (found == null)
			{
				OrderedJson strike = ability[StrikeEvent];
				found = SoundOf(First(strike));
				string next = strike != null && strike.IsArray && strike.Items.Count > 1 ? strike.Items[1].Members.Select(m => m.Key).FirstOrDefault() : null;
				if (next == "TrackingProjectile")
				{
					found = null;
				}
				from = StrikeEvent;
			}
			if (found != null)
			{
				copy = copy ?? ability.Clone();
				hit = found;
				copy.Set(from, Rest(copy[from]));
			}
			return copy ?? ability;
		}

		/// <summary>Puts a draft's sounds into its written JSON (in place): the use sound in OnAbilityStart, the hit sound first in its hit event; returns the object.</summary>
		public static OrderedJson Add(OrderedJson ability, AbilityDraft draft)
		{
			if (ability == null || !ability.IsObject)
			{
				return ability;
			}
			if (!string.IsNullOrWhiteSpace(draft.UseSound))
			{
				ability.Set(UseEvent, Prepend(ability[UseEvent], PlaySound(draft.UseSound)));
			}
			if (!string.IsNullOrWhiteSpace(draft.HitSound))
			{
				string at = HitEvent(draft);
				ability.Set(at, Prepend(ability[at], PlaySound(draft.HitSound)));
			}
			return ability;
		}

		/// <summary>A PlaySound action of a sound's name.</summary>
		public static OrderedJson PlaySound(string name)
		{
			return OrderedJson.Object().Set("PlaySound", OrderedJson.Object().Set("Sound", "#" + name.Trim()));
		}

		/// <summary>The name a PlaySound action plays when it is only that (its Sound a constant #name, no Unit), or null.</summary>
		private static string SoundOf(OrderedJson action)
		{
			if (action == null || !action.IsObject || action.Members.Count != 1 || action.Members[0].Key != "PlaySound")
			{
				return null;
			}
			OrderedJson parameters = action.Members[0].Value;
			if (parameters == null || !parameters.IsObject || parameters.Members.Count != 1 || parameters.Members[0].Key != "Sound" || !parameters.Members[0].Value.IsString)
			{
				return null;
			}
			string text = parameters.Members[0].Value.Text?.Trim() ?? "";
			string name = text.StartsWith("#") ? text.Substring(1).Trim() : null;
			return string.IsNullOrEmpty(name) || name.Any(c => char.IsWhiteSpace(c) || c == '(' || c == '%') ? null : name;
		}

		private static OrderedJson First(OrderedJson list)
		{
			return list != null && list.IsArray && list.Items.Count > 0 ? list.Items[0] : null;
		}

		private static OrderedJson Rest(OrderedJson list)
		{
			return OrderedJson.Array(list.Items.Skip(1).ToArray());
		}

		private static OrderedJson Prepend(OrderedJson list, OrderedJson action)
		{
			OrderedJson[] items = list != null && list.IsArray ? list.Items.ToArray() : new OrderedJson[0];
			return OrderedJson.Array(new[] { action }.Concat(items).ToArray());
		}
	}
}
