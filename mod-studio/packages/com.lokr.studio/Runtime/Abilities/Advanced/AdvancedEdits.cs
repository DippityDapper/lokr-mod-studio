using System;
using System.Collections.Generic;
using System.Linq;

namespace Lokr.Studio.Abilities.Advanced
{
	/// <summary>Changes to an ability's JSON, each giving a new copy (the one given is never changed, so a change can be undone by keeping it): a value set or taken out at a path (objects made on the way), an item put into a list, moved (in its list or into another), copied after itself or taken out, a member renamed or moved where it is, an action switched off (#Name, kept but not run) and on, an event, a modifier or an action added in its place.</summary>
	public static class AdvancedEdits
	{
		/// <summary>The ability with the value at a path set (a member replaced where it is or added last, a list item replaced); objects missing on the way are made.</summary>
		public static OrderedJson Set(OrderedJson ability, JsonPath path, OrderedJson value)
		{
			if (path.IsRoot)
			{
				return value.Detached();
			}
			OrderedJson copy = ability.Detached();
			OrderedJson parent = Make(copy, path.Parent);
			if (path.Last is int index)
			{
				if (parent != null && parent.IsArray && index >= 0 && index < parent.Items.Count)
				{
					parent.SetItem(index, value.Detached());
				}
				else if (parent != null && parent.IsArray && index == parent.Items.Count)
				{
					parent.Add(value.Detached());
				}
			}
			else if (parent != null && parent.IsObject)
			{
				parent.Set(path.LastKey, value.Detached());
			}
			return copy;
		}

		/// <summary>The ability without the value at a path (a member or a list item); unchanged when there is none.</summary>
		public static OrderedJson Remove(OrderedJson ability, JsonPath path)
		{
			if (path.IsRoot || path.In(ability) == null)
			{
				return ability;
			}
			OrderedJson copy = ability.Detached();
			OrderedJson parent = path.Parent.In(copy);
			if (path.Last is int index)
			{
				parent.RemoveAt(index);
			}
			else
			{
				parent.Remove(path.LastKey);
			}
			return copy;
		}

		/// <summary>The ability with an item put into the list at a path at a place (past the end: last); the list is made when missing.</summary>
		public static OrderedJson Insert(OrderedJson ability, JsonPath list, int index, OrderedJson item)
		{
			OrderedJson copy = ability.Detached();
			OrderedJson at = list.In(copy);
			if (at == null)
			{
				OrderedJson parent = Make(copy, list.Parent);
				if (parent == null || !parent.IsObject || list.LastKey == null)
				{
					return ability;
				}
				at = OrderedJson.Array();
				parent.Set(list.LastKey, at);
			}
			if (!at.IsArray)
			{
				return ability;
			}
			at.Insert(index, item.Detached());
			return copy;
		}

		/// <summary>The ability with a list's item moved to another place in the same list; unchanged when either place isn't in it.</summary>
		public static OrderedJson Move(OrderedJson ability, JsonPath item, int to)
		{
			OrderedJson list = item.Parent.In(ability);
			int from = item.LastIndex;
			if (list == null || !list.IsArray || from < 0 || from >= list.Items.Count || to < 0 || to >= list.Items.Count || to == from)
			{
				return ability;
			}
			OrderedJson copy = ability.Detached();
			OrderedJson at = item.Parent.In(copy);
			OrderedJson moved = at.Items[from];
			at.RemoveAt(from);
			at.Insert(to, moved);
			return copy;
		}

		/// <summary>The ability with a list's item moved to a place of another list (or of its own; the place counted in the list as it is before the move, past the end: last), and the item's path where it went; unchanged with a null path when either list isn't there, the list is inside the item, or the item would stay where it is.</summary>
		public static (OrderedJson ability, JsonPath path) MoveTo(OrderedJson ability, JsonPath item, JsonPath list, int index)
		{
			OrderedJson source = item.Parent.In(ability);
			OrderedJson target = list.In(ability);
			int from = item.LastIndex;
			if (source == null || !source.IsArray || from < 0 || from >= source.Items.Count || target == null || !target.IsArray || list.Within(item))
			{
				return (ability, null);
			}
			int to = Math.Max(0, Math.Min(index, target.Items.Count));
			bool same = list.Equals(item.Parent);
			if (same && (to == from || to == from + 1))
			{
				return (ability, null);
			}
			OrderedJson copy = ability.Detached();
			OrderedJson taken = item.Parent.In(copy);
			OrderedJson into = list.In(copy);
			OrderedJson moved = taken.Items[from];
			taken.RemoveAt(from);
			into.Insert(same && to > from ? to - 1 : to, moved);
			return (copy, PathOf(copy, moved));
		}

