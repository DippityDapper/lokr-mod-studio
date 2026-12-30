using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Ironhide.Legends.Model.Game;
using Ironhide.Legends.Model.Game.Units.Abilities;
using Lokr.Studio.Abilities;
using Lokr.Studio.Abilities.Advanced;

namespace Lokr.Studio
{
	/// <summary>One action the game ran in a cast, as the flow view lights it: where it is in the ability's JSON (its path as text: a block's key), when (game frames after the ability was used, 60 a second; -1 when not known), and whether it ran on the turns after the cast (a status's turn events) rather than in it.</summary>
	public sealed class FlowStep
	{
		/// <summary>The action's path in the ability's JSON, as text.</summary>
		public string Path;

		/// <summary>Game frames after the ability was used.</summary>
		public int Frame;

		/// <summary>Whether it ran on the turns after the cast.</summary>
		public bool After;
	}

	/// <summary>An action of the game wrapped so the flow view sees it run: it notes where it is in the ability's JSON (FlowTrace), then runs the game's action as it was.</summary>
	public sealed class FlowTraceAction : AbilityAction
	{
		/// <summary>The game's action.</summary>
		public readonly AbilityAction Inner;

		/// <summary>Its path in the ability's JSON, as text.</summary>
		public readonly string Path;

		/// <summary>Wraps the game's action at a path.</summary>
		public FlowTraceAction(AbilityAction inner, string path)
		{
			Inner = inner;
			Path = path;
		}

		/// <summary>The game's action's context id.</summary>
		public override string ActionContextId
		{
			get => Inner.ActionContextId;
			set => Inner.ActionContextId = value;
		}

		/// <summary>Notes that it ran, then runs the game's action.</summary>
		public override void Execute(AbilityContext context)
		{
			FlowTrace.Note(Path);
			Inner.Execute(context);
		}
	}

	/// <summary>Watches which of an ability's actions the game runs in a cast, in order and when, without changing what the cast does: before it, each action the game's parser made from the ability's JSON (its debug wrapper, AbilityActionDebugHelper, in the ability's events and its own modifiers' events, down through the lists inside actions) is matched to its place in the JSON (lists in order, switched-off items skipped, each name checked against the parser's breadcrumbs) and wrapped (FlowTraceAction); after it, every wrapper is taken away again. The times are the cast's own frames after the ability was used (RulesCaster: its frames less its cast frames, as no rounds are played after the screen's cast).</summary>
	public static class FlowTrace
	{
		private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

		private static readonly FieldInfo Breadcrumbs = typeof(AbilityActionDebugHelper).GetField("breadcrumbs", Fields);

		private static readonly FieldInfo EventActions = typeof(AbilityEventExecution).GetField("actions", Fields);

		private static readonly Assembly GameRules = typeof(AbilityAction).Assembly;

		private static List<(string path, int frame)> notes;

		/// <summary>How many actions were matched and wrapped by the last cast traced (for tests).</summary>
		public static int LastWrapped { get; private set; }

		/// <summary>Notes that the action at a path ran now (while a cast is traced).</summary>
		public static void Note(string path)
		{
			if (notes == null)
			{
				return;
			}
			int frame = Stage.IsInstanceValid && Stage.instance.Clock != null ? Stage.instance.Clock.FrameCount : -1;
			notes.Add((path, frame));
		}

		/// <summary>Runs a cast (cast) of an ability (its id and JSON) in a content with its actions watched: the record and the actions run, in order, with their frames after the ability was used.</summary>
		public static (CastRecord record, List<FlowStep> steps) Cast(StudioContent content, string abilityId, OrderedJson json, Func<CastRecord> cast)
		{
			List<(AbilityActionDebugHelper helper, AbilityAction inner)> wrapped = new List<(AbilityActionDebugHelper, AbilityAction)>();
			if (content != null && json != null)
			{
				try
				{
					using (content.Use())
					{
						Install(abilityId, json, wrapped);
					}
				}
				catch (Exception exception) when (!(exception is OutOfMemoryException))
				{
					UnityEngine.Debug.LogWarning("STUDIO_FLOW the cast's actions couldn't be watched: " + exception.Message);
				}
			}
			LastWrapped = wrapped.Count;
			List<(string path, int frame)> heard = new List<(string, int)>();
			notes = heard;
			CastRecord record;
			try
			{
				record = cast();
			}
			finally
			{
				notes = null;
				foreach ((AbilityActionDebugHelper helper, AbilityAction inner) in wrapped)
				{
					helper.action = inner;
				}
			}
			int usedAt = record != null && record.answer == CastAnswers.Done ? record.frames - record.castFrames : 0;
			List<FlowStep> steps = heard.Select(h => new FlowStep { Path = h.path, Frame = h.frame >= 0 ? Math.Max(0, h.frame - usedAt) : -1 }).ToList();
			return (record, steps);
		}

