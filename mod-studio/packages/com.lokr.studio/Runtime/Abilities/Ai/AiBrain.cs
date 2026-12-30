using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Lokr.Studio.Abilities;

namespace Lokr.Studio.Ai
{
	/// <summary>One consideration of a brain as its JSON holds it: its name (a # before it switches it off: the game skips it), what it looks at (its type, "Consideration"), its curve's text, its parameters ("Params", or null), and its whole object (anything else in it kept).</summary>
	public sealed class AiConsideration
	{
		/// <summary>Its key in the brain's Considerations, # first when switched off.</summary>
		public string Key { get; }

		/// <summary>Its name, without the # that switches it off.</summary>
		public string Name => Key.TrimStart('#');

		/// <summary>Whether the game uses it (its key doesn't start with #).</summary>
		public bool On => !Key.StartsWith("#", StringComparison.Ordinal);

		/// <summary>What it looks at: its consideration type ("DistanceToTarget"), or null when it names none.</summary>
		public string Type => Json?["Consideration"]?.Text;

		/// <summary>Its curve as written, or null.</summary>
		public string CurveText => Json?["Curve"]?.Text;

		/// <summary>Its curve as the game reads it, or null when the game can't.</summary>
		public AiCurve Curve => AiCurve.Parse(CurveText);

		/// <summary>Its parameters' object, or null when it has none.</summary>
		public OrderedJson Params => Json?["Params"] != null && Json["Params"].IsObject ? Json["Params"] : null;

		/// <summary>A parameter's value as written (a number's own text, a string's text), or null when it hasn't it.</summary>
		public string Param(string name)
		{
			OrderedJson value = Params?[name];
			return value == null ? null : value.IsObject || value.IsArray ? value.ToString() : value.Text;
		}

		/// <summary>Its whole object as the brain holds it.</summary>
		public OrderedJson Json { get; }

		/// <summary>A consideration of a key and object.</summary>
		public AiConsideration(string key, OrderedJson json)
		{
			Key = key ?? "";
			Json = json;
		}
	}

	/// <summary>An ability's AI (AIConfigB, or a named brain AIBrain&lt;name&gt;) as the game reads it: {"Selection": {"Weight": a number, "Considerations": {name: {"Consideration": type, "Curve": "Type|m|k|b|c", "Params": {...}}}}}, held as its JSON and changed key by key (each change a new brain), so what the program doesn't model stays as it was, in its order.</summary>
	public sealed class AiBrain
	{
		private const string Selection = "Selection";

		private const string WeightKey = "Weight";

		private const string ConsiderationsKey = "Considerations";

		private AiBrain(OrderedJson json)
		{
			Json = json;
		}

		/// <summary>Its JSON as an ability holds it.</summary>
		public OrderedJson Json { get; }

		/// <summary>The brain a JSON value is (a copy of it), or null when it isn't an object.</summary>
		public static AiBrain Read(OrderedJson json)
		{
			return json != null && json.IsObject ? new AiBrain(json.Clone()) : null;
		}

		/// <summary>The brain a JSON text is, or null when it isn't one (not JSON, not an object).</summary>
		public static AiBrain Parse(string text)
		{
			try
			{
				return Read(OrderedJson.Parse(text));
			}
			catch (FormatException)
			{
				return null;
			}
		}

		/// <summary>A brain of a weight and considerations (name, object), as AIConfigB holds one.</summary>
		public static AiBrain New(double weight, params (string name, OrderedJson consideration)[] considerations)
		{
			OrderedJson list = OrderedJson.Object();
			foreach ((string name, OrderedJson consideration) in considerations)
			{
				list.Set(name, consideration);
			}
			OrderedJson selection = OrderedJson.Object().Set(WeightKey, Number(weight)).Set(ConsiderationsKey, list);
			return new AiBrain(OrderedJson.Object().Set(Selection, selection));
		}

