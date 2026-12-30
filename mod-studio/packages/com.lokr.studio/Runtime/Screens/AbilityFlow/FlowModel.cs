using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Abilities;
using Lokr.Studio.Abilities.Advanced;

namespace Lokr.Studio
{
	/// <summary>One lane of the flow view: an event of the ability (or of one of its own modifiers) as the advanced view's outline has it, its hat's words (the event's plain name and when it runs), its blocks in order, and the blocks whose flow jumps to it (a projectile landing, a status's own events).</summary>
	public sealed class FlowLane
	{
		/// <summary>The event's part of the outline.</summary>
		public OutlineNode Node;

		/// <summary>The event's name as written (OnAbilityAction, #OnTurnStarted ...).</summary>
		public string Event;

		/// <summary>The modifier whose event it is, or null for the ability's own.</summary>
		public string Modifier;

		/// <summary>The hat's words: the event's plain name.</summary>
		public string Title;

		/// <summary>When the event runs, in words, or null.</summary>
		public string Text;

		/// <summary>Whether the event is switched off (#Name: kept, never sent).</summary>
		public bool Off;

		/// <summary>Its blocks, in order.</summary>
		public List<FlowBlock> Blocks = new List<FlowBlock>();

		/// <summary>The blocks jumping here (by their path's text), in the order they come.</summary>
		public List<FlowBlock> From = new List<FlowBlock>();

		/// <summary>Its key: the event's path in the ability's JSON, as text.</summary>
		public string Key => Node.Path.ToString();

		/// <summary>The list its blocks are in (the event's array).</summary>
		public JsonPath List => Node.Path;
	}

	/// <summary>One of a block's key values as a chip on it: the parameter's name, its spec, where it is in the ability's JSON and its words ("Damage: 4 (= 4 for Gerald)").</summary>
	public sealed class FlowValue
	{
		/// <summary>The parameter's name as the game writes it.</summary>
		public string Name;

		/// <summary>The parameter's spec.</summary>
		public ParamSpec Spec;

		/// <summary>Where its value is in the ability's JSON.</summary>
		public JsonPath Path;

		/// <summary>Its words on the chip.</summary>
		public string Words;

		/// <summary>The ability's own value it reads (%name or expr(%name)), or null: a chip of one changes that value, so every action reading it follows and the sentence keeps saying it.</summary>
		public string Named;

		/// <summary>Where the value it reads is (in the ability's values), or null.</summary>
		public JsonPath ValuePath;

		/// <summary>The value's type (FIELD_FLOAT, FIELD_INTEGER, FIELD_EXPRESSION ...), or null.</summary>
		public string ValueType;
	}

	/// <summary>One block of the flow view: an action as the advanced view's outline has it, its words (plain name, a line of its own such as an "if"'s condition, its key values in words), the lists it holds as the arms of a C-shaped block, where the flow jumps from it, its group (its colour) and whether it is switched off or not an action the game has.</summary>
	public sealed class FlowBlock
	{
		/// <summary>The action's part of the outline.</summary>
		public OutlineNode Node;

		/// <summary>Its plain name.</summary>
		public string Title;

		/// <summary>A line of its own under its name (an "if"'s condition in words), or null.</summary>
		public string Head;

		/// <summary>Its key values in words ("Damage: 4"), at most a few.</summary>
		public List<string> Values = new List<string>();

		/// <summary>Its key values as chips (the same as Values, with where each is).</summary>
		public List<FlowValue> Chips = new List<FlowValue>();

		/// <summary>The lists it holds, in the game's order (none: a plain block).</summary>
		public List<FlowArm> Arms = new List<FlowArm>();

		/// <summary>Where the flow jumps from it.</summary>
		public List<FlowJump> Jumps = new List<FlowJump>();

		/// <summary>Its group of actions, or null for one the game hasn't.</summary>
		public ActionGroup? Group;

		/// <summary>Whether it is switched off (#Name: kept, never run).</summary>
		public bool Off;

		/// <summary>How deep it is in its lane (0: in the lane itself).</summary>
		public int Depth;

