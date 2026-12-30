using System;
using System.Collections.Generic;
using System.Linq;

namespace Lokr.Studio.Abilities.Advanced
{
	/// <summary>The kinds of part of an ability's outline: its settings, its values, one of its events (or a modifier's), an action, a list of actions inside an action (Actions, ElseActions, ...), an event inside an action (PlayActivityAnimation's Events), its modifiers, a modifier, its AI (AIConfigB or a named brain).</summary>
	public enum OutlineKind
	{
		Settings,
		Values,
		Event,
		Action,
		List,
		Handler,
		Modifiers,
		Modifier,
		Ai
	}

	/// <summary>One part of an ability's outline as the advanced view's tree shows it: its kind, where it is in the JSON, the game's name for it (an event's, an action's as written, a list parameter's, a modifier's id, a field's), the modifier it belongs to (null: the ability), whether it is a switched-off action, the list new actions go into (an event's, a list's, an action's own list when it holds one), and its children.</summary>
	public sealed class OutlineNode
	{
		/// <summary>Its kind.</summary>
		public OutlineKind Kind;

		/// <summary>Where it is: an event's or list's array, an action's parameters object, a modifier's object, a field's value.</summary>
		public JsonPath Path;

		/// <summary>The game's name for it.</summary>
		public string Name;

		/// <summary>For an action, the action it is (null: one the game hasn't).</summary>
		public ActionSpec Spec;

		/// <summary>The modifier it belongs to, or null for the ability's own parts.</summary>
		public string Modifier;

		/// <summary>Whether it is a switched-off action (#Name).</summary>
		public bool Off;

		/// <summary>The list an action added here goes into (null: none).</summary>
		public JsonPath AddsTo;

		/// <summary>How deep it is in the tree (0 at the top).</summary>
		public int Depth;

		/// <summary>Its children, in order.</summary>
		public List<OutlineNode> Children = new List<OutlineNode>();

		/// <summary>Its key for the tree's open and selected state.</summary>
		public string Key => Kind + ":" + Path;

		/// <summary>It and all below it, in order.</summary>
		public IEnumerable<OutlineNode> All()
		{
			yield return this;
			foreach (OutlineNode node in Children.SelectMany(c => c.All()))
			{
				yield return node;
			}
		}
	}

	/// <summary>An ability's outline for the advanced view: its settings, its values, its events each with its actions (nested lists and events as children, in the game's order), its modifiers each with its events, and its AI; made again from the JSON after each change.</summary>
	public static class AbilityOutline
	{
		/// <summary>The outline of an ability's JSON.</summary>
		public static List<OutlineNode> Of(OrderedJson ability, AdvancedFormat format = null)
		{
			format = format ?? AdvancedFormat.Current;
			List<OutlineNode> top = new List<OutlineNode>
			{
				new OutlineNode { Kind = OutlineKind.Settings, Path = JsonPath.Root, Name = "" },
				new OutlineNode { Kind = OutlineKind.Values, Path = JsonPath.Root.Key(AdvancedFormat.ValuesField), Name = AdvancedFormat.ValuesField }
			};
			if (ability == null || !ability.IsObject)
			{
				return top;
			}
			foreach (KeyValuePair<string, OrderedJson> member in ability.Members.Where(m => AdvancedFormat.IsEventName(m.Key)))
			{
				top.Add(Event(member.Key, member.Value, JsonPath.Root.Key(member.Key), null, 0, format));
			}
			OrderedJson modifiers = ability[AdvancedFormat.ModifiersField];
			OutlineNode table = new OutlineNode { Kind = OutlineKind.Modifiers, Path = JsonPath.Root.Key(AdvancedFormat.ModifiersField), Name = AdvancedFormat.ModifiersField };
			top.Add(table);
			if (modifiers != null && modifiers.IsObject)
			{
				foreach (KeyValuePair<string, OrderedJson> modifier in modifiers.Members.Where(m => m.Value.IsObject))
				{
					JsonPath path = table.Path.Key(modifier.Key);
					OutlineNode node = new OutlineNode { Kind = OutlineKind.Modifier, Path = path, Name = modifier.Key, Modifier = modifier.Key, Depth = 1 };
					foreach (KeyValuePair<string, OrderedJson> member in modifier.Value.Members.Where(m => AdvancedFormat.IsEventName(m.Key)))
					{
						node.Children.Add(Event(member.Key, member.Value, path.Key(member.Key), modifier.Key, 2, format));
					}
					table.Children.Add(node);
				}
			}
			foreach (KeyValuePair<string, OrderedJson> member in ability.Members.Where(m => m.Key == AdvancedFormat.AiField || m.Key.StartsWith(AdvancedFormat.BrainPrefix, StringComparison.Ordinal)))
			{
				top.Add(new OutlineNode { Kind = OutlineKind.Ai, Path = JsonPath.Root.Key(member.Key), Name = member.Key });
			}
			return top;
		}

