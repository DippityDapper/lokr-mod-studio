using System;
using System.Collections.Generic;
using System.Linq;

namespace Lokr.Studio.Abilities.Advanced
{
	/// <summary>New actions, modifiers and values as the advanced editor adds them: an action with the parameters it needs filled with usual values (who: the target in reach, %TARGET or the iterator around it; an amount 1; a list empty; a target helper's radius 1; CallFunction's function and its own parameters), so the game's parser reads it at once; a modifier with what a status usually has.</summary>
	public static class ActionMaker
	{
		/// <summary>The usual value of a parameter (as text) for a new action: who it is on, an amount, a list, a name, by the parameter's name and kind.</summary>
		public static string Placeholder(string action, ParamSpec spec, string target = null)
		{
			string who = string.IsNullOrEmpty(target) ? "%TARGET" : target;
			if (spec.Names == NameKind.Sound || spec.Names == NameKind.Effect || spec.Names == NameKind.Projectile || spec.Names == NameKind.Unit)
			{
				string common = GameAbilityUsage.Game.ValuesOf(action, spec.Name, 1).FirstOrDefault(v => !v.StartsWith("%", StringComparison.Ordinal));
				if (!string.IsNullOrEmpty(common))
				{
					return common;
				}
			}
			switch (action + "." + spec.Name)
			{
				case "Knockback.Center":
					return "unitPosition(%CASTER)";
				case "MoveUnit.Target":
				case "LookAt.Target":
				case "PlayAnimation.Target":
				case "PlayActivityAnimation.Target":
				case "OverrideAnimation.Target":
				case "RemoveOverrideAnimation.Target":
				case "SetStat.Target":
				case "SetState.Target":
					return "%CASTER";
				case "MoveUnit.Position":
					return "%TARGET";
				case "LookAt.LookAt":
					return "unitPosition(%TARGET)";
				case "UnitRaiseMessage.Text":
					return "!";
				case "TrackingProjectile.SourcePos":
					return "unitPosition(%CASTER, #CastPoint)";
				case "TrackingProjectile.TargetPos":
					return "unitPosition(%TARGET)";
				case "SpawnUnit.UnitName":
					return "#OrcWarrior";
				case "SpawnUnit.Position":
					return "hexPosition(unitHex(%TARGET))";
				case "SpawnUnit.UnitGroup":
					return "@UnitGroup(OwnSide)";
				case "SpawnUnit.IsAI":
					return "1";
				case "CreateObjectList.Name":
					return "#list";
				case "AddObjectToList.List":
				case "EachInList.List":
					return "%list";
				case "EachInList.IteratorName":
					return "#item";
				case "AddObjectToList.Value":
					return who;
				case "SetToContext.Context":
					return "currentContext()";
				case "SetToContext.Key":
					return "#value";
				case "SetStat.Stat":
					return "#armor";
				case "SetState.State":
					return "#STUNNED";
				case "ApplyModifier.ModifierName":
				case "RemoveModifier.ModifierName":
					return "modifier_stunned";
				case "AttachEffect.EffectName":
					return "BarbarianBrutalStikeCastFXMega";
				case "PlaySound.Sound":
				case "StopSound.Sound":
					return "#Sfx_Hit";
				case "TriggerSkill.Skill":
					return "#common_melee_attack";
				case "AddHitTag.Tag":
					return "#MYTAG";
				case "ForceFXMegaWithTagToFinish.Tag":
					return "#tag";
				case "OverrideAnimation.BaseAnimationId":
				case "RemoveOverrideAnimation.BaseAnimationId":
					return "Stand";
				case "OverrideAnimation.NewAnimation":
					return "Attack";
				case "OverrideAnimation.OverrideId":
				case "RemoveOverrideAnimation.OverrideId":
					return "my_override";
				case "PlayAnimation.Animation":
				case "PlayActivityAnimation.Animation":
					return "Attack";
				case "QueueCinematic.Cinematic":
					return "#cinematic";
				case "AchievementIncrement.Achievement":
				case "AchievementClearProgress.Achievement":
					return "#achievement";
				case "AdventureSummaryIncrement.Id":
					return "#summary";
				case "UseThing.Thing":
					return "#thing";
				case "UseThing.Action":
					return "#use";
				case "ModifyHexPassable.Hex":
					return "unitHex(%TARGET)";
				case "ModifyHexPassable.Passable":
					return "0";
				case "ReturnStep.Step":
					return "%step";
				case "InvokeCallback.Callback":
					return "%callback";
				case "DestroyGO.Object":
					return "%object";
				case "StartLogicTick.Position":
					return "unitPosition(%CASTER)";
				case "AreaControl.Center":
				case "DebugRange.Center":
					return "unitHex(%TARGET)";
				case "AreaControl.From":
					return "%from";
				case "AreaControl.To":
					return "%to";
				case "Hit.Tags":
				case "QueueHit.Tags":
					return GameAbilityUsage.Game.ValuesOf(action, spec.Name, 1).FirstOrDefault() ?? "stringList(#TARGETED)";
				case "UnitTargetHelper.Center":
					return "%TARGET";
				case "Conditional.Condition":
					return "1";
				case "Delay.Time":
					return "0.5";
				case "Times.Times":
					return "2";
				case "CallFunction.Function":
					return GameAbilityUsage.Game.ValuesOf("CallFunction", "Function", 1).FirstOrDefault() ?? "";
				case "Hook.Action":
					return GameAbilityUsage.Game.ValuesOf("Hook", "Action", 1).FirstOrDefault() ?? "";
			}
			switch (spec.Name)
			{
				case "Target":
				case "AttackTarget":
				case "Unit":
					return who;
				case "Source":
					return "%SOURCE";
				case "BrainId":
					return "#Custom";
				case "Range":
				case "Radius":
				case "Strength":
				case "MaxDistance":
				case "Priority":
				case "Offset":
				case "TakeOver":
				case "Value":
					return "1";
			}
			switch (spec.Kind)
			{
				case ParamKind.Flags:
					return spec.Values.FirstOrDefault() ?? "";
				case ParamKind.Text:
				case ParamKind.Hook:
				case ParamKind.CSharpType:
					return spec.Name;
				default:
					return "1";
			}
		}