		/// <summary>The ability with one of an object's members moved to another place among them (counted as they are before the move; past the end: last), its value kept; unchanged when it would stay where it is.</summary>
		public static OrderedJson MoveMember(OrderedJson ability, JsonPath member, int index)
		{
			OrderedJson parent = member.Parent.In(ability);
			string key = member.LastKey;
			if (key == null || parent == null || !parent.IsObject)
			{
				return ability;
			}
			int from = -1;
			for (int i = 0; i < parent.Members.Count; i++)
			{
				if (parent.Members[i].Key == key)
				{
					from = i;
				}
			}
			int to = Math.Max(0, Math.Min(index, parent.Members.Count));
			if (from < 0 || to == from || to == from + 1)
			{
				return ability;
			}
			OrderedJson copy = ability.Detached();
			OrderedJson at = member.Parent.In(copy);
			at.InsertMember(to, key, at[key]);
			return copy;
		}

		/// <summary>The path of a value inside a JSON, found as that very value (not one alike), or null.</summary>
		public static JsonPath PathOf(OrderedJson root, OrderedJson value, JsonPath at = null)
		{
			at = at ?? JsonPath.Root;
			if (ReferenceEquals(root, value))
			{
				return at;
			}
			if (root == null)
			{
				return null;
			}
			for (int i = 0; i < root.Items.Count; i++)
			{
				JsonPath found = PathOf(root.Items[i], value, at.Index(i));
				if (found != null)
				{
					return found;
				}
			}
			foreach (KeyValuePair<string, OrderedJson> member in root.Members)
			{
				JsonPath found = PathOf(member.Value, value, at.Key(member.Key));
				if (found != null)
				{
					return found;
				}
			}
			return null;
		}

		/// <summary>The ability with a list's item copied after itself.</summary>
		public static OrderedJson Duplicate(OrderedJson ability, JsonPath item)
		{
			OrderedJson value = item.In(ability);
			if (value == null || item.LastIndex < 0)
			{
				return ability;
			}
			return Insert(ability, item.Parent, item.LastIndex + 1, value);
		}

		/// <summary>The ability with an object's member renamed where it is (its value kept); unchanged when the new key is taken.</summary>
		public static OrderedJson Rename(OrderedJson ability, JsonPath member, string newKey)
		{
			OrderedJson parent = member.Parent.In(ability);
			if (member.LastKey == null || parent == null || !parent.IsObject || parent[member.LastKey] == null || parent[newKey] != null)
			{
				return ability;
			}
			OrderedJson copy = ability.Detached();
			member.Parent.In(copy).Rename(member.LastKey, newKey);
			return copy;
		}

		/// <summary>The ability with a member put in at a place of its object (made when missing).</summary>
		public static OrderedJson InsertMember(OrderedJson ability, JsonPath objectPath, int index, string key, OrderedJson value)
		{
			OrderedJson copy = ability.Detached();
			OrderedJson at = Make(copy, objectPath);
			if (at == null || !at.IsObject)
			{
				return ability;
			}
			at.InsertMember(index, key, value.Detached());
			return copy;
		}

		/// <summary>The path of an action's item in its list (its last step a place) from the path of its parameters (".../[2]/Damage"), or the path itself when it is one.</summary>
		public static JsonPath ItemOf(JsonPath action)
		{
			return action.Last is string && action.Depth > 0 && action.Parent.Last is int ? action.Parent : action;
		}

		/// <summary>The ability with an action switched off (its name written #Name: kept in the file, not run) or on again; the action's new path (its parameters').</summary>
		public static (OrderedJson ability, JsonPath path) Switch(OrderedJson ability, JsonPath action, bool on)
		{
			string name = action.LastKey;
			if (name == null)
			{
				return (ability, action);
			}
			bool off = name.StartsWith(AdvancedFormat.Off, StringComparison.Ordinal);
			if (off != on)
			{
				return (ability, action);
			}
			string renamed = on ? name.Substring(AdvancedFormat.Off.Length) : AdvancedFormat.Off + name;
			return (Rename(ability, action, renamed), action.Parent.Key(renamed));
		}