		/// <summary>Every node of an outline, in order.</summary>
		public static IEnumerable<OutlineNode> All(IEnumerable<OutlineNode> outline)
		{
			return outline.SelectMany(n => n.All());
		}

		/// <summary>The node of an outline at a path (of a kind, when given), or null.</summary>
		public static OutlineNode Find(IEnumerable<OutlineNode> outline, JsonPath path, OutlineKind? kind = null)
		{
			return All(outline).FirstOrDefault(n => n.Path.Equals(path) && (kind == null || n.Kind == kind));
		}

		private static OutlineNode Event(string name, OrderedJson list, JsonPath path, string modifier, int depth, AdvancedFormat format)
		{
			OutlineNode node = new OutlineNode { Kind = OutlineKind.Event, Path = path, Name = name, Modifier = modifier, AddsTo = path, Depth = depth, Off = name.StartsWith(AdvancedFormat.Off, StringComparison.Ordinal) };
			Actions(node, list, path, modifier, depth + 1, format);
			return node;
		}

		private static void Actions(OutlineNode parent, OrderedJson list, JsonPath path, string modifier, int depth, AdvancedFormat format)
		{
			if (list == null || !list.IsArray)
			{
				return;
			}
			for (int i = 0; i < list.Items.Count; i++)
			{
				OrderedJson item = list.Items[i];
				if (!item.IsObject || item.Members.Count != 1)
				{
					parent.Children.Add(new OutlineNode { Kind = OutlineKind.Action, Path = path.Index(i), Name = "", Modifier = modifier, Depth = depth });
					continue;
				}
				string name = item.Members[0].Key;
				JsonPath at = path.Index(i).Key(name);
				ActionSpec spec = format.Action(name);
				OutlineNode action = new OutlineNode { Kind = OutlineKind.Action, Path = at, Name = name, Spec = spec, Modifier = modifier, Depth = depth, Off = name.StartsWith(AdvancedFormat.Off, StringComparison.Ordinal) };
				OrderedJson parameters = item.Members[0].Value;
				if (spec != null && parameters.IsObject)
				{
					IReadOnlyList<ParamSpec> all = spec.Name == "CallFunction" ? spec.Params.Concat(format.FunctionParams(parameters["Function"]?.Text) ?? Array.Empty<ParamSpec>()).ToList() : spec.Params;
					List<ParamSpec> lists = all.Where(p => p.HoldsActions && parameters[p.Name] != null).ToList();
					foreach (ParamSpec held in lists)
					{
						JsonPath heldPath = at.Key(held.Name);
						if (held.Kind == ParamKind.Actions)
						{
							if (all.Count(p => p.Kind == ParamKind.Actions) == 1)
							{
								action.AddsTo = heldPath;
								Actions(action, parameters[held.Name], heldPath, modifier, depth + 1, format);
								continue;
							}
							OutlineNode inner = new OutlineNode { Kind = OutlineKind.List, Path = heldPath, Name = held.Name, Modifier = modifier, AddsTo = heldPath, Depth = depth + 1 };
							Actions(inner, parameters[held.Name], heldPath, modifier, depth + 2, format);
							action.Children.Add(inner);
						}
						else if (parameters[held.Name].IsObject)
						{
							foreach (KeyValuePair<string, OrderedJson> handler in parameters[held.Name].Members)
							{
								JsonPath handlerPath = heldPath.Key(handler.Key);
								OutlineNode inner = new OutlineNode { Kind = OutlineKind.Handler, Path = handlerPath, Name = handler.Key, Modifier = modifier, AddsTo = handlerPath, Depth = depth + 1 };
								Actions(inner, handler.Value, handlerPath, modifier, depth + 2, format);
								action.Children.Add(inner);
							}
						}
					}
				}
				parent.Children.Add(action);
			}
		}
	}
}