		/// <summary>A consideration's object: its type, its curve and its parameters (none: no Params), in the order the kit writes them.</summary>
		public static OrderedJson Consideration(string type, string curve, params (string name, OrderedJson value)[] parameters)
		{
			OrderedJson made = OrderedJson.Object().Set("Consideration", type).Set("Curve", curve);
			if (parameters.Length > 0)
			{
				OrderedJson given = OrderedJson.Object();
				foreach ((string name, OrderedJson value) in parameters)
				{
					given.Set(name, value);
				}
				made.Set("Params", given);
			}
			return made;
		}

		/// <summary>A number as the kit writes it into a brain (invariant, at most four decimals).</summary>
		public static OrderedJson Number(double value)
		{
			return OrderedJson.NumberText(((float)value).ToString("0.####", CultureInfo.InvariantCulture));
		}

		/// <summary>A parameter's value as written in a field: a number as a number, true/false as such, any other text as a string (an expression, a #name, a team filter).</summary>
		public static OrderedJson Value(string text)
		{
			text = (text ?? "").Trim();
			if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double number) && !double.IsNaN(number) && !double.IsInfinity(number))
			{
				return OrderedJson.NumberText(text);
			}
			return OrderedJson.String(text);
		}

		/// <summary>Its weight, or null when it states none that is a number.</summary>
		public double? Weight
		{
			get
			{
				OrderedJson weight = Json[Selection]?[WeightKey];
				if (weight == null)
				{
					return null;
				}
				if (weight.IsNumber)
				{
					return weight.Number;
				}
				return weight.IsString && double.TryParse(weight.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed) ? parsed : (double?)null;
			}
		}

		/// <summary>Its considerations in their order (switched-off ones too).</summary>
		public List<AiConsideration> Considerations
		{
			get
			{
				OrderedJson list = Json[Selection]?[ConsiderationsKey];
				return list != null && list.IsObject ? list.Members.Select(m => new AiConsideration(m.Key, m.Value)).ToList() : new List<AiConsideration>();
			}
		}

		/// <summary>Its considerations the game uses (not switched off).</summary>
		public List<AiConsideration> Used => Considerations.Where(c => c.On).ToList();

		/// <summary>A consideration by name (switched off or not), or null.</summary>
		public AiConsideration Find(string name)
		{
			return Considerations.FirstOrDefault(c => c.Name == name);
		}

		/// <summary>The brain as JSON text, as an ability's file holds it.</summary>
		public override string ToString()
		{
			return Json.ToString();
		}

		/// <summary>Whether two brains are the same JSON (keys in order, numbers as written).</summary>
		public bool SameAs(AiBrain other)
		{
			return other != null && Json.SameAs(other.Json);
		}

		/// <summary>A copy with its weight set.</summary>
		public AiBrain WithWeight(double weight)
		{
			AiBrain copy = Copy();
			copy.SelectionOf().Set(WeightKey, Number(weight));
			return copy;
		}

		/// <summary>A copy with a consideration set by name (its object replaced where it is, else added last; its # kept).</summary>
		public AiBrain With(string name, OrderedJson consideration)
		{
			AiBrain copy = Copy();
			OrderedJson list = copy.ListOf();
			AiConsideration known = Find(name);
			list.Set(known?.Key ?? name, consideration);
			return copy;
		}

		/// <summary>A copy without a consideration.</summary>
		public AiBrain Without(string name)
		{
			AiBrain copy = Copy();
			AiConsideration known = Find(name);
			if (known != null)
			{
				copy.ListOf().Remove(known.Key);
			}
			return copy;
		}

		/// <summary>A copy with a consideration renamed in its place (its # kept); unchanged when the new name is empty or taken.</summary>
		public AiBrain Renamed(string from, string to)
		{
			to = (to ?? "").Trim().TrimStart('#');
			AiConsideration known = Find(from);
			if (known == null || to.Length == 0 || (to != from && Find(to) != null))
			{
				return Copy();
			}
			return Rekeyed(known.Key, (known.On ? "" : "#") + to);
		}

		/// <summary>A copy with a consideration switched on or off (a # before its key, which the game skips), in its place.</summary>
		public AiBrain Switched(string name, bool on)
		{
			AiConsideration known = Find(name);
			if (known == null || known.On == on)
			{
				return Copy();
			}
			return Rekeyed(known.Key, (on ? "" : "#") + known.Name);
		}

		/// <summary>A copy with a consideration's curve set.</summary>
		public AiBrain WithCurve(string name, AiCurve curve)
		{
			AiConsideration known = Find(name);
			if (known == null || curve == null)
			{
				return Copy();
			}
			OrderedJson changed = known.Json.Clone().Set("Curve", curve.ToString());
			return With(name, changed);
		}

		/// <summary>A copy with a consideration's parameter set (null or empty text: taken out; Params made when it had none, taken out when emptied).</summary>
		public AiBrain WithParam(string name, string parameter, OrderedJson value)
		{
			AiConsideration known = Find(name);
			if (known == null)
			{
				return Copy();
			}
			OrderedJson changed = known.Json.Clone();
			OrderedJson parameters = changed["Params"] != null && changed["Params"].IsObject ? changed["Params"] : null;
			if (value == null || (value.IsString && value.Text.Length == 0))
			{
				if (parameters != null)
				{
					parameters.Remove(parameter);
					if (parameters.Members.Count == 0)
					{
						changed.Remove("Params");
					}
				}
				return With(name, changed);
			}
			if (parameters == null)
			{
				parameters = OrderedJson.Object();
				changed.Set("Params", parameters);
			}
			parameters.Set(parameter, value);
			return With(name, changed);
		}

		/// <summary>A copy with a consideration made to look at another type: its curve and parameters the type's usual ones (AiTypes.NewConsideration), its name kept.</summary>
		public AiBrain WithType(string name, string type, string modifier = null)
		{
			AiConsideration known = Find(name);
			if (known == null || type == known.Type)
			{
				return Copy();
			}
			return With(name, AiTypes.NewConsideration(type, modifier));
		}

		/// <summary>A copy with a new consideration of a type added last (its usual curve and parameters), named by NewName.</summary>
		public AiBrain Added(string type, string name, string modifier = null)
		{
			return With(name, AiTypes.NewConsideration(type, modifier));
		}

		/// <summary>A name for a new consideration (base, then "base 2", "base 3", ... while taken).</summary>
		public string NewName(string wanted)
		{
			HashSet<string> taken = new HashSet<string>(Considerations.Select(c => c.Name), StringComparer.Ordinal);
			string name = wanted;
			for (int i = 2; taken.Contains(name); i++)
			{
				name = wanted + " " + i.ToString(CultureInfo.InvariantCulture);
			}
			return name;
		}

		private AiBrain Copy()
		{
			return new AiBrain(Json.Clone());
		}

		private AiBrain Rekeyed(string from, string to)
		{
			AiBrain copy = Copy();
			OrderedJson list = copy.ListOf();
			OrderedJson renamed = OrderedJson.Object();
			foreach (KeyValuePair<string, OrderedJson> member in list.Members)
			{
				renamed.Set(member.Key == from ? to : member.Key, member.Value);
			}
			copy.SelectionOf().Set(ConsiderationsKey, renamed);
			return copy;
		}

		private OrderedJson SelectionOf()
		{
			OrderedJson selection = Json[Selection];
			if (selection == null || !selection.IsObject)
			{
				selection = OrderedJson.Object();
				Json.Set(Selection, selection);
			}
			return selection;
		}

		private OrderedJson ListOf()
		{
			OrderedJson selection = SelectionOf();
			OrderedJson list = selection[ConsiderationsKey];
			if (list == null || !list.IsObject)
			{
				list = OrderedJson.Object();
				selection.Set(ConsiderationsKey, list);
			}
			return list;
		}
	}
}