		/// <summary>Its key: the action's path in the ability's JSON, as text (what the cast's trace names).</summary>
		public string Key => Node.Path.ToString();

		/// <summary>Its item in the list it is in (the action's path less its name).</summary>
		public JsonPath Item => AdvancedEdits.ItemOf(Node.Path);

		/// <summary>How many blocks it holds in its arms, all the way down.</summary>
		public int Inside => FlowModel.All(Arms.SelectMany(a => a.Blocks)).Count();
	}

	/// <summary>One arm of a C-shaped block: the list it is (the action itself for the one list it holds, else the list's or handler's part of the outline), the list's path, its words (null for an action's one list, whose name says it) and its blocks.</summary>
	public sealed class FlowArm
	{
		/// <summary>The part of the outline a click on the arm picks.</summary>
		public OutlineNode Node;

		/// <summary>The list's path in the ability's JSON.</summary>
		public JsonPath List;

		/// <summary>Its words ("If it holds", "Otherwise", "When it lands"), or null.</summary>
		public string Title;

		/// <summary>Its blocks, in order.</summary>
		public List<FlowBlock> Blocks = new List<FlowBlock>();
	}

	/// <summary>Where the flow jumps from a block: the lane it goes to (its key) and the words on the block's tag.</summary>
	public sealed class FlowJump
	{
		/// <summary>The lane's key.</summary>
		public string Lane;

		/// <summary>The tag's words ("Lands: When its projectile hits").</summary>
		public string Words;
	}

	/// <summary>The flow view's model of an ability, made from the advanced view's outline and JSON (so it never disagrees with the other views): a lane per event (the ability's, then each of its own modifiers'), each action a block in order, the lists an action holds as the arms of a C-shaped block, nested as deep as the ability goes, and the jumps from a projectile to its landing lanes and from a status given to its own lanes. Docs: mod-studio/docs/advanced-abilities.md (the flow view).</summary>
	public static class FlowModel
	{
		/// <summary>The actions whose shot lands in the projectile events of the ability (or modifier) they are in.</summary>
		public static readonly IReadOnlyCollection<string> Shots = new[] { "TrackingProjectile", "KeepProjectileGoing" };

		/// <summary>The lanes of an ability: its outline (AbilityOutline), its JSON, the stat names a unit can have (for formulas in words; null: not asked) and a formula's result for the caster in words (B1's AdvancedResults; null: none shown).</summary>
		public static List<FlowLane> Of(List<OutlineNode> outline, OrderedJson ability, IReadOnlyCollection<string> stats = null, Func<string, string> result = null)
		{
			List<FlowLane> lanes = new List<FlowLane>();
			if (outline == null)
			{
				return lanes;
			}
			foreach (OutlineNode node in outline)
			{
				if (node.Kind == OutlineKind.Event)
				{
					lanes.Add(Lane(node, null, ability, stats, result));
				}
				else if (node.Kind == OutlineKind.Modifiers)
				{
					foreach (OutlineNode modifier in node.Children.Where(c => c.Kind == OutlineKind.Modifier))
					{
						foreach (OutlineNode inner in modifier.Children.Where(c => c.Kind == OutlineKind.Event))
						{
							lanes.Add(Lane(inner, modifier.Name, ability, stats, result));
						}
					}
				}
			}
			Jumps(lanes, ability);
			return lanes;
		}

		/// <summary>Every block of some lanes, in order (each block before the blocks its arms hold).</summary>
		public static IEnumerable<FlowBlock> All(IEnumerable<FlowLane> lanes)
		{
			return lanes.SelectMany(l => All(l.Blocks));
		}

		/// <summary>Every block of a list of blocks and of their arms, in order.</summary>
		public static IEnumerable<FlowBlock> All(IEnumerable<FlowBlock> blocks)
		{
			foreach (FlowBlock block in blocks)
			{
				yield return block;
				foreach (FlowBlock inner in All(block.Arms.SelectMany(a => a.Blocks)))
				{
					yield return inner;
				}
			}
		}