		/// <summary>A parameter's value as JSON for its kind: an empty list or object for lists, events, values passed and target helpers (a helper with its radius), else the text as an expression (a number as a number).</summary>
		public static OrderedJson Value(ParamSpec spec, string text)
		{
			switch (spec.Kind)
			{
				case ParamKind.Actions:
					return OrderedJson.Array();
				case ParamKind.Events:
				case ParamKind.Params:
				case ParamKind.StatTable:
				case ParamKind.StateTable:
					return OrderedJson.Object();
				case ParamKind.Object:
					OrderedJson helper = OrderedJson.Object();
					if (spec.ObjectName != null && AdvancedFormat.Current.Objects.TryGetValue(spec.ObjectName, out ActionSpec made))
					{
						foreach (ParamSpec part in made.Params.Where(p => p.Required || Shown(spec.ObjectName, p.Name)))
						{
							helper.Set(part.Name, Value(part, part.Name == "Radius" ? "1" : Placeholder(spec.ObjectName, part)));
						}
					}
					return helper;
				default:
					return AdvancedChecks.Written(spec, text);
			}
		}

		/// <summary>A new action item ({"Name": {parameters}}) of an action, its needed parameters filled (CallFunction's function's own too); target names who it is on (the iterator in reach, else %TARGET).</summary>
		public static OrderedJson New(ActionSpec spec, string target = null)
		{
			OrderedJson parameters = OrderedJson.Object();
			foreach (ParamSpec param in spec.Params.Where(p => p.Required || Shown(spec.Name, p.Name)))
			{
				parameters.Set(param.Name, Value(param, Placeholder(spec.Name, param, target)));
			}
			if (spec.Name == "CallFunction")
			{
				foreach (ParamSpec param in AdvancedFormat.Current.FunctionParams(parameters["Function"]?.Text) ?? Array.Empty<ParamSpec>())
				{
					if (param.Required && parameters[param.Name] == null)
					{
						parameters.Set(param.Name, Value(param, Placeholder(spec.Name, param, target)));
					}
				}
			}
			return OrderedJson.Object().Set(spec.Name, parameters);
		}

		/// <summary>Parameters a new action gets though the game doesn't need them, because it would do nothing without them (a removal's modifier, a sound's unit, a hit's damage list, a hit's tags: an untagged hit never runs its damage on the game's units; an area's centre: the game's filter fails without one).</summary>
		private static bool Shown(string action, string param)
		{
			switch (action + "." + param)
			{
				case "RemoveModifier.ModifierName":
				case "Hit.Tags":
				case "QueueHit.Tags":
				case "UnitTargetHelper.Center":
				case "Hit.InitActions":
				case "Hit.Actions":
				case "QueueHit.InitActions":
				case "ActOnTargets.Actions":
				case "Conditional.ElseActions":
				case "TrackingProjectile.Model":
				case "TrackingProjectile.Target":
				case "AttachEffect.Target":
				case "PlaySound.Unit":
				case "Debug.Text":
				case "LookAt.LookAt":
				case "UnitRaiseMessage.Text":
					return true;
				default:
					return false;
			}
		}

		/// <summary>A new modifier of a status: shown with an icon (and its priority), not passive, with its added and removed events empty.</summary>
		public static OrderedJson Modifier(string icon = null)
		{
			OrderedJson modifier = OrderedJson.Object().Set("Passive", OrderedJson.NumberText("0"));
			if (!string.IsNullOrEmpty(icon))
			{
				modifier.Set("Icon", icon).Set("IconPriority", OrderedJson.NumberText("1"));
			}
			modifier.Set("PropertiesAdd", OrderedJson.Object());
			modifier.Set("OnAdded", OrderedJson.Array());
			modifier.Set("OnRemoved", OrderedJson.Array());
			return modifier;
		}

		/// <summary>A new modifier id for an ability, not one it has: &lt;ability&gt;_status, then _2, _3, ....</summary>
		public static string ModifierId(OrderedJson ability, string abilityId, IEnumerable<string> taken = null)
		{
			HashSet<string> used = new HashSet<string>((ability?[AdvancedFormat.ModifiersField]?.Members ?? Array.Empty<KeyValuePair<string, OrderedJson>>()).Select(m => m.Key), StringComparer.Ordinal);
			used.UnionWith(taken ?? Enumerable.Empty<string>());
			string made = (string.IsNullOrEmpty(abilityId) ? "ability" : abilityId) + "_status";
			if (!used.Contains(made))
			{
				return made;
			}
			for (int n = 2; ; n++)
			{
				if (!used.Contains(made + "_" + n))
				{
					return made + "_" + n;
				}
			}
		}

		/// <summary>A new value name for an ability, not one it has: value, then value2, value3, ....</summary>
		public static string ValueName(OrderedJson ability, string wanted = "value")
		{
			HashSet<string> used = new HashSet<string>(AdvancedValues.All(ability).Select(v => v.name), StringComparer.Ordinal);
			if (!used.Contains(wanted))
			{
				return wanted;
			}
			for (int n = 2; ; n++)
			{
				if (!used.Contains(wanted + n))
				{
					return wanted + n;
				}
			}
		}
	}
}
