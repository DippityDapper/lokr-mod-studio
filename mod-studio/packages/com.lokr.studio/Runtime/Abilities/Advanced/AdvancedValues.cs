using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Lokr.Studio.Abilities.Advanced
{
	/// <summary>An ability's values (its AbilitySpecial: entries keyed "01", "02", ..., each { "var_type": type, "name": value }) read and changed: listed by name with their types and where each is, added under the next free key, retyped, renamed (with every %name and expr(%name) that reads it), taken out.</summary>
	public static class AdvancedValues
	{
		/// <summary>Each value of an ability: where its value is, its name, its type (FIELD_FLOAT when it names none) and its value.</summary>
		public static List<(JsonPath path, string name, string type, OrderedJson value)> All(OrderedJson ability)
		{
			List<(JsonPath, string, string, OrderedJson)> values = new List<(JsonPath, string, string, OrderedJson)>();
			OrderedJson table = ability?[AdvancedFormat.ValuesField];
			if (table == null || !table.IsObject)
			{
				return values;
			}
			foreach (KeyValuePair<string, OrderedJson> entry in table.Members.Where(m => m.Value.IsObject))
			{
				string type = entry.Value["var_type"]?.Text ?? "FIELD_FLOAT";
				foreach (KeyValuePair<string, OrderedJson> value in entry.Value.Members.Where(m => m.Key != "var_type"))
				{
					values.Add((JsonPath.Root.Key(AdvancedFormat.ValuesField).Key(entry.Key).Key(value.Key), value.Key, type, value.Value));
				}
			}
			return values;
		}

		/// <summary>A value of an ability by name, or null.</summary>
		public static (JsonPath path, string name, string type, OrderedJson value)? Find(OrderedJson ability, string name)
		{
			foreach ((JsonPath path, string n, string type, OrderedJson value) in All(ability))
			{
				if (n == name)
				{
					return (path, n, type, value);
				}
			}
			return null;
		}

		/// <summary>The ability with a new value under the next free entry key ("01", "02", ...): a number as a JSON number, anything else as text.</summary>
		public static OrderedJson Add(OrderedJson ability, string name, string type, string value)
		{
			OrderedJson copy = ability.Detached();
			OrderedJson table = copy[AdvancedFormat.ValuesField];
			if (table == null || !table.IsObject)
			{
				table = OrderedJson.Object();
				copy.Set(AdvancedFormat.ValuesField, table);
			}
			int next = 1;
			HashSet<string> taken = new HashSet<string>(table.Members.Select(m => m.Key));
			while (taken.Contains(next.ToString("00", CultureInfo.InvariantCulture)))
			{
				next++;
			}
			OrderedJson entry = OrderedJson.Object().Set("var_type", type).Set(name, Typed(type, value));
			table.Set(next.ToString("00", CultureInfo.InvariantCulture), entry);
			return copy;
		}

		/// <summary>A value's JSON for its type: a number for FIELD_FLOAT and FIELD_INTEGER when it is one, else text.</summary>
		public static OrderedJson Typed(string type, string value)
		{
			string text = (value ?? "").Trim();
			if ((type == "FIELD_FLOAT" || type == "FIELD_INTEGER" || type == "FIELD_EXPRESSION") && double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out _) && Regex.IsMatch(text, "^-?[0-9]+(\\.[0-9]+)?$"))
			{
				return OrderedJson.NumberText(text);
			}
			return OrderedJson.String(value ?? "");
		}

		/// <summary>The ability with a value's type changed (its entry's var_type).</summary>
		public static OrderedJson Retype(OrderedJson ability, string name, string type)
		{
			(JsonPath path, string, string, OrderedJson value)? found = Find(ability, name);
			if (found == null)
			{
				return ability;
			}
			OrderedJson copy = AdvancedEdits.Set(ability, found.Value.path.Parent.Key("var_type"), OrderedJson.String(type));
			return AdvancedEdits.Set(copy, found.Value.path, Typed(type, Text(found.Value.value)));
		}

		/// <summary>The ability with a value renamed in its entry and in every expression that reads it (%old, expr(%old)); unchanged when the new name is taken or not a name.</summary>
		public static OrderedJson Rename(OrderedJson ability, string name, string newName)
		{
			(JsonPath path, string, string, OrderedJson)? found = Find(ability, name);
			if (found == null || !IsName(newName) || Find(ability, newName) != null)
			{
				return ability;
			}
			OrderedJson copy = AdvancedEdits.Rename(ability, found.Value.path, newName);
			return References(copy, name, newName);
		}

		/// <summary>Whether a text can be a value's name (a letter or _, then letters, digits and _).</summary>
		public static bool IsName(string name)
		{
			return !string.IsNullOrEmpty(name) && Regex.IsMatch(name, "^[A-Za-z_][A-Za-z0-9_]*$");
		}

		/// <summary>The ability with every %old in its texts (but its values' own names) made %new.</summary>
		public static OrderedJson References(OrderedJson ability, string old, string replacement)
		{
			Regex reference = new Regex("%" + Regex.Escape(old) + "(?![A-Za-z0-9_])");
			return Replace(ability.Detached(), text => reference.Replace(text, "%" + replacement));
		}

		/// <summary>The ability without a value (its entry gone when nothing is left in it).</summary>
		public static OrderedJson Remove(OrderedJson ability, string name)
		{
			(JsonPath path, string, string, OrderedJson)? found = Find(ability, name);
			if (found == null)
			{
				return ability;
			}
			OrderedJson copy = AdvancedEdits.Remove(ability, found.Value.path);
			JsonPath entry = found.Value.path.Parent;
			OrderedJson left = entry.In(copy);
			return left != null && left.Members.All(m => m.Key == "var_type") ? AdvancedEdits.Remove(copy, entry) : copy;
		}

		/// <summary>A value's text as a field shows it (a number's own text, a string's text).</summary>
		public static string Text(OrderedJson value)
		{
			return value == null ? "" : value.IsString || value.IsNumber ? value.Text : value.Kind == OrderedJson.Kinds.Bool ? value.Text : value.ToString();
		}

		private static OrderedJson Replace(OrderedJson value, Func<string, string> change)
		{
			switch (value.Kind)
			{
				case OrderedJson.Kinds.String:
					return OrderedJson.String(change(value.Text));
				case OrderedJson.Kinds.Array:
					OrderedJson array = OrderedJson.Array();
					foreach (OrderedJson item in value.Items)
					{
						array.Add(Replace(item, change));
					}
					return array;
				case OrderedJson.Kinds.Object:
					OrderedJson made = OrderedJson.Object();
					foreach (KeyValuePair<string, OrderedJson> member in value.Members)
					{
						made.Set(member.Key, Replace(member.Value, change));
					}
					return made;
				default:
					return value;
			}
		}
	}
}