		/// <summary>How deep the deepest block of a lane is (0: none nested).</summary>
		public static int DepthOf(FlowLane lane)
		{
			return All(lane.Blocks).Select(b => b.Depth).DefaultIfEmpty(0).Max();
		}

		private static FlowLane Lane(OutlineNode node, string modifier, OrderedJson ability, IReadOnlyCollection<string> stats, Func<string, string> result)
		{
			FlowLane lane = new FlowLane
			{
				Node = node,
				Event = node.Name,
				Modifier = modifier,
				Title = AdvancedWords.Event(node.Name, modifier != null),
				Text = AdvancedWords.EventText(node.Name, modifier != null),
				Off = node.Off
			};
			lane.Blocks.AddRange(node.Children.Where(c => c.Kind == OutlineKind.Action).Select(c => Block(c, 0, ability, stats, result)));
			return lane;
		}

		private static FlowBlock Block(OutlineNode node, int depth, OrderedJson ability, IReadOnlyCollection<string> stats, Func<string, string> result)
		{
			OrderedJson parameters = node.Path.In(ability);
			FlowBlock block = new FlowBlock
			{
				Node = node,
				Title = AdvancedWords.Title(node),
				Group = node.Spec?.Group,
				Off = node.Off,
				Depth = depth
			};
			if (node.Spec != null && parameters != null && parameters.IsObject)
			{
				block.Head = FlowWords.Head(node, parameters, ability, stats);
				block.Chips.AddRange(FlowWords.Chips(node, parameters, ability, stats, result));
				block.Values.AddRange(block.Chips.Select(c => c.Words));
			}
			if (node.AddsTo != null && node.AddsTo.Parent.Equals(node.Path))
			{
				FlowArm own = new FlowArm { Node = node, List = node.AddsTo };
				own.Blocks.AddRange(node.Children.Where(c => c.Kind == OutlineKind.Action).Select(c => Block(c, depth + 1, ability, stats, result)));
				block.Arms.Add(own);
				return block;
			}
			foreach (OutlineNode list in node.Children.Where(c => c.Kind == OutlineKind.List || c.Kind == OutlineKind.Handler))
			{
				FlowArm arm = new FlowArm { Node = list, List = list.Path, Title = list.Kind == OutlineKind.Handler ? StudioText.Get("ability_flow.arm.handler", ("event", list.Name)) : AdvancedWords.Title(list) };
				arm.Blocks.AddRange(list.Children.Where(c => c.Kind == OutlineKind.Action).Select(c => Block(c, depth + 1, ability, stats, result)));
				block.Arms.Add(arm);
			}
			return block;
		}

		/// <summary>Adds the jumps: from a projectile to the landing lanes of the ability (or modifier) it is in, and from a status given (ApplyModifier naming one of the ability's own modifiers) to that modifier's first lane; each lane jumped to knows the blocks jumping to it.</summary>
		private static void Jumps(List<FlowLane> lanes, OrderedJson ability)
		{
			foreach (FlowLane lane in lanes)
			{
				foreach (FlowBlock block in All(lane.Blocks))
				{
					string name = AdvancedWalk.Plain(block.Node.Name ?? "");
					if (Shots.Contains(name))
					{
						foreach (FlowLane landing in lanes.Where(l => l.Modifier == lane.Modifier && !l.Off && AdvancedWalk.ProjectileEvents.Contains(AdvancedWalk.Plain(l.Event))))
						{
							block.Jumps.Add(new FlowJump { Lane = landing.Key, Words = StudioText.Get("ability_flow.jump.lands", ("event", landing.Title)) });
							landing.From.Add(block);
						}
					}
					else if (name == "ApplyModifier")
					{
						string id = block.Node.Path.In(ability)?["ModifierName"]?.Text?.Trim();
						FlowLane first = id == null ? null : lanes.FirstOrDefault(l => l.Modifier == id);
						if (first != null)
						{
							block.Jumps.Add(new FlowJump { Lane = first.Key, Words = StudioText.Get("ability_flow.jump.status", ("status", FlowWords.Status(id))) });
							first.From.Add(block);
						}
					}
				}
			}
		}
	}
}