		/// <summary>The ability with an event added (an empty list of actions): an ability's after its other events (before its modifiers and AI), a modifier's last.</summary>
		public static OrderedJson AddEvent(OrderedJson ability, JsonPath owner, string name)
		{
			OrderedJson at = owner.In(ability);
			if (at != null && at[name] != null)
			{
				return ability;
			}
			int index = at == null ? 0 : at.Members.Count;
			if (owner.IsRoot && at != null)
			{
				int lastEvent = -1;
				int firstAfter = -1;
				for (int i = 0; i < at.Members.Count; i++)
				{
					string key = at.Members[i].Key;
					if (AdvancedFormat.IsEventName(key))
					{
						lastEvent = i;
					}
					else if (firstAfter < 0 && (key == AdvancedFormat.ModifiersField || key == AdvancedFormat.AiField || key.StartsWith(AdvancedFormat.BrainPrefix, StringComparison.Ordinal)))
					{
						firstAfter = i;
					}
				}
				index = lastEvent >= 0 ? lastEvent + 1 : firstAfter >= 0 ? firstAfter : at.Members.Count;
			}
			return InsertMember(ability, owner, index, name, OrderedJson.Array());
		}

		/// <summary>The ability with a modifier added under Modifiers (made after its events when missing) with these fields.</summary>
		public static OrderedJson AddModifier(OrderedJson ability, string id, OrderedJson modifier)
		{
			OrderedJson table = ability[AdvancedFormat.ModifiersField];
			OrderedJson copy = ability;
			if (table == null)
			{
				int index = 0;
				for (int i = 0; i < ability.Members.Count; i++)
				{
					string key = ability.Members[i].Key;
					if (key == AdvancedFormat.AiField || key.StartsWith(AdvancedFormat.BrainPrefix, StringComparison.Ordinal))
					{
						break;
					}
					index = i + 1;
				}
				copy = InsertMember(ability, JsonPath.Root, index, AdvancedFormat.ModifiersField, OrderedJson.Object());
			}
			return Set(copy, JsonPath.Root.Key(AdvancedFormat.ModifiersField).Key(id), modifier);
		}

		/// <summary>The ability with a modifier renamed, and every action of it naming the modifier (ModifierName, AutoRemoveModifierIds) changed to the new name; unchanged when the new name is taken.</summary>
		public static OrderedJson RenameModifier(OrderedJson ability, string id, string newId)
		{
			JsonPath path = JsonPath.Root.Key(AdvancedFormat.ModifiersField).Key(id);
			OrderedJson renamed = Rename(ability, path, newId);
			if (ReferenceEquals(renamed, ability))
			{
				return ability;
			}
			return Names(renamed, id, newId);
		}

		/// <summary>The ability with every ModifierName naming a modifier changed to another name (its actions and its modifiers' AutoRemoveModifierIds).</summary>
		private static OrderedJson Names(OrderedJson value, string old, string replacement)
		{
			switch (value.Kind)
			{
				case OrderedJson.Kinds.Array:
					OrderedJson array = OrderedJson.Array();
					foreach (OrderedJson item in value.Items)
					{
						array.Add(Names(item, old, replacement));
					}
					return array;
				case OrderedJson.Kinds.Object:
					OrderedJson made = OrderedJson.Object();
					foreach (KeyValuePair<string, OrderedJson> member in value.Members)
					{
						if (member.Key == "ModifierName" && member.Value.IsString && member.Value.Text.Trim() == old)
						{
							made.Set(member.Key, OrderedJson.String(replacement));
						}
						else if (member.Key == "AutoRemoveModifierIds" && member.Value.IsString)
						{
							made.Set(member.Key, OrderedJson.String(string.Join(",", member.Value.Text.Split(',').Select(p => p.Trim() == old ? replacement : p))));
						}
						else
						{
							made.Set(member.Key, Names(member.Value, old, replacement));
						}
					}
					return made;
				default:
					return value;
			}
		}

		/// <summary>The value at a path, the objects on the way made when missing (null when a step goes through something that isn't an object or a list).</summary>
		private static OrderedJson Make(OrderedJson root, JsonPath path)
		{
			OrderedJson at = root;
			foreach (object step in path.Steps)
			{
				if (step is int index)
				{
					if (!at.IsArray || index < 0 || index >= at.Items.Count)
					{
						return null;
					}
					at = at.Items[index];
				}
				else
				{
					if (!at.IsObject)
					{
						return null;
					}
					OrderedJson next = at[(string)step];
					if (next == null)
					{
						next = OrderedJson.Object();
						at.Set((string)step, next);
					}
					at = next;
				}
			}
			return at;
		}
	}
}