		/// <summary>Wraps the actions of the parsed ability of an id (in the content in use) and of its own modifiers, matched to their places in its JSON; each wrapped action and the game's action it held are added to wrapped.</summary>
		private static void Install(string abilityId, OrderedJson json, List<(AbilityActionDebugHelper, AbilityAction)> wrapped)
		{
			AbilitiesDefinitions definitions = AbilitiesDefinitions.instance;
			if (abilityId == null || definitions?.abilities == null || !definitions.abilities.TryGetValue(abilityId, out Ability ability) || ability == null)
			{
				return;
			}
			HashSet<object> seen = new HashSet<object>(new SameObject());
			foreach (KeyValuePair<string, IAbilityEventExecution> pair in ability.eventExecutions ?? new Dictionary<string, IAbilityEventExecution>())
			{
				Execution(pair.Value, JsonPath.Root.Key(pair.Key), json, wrapped, seen);
			}
			List<Modifier> modifiers = new List<Modifier>(ability.Modifiers ?? new List<Modifier>());
			OrderedJson own = json[AdvancedFormat.ModifiersField];
			foreach (KeyValuePair<string, OrderedJson> member in own?.Members ?? Array.Empty<KeyValuePair<string, OrderedJson>>())
			{
				if (definitions.ability_modifiers != null && definitions.ability_modifiers.TryGetValue(member.Key, out Modifier defined) && defined != null)
				{
					modifiers.Add(defined);
				}
			}
			foreach (Modifier modifier in modifiers.Where(m => m != null && seen.Add(m)))
			{
				if (own?[modifier.modifierId ?? ""] == null)
				{
					continue;
				}
				JsonPath at = JsonPath.Root.Key(AdvancedFormat.ModifiersField).Key(modifier.modifierId);
				foreach (KeyValuePair<string, IAbilityEventExecution> pair in modifier.eventExecutions ?? new Dictionary<string, IAbilityEventExecution>())
				{
					Execution(pair.Value, at.Key(pair.Key), json, wrapped, seen);
				}
			}
		}

		/// <summary>Wraps the actions of one event's execution, its list at a path.</summary>
		private static void Execution(IAbilityEventExecution execution, JsonPath path, OrderedJson json, List<(AbilityActionDebugHelper, AbilityAction)> wrapped, HashSet<object> seen)
		{
			if (execution == null || !seen.Add(execution))
			{
				return;
			}
			IList list = EventActions != null && execution is AbilityEventExecution ? EventActions.GetValue(execution) as IList : null;
			if (list != null)
			{
				List(list, path, json, wrapped, seen);
			}
		}

		/// <summary>Wraps a list of the game's actions matched to the JSON list at a path: its items in order (switched-off and unreadable items skipped, as the parser skips them), each name checked against the breadcrumbs, stopping at the first that doesn't match; then the lists inside each action.</summary>
		private static void List(IList list, JsonPath path, OrderedJson json, List<(AbilityActionDebugHelper, AbilityAction)> wrapped, HashSet<object> seen)
		{
			OrderedJson items = path.In(json);
			if (items == null || !items.IsArray || !seen.Add(list))
			{
				return;
			}
			List<(int index, string name)> kept = new List<(int, string)>();
			for (int i = 0; i < items.Items.Count; i++)
			{
				OrderedJson item = items.Items[i];
				if (item.IsObject && item.Members.Count == 1 && !item.Members[0].Key.StartsWith(AdvancedFormat.Off, StringComparison.Ordinal))
				{
					kept.Add((i, item.Members[0].Key));
				}
			}
			for (int k = 0; k < Math.Min(kept.Count, list.Count); k++)
			{
				if (!(list[k] is AbilityActionDebugHelper helper) || helper.action == null)
				{
					break;
				}
				string crumbs = Breadcrumbs?.GetValue(helper) as string;
				if (crumbs != null && Last(crumbs) != kept[k].name)
				{
					break;
				}
				JsonPath at = path.Index(kept[k].index).Key(kept[k].name);
				AbilityAction inner = helper.action is FlowTraceAction already ? already.Inner : helper.action;
				if (!(helper.action is FlowTraceAction))
				{
					wrapped.Add((helper, inner));
					helper.action = new FlowTraceAction(inner, at.ToString());
				}
				if (crumbs == null)
				{
					continue;
				}
				foreach ((IList inside, List<string> keys, string handler) in Inside(inner, crumbs))
				{
					JsonPath listPath = at;
					foreach (string key in keys)
					{
						listPath = listPath.Key(key);
					}
					if (handler != null)
					{
						listPath = listPath.Key(handler);
					}
					List(inside, listPath, json, wrapped, seen);
				}
			}
		}

		/// <summary>The last name of a parser's breadcrumbs ("ability, OnAbilityAction, Hit" is "Hit").</summary>
		private static string Last(string crumbs)
		{
			int at = crumbs.LastIndexOf(", ", StringComparison.Ordinal);
			return at < 0 ? crumbs : crumbs.Substring(at + 2);
		}

		/// <summary>The lists of the game's actions held inside an action (in its fields, the expressions and dictionaries they hold, down a few steps), each with the parameter names leading to it from the action (from the breadcrumbs of its first action) and the handler it is under (an animation event's), if any.</summary>
		private static List<(IList list, List<string> keys, string handler)> Inside(AbilityAction action, string crumbs)
		{
			List<(IList, List<string>, string)> found = new List<(IList, List<string>, string)>();
			string[] parent = crumbs.Split(new[] { ", " }, StringSplitOptions.None);
			HashSet<object> visited = new HashSet<object>(new SameObject());
			Visit(action, null, 0, parent, found, visited);
			return found;
		}

		private static void Visit(object value, string handler, int depth, string[] parent, List<(IList, List<string>, string)> found, HashSet<object> visited)
		{
			if (value == null || depth > 8 || value is string || value is Type || value is Delegate || value is UnityEngine.Object || value.GetType().IsPrimitive || value.GetType().IsEnum || !visited.Add(value))
			{
				return;
			}
			if (value is AbilityActionDebugHelper)
			{
				return;
			}
			if (value is IList list)
			{
				if (list.Count > 0 && list[0] is AbilityActionDebugHelper first)
				{
					string crumbs = Breadcrumbs?.GetValue(first) as string;
					string[] child = crumbs?.Split(new[] { ", " }, StringSplitOptions.None);
					if (child != null && child.Length > parent.Length + 1 && parent.SequenceEqual(child.Take(parent.Length)))
					{
						found.Add((list, child.Skip(parent.Length).Take(child.Length - parent.Length - 1).ToList(), handler));
					}
					return;
				}
				foreach (object item in list)
				{
					Visit(item, handler, depth + 1, parent, found, visited);
				}
				return;
			}
			if (value is IDictionary dictionary)
			{
				foreach (DictionaryEntry entry in dictionary)
				{
					bool actions = entry.Value is IList inner && inner.Count > 0 && inner[0] is AbilityAction;
					Visit(entry.Value, actions ? entry.Key as string : handler, depth + 1, parent, found, visited);
				}
				return;
			}
			Type type = value.GetType();
			if (type.Assembly != GameRules && !(value is AbilityAction))
			{
				if (value is IEnumerable items)
				{
					foreach (object item in items)
					{
						Visit(item, handler, depth + 1, parent, found, visited);
					}
				}
				return;
			}
			for (Type at = type; at != null && at != typeof(object); at = at.BaseType)
			{
				foreach (FieldInfo field in at.GetFields(Fields | BindingFlags.DeclaredOnly))
				{
					if (field.FieldType.IsPrimitive || field.FieldType == typeof(string) || field.FieldType.IsEnum)
					{
						continue;
					}
					Visit(field.GetValue(value), handler, depth + 1, parent, found, visited);
				}
			}
		}

		/// <summary>Compares objects by reference (the same list or action reached twice is visited once).</summary>
		private sealed class SameObject : IEqualityComparer<object>
		{
			public new bool Equals(object a, object b)
			{
				return ReferenceEquals(a, b);
			}

			public int GetHashCode(object value)
			{
				return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(value);
			}
		}
	}
}
