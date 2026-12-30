using System;
using System.Collections.Generic;
using System.Linq;

namespace Lokr.Studio.Abilities
{
	/// <summary>The parts of an ability a change from the one it was copied from is about, as codes.</summary>
	public static class AbilityChangeFields
	{
		public const string Kind = "kind";

		public const string Target = "target";

		public const string Reach = "reach";

		public const string MinReach = "min_reach";

		public const string Area = "area";

		public const string Amount = "amount";

		public const string Type = "type";

		public const string Status = "status";

		public const string Turns = "turns";

		public const string Size = "size";

		public const string Distance = "distance";

		public const string Who = "who";

		public const string Added = "added";

		public const string Removed = "removed";

		public const string Cooldown = "cooldown";

		public const string Cost = "cost";

		public const string Animation = "animation";

		public const string CastEffect = "cast_effect";

		public const string HitEffect = "hit_effect";

		public const string Projectile = "projectile";

		public const string Icon = "icon";

		public const string CanMiss = "can_miss";

		public const string Field = "field";
	}

	/// <summary>One way an ability differs from the one it was copied from, as a code (AbilityChangeFields; never words): which effect (0 its main one, 1 to 3 the following ones; -1 when it isn't an effect's) and, for an ability beyond the sentence, the JSON field that differs.</summary>
	public sealed class AbilityChange
	{
		public string Field;

		public int Clause = -1;

		public string Name;

		/// <summary>"amount at 0", for logs and tests.</summary>
		public override string ToString()
		{
			return Field + (Name != null ? " " + Name : "") + (Clause >= 0 ? " at " + Clause : "");
		}
	}

	/// <summary>What changed in a copied ability since it was copied ("Copy a game ability", design C): each part of what it does and how it looks that differs from the one it came from (field by field for abilities the sentence says; JSON field by JSON field for one beyond it), and each change, or all of them, reset to the original's value. The ids and text ids are never changes (a copy has its own).</summary>
	public static class AbilityChanges
	{
		/// <summary>The JSON fields never counted as changes: the copy's own text id.</summary>
		public static readonly IReadOnlyList<string> OwnFields = new[] { "LocalizationId" };

		/// <summary>The changes from the original to the ability now, in the order the sentence reads.</summary>
		public static List<AbilityChange> Of(AbilityDraft origin, AbilityDraft now)
		{
			List<AbilityChange> found = new List<AbilityChange>();
			if (origin == null || now == null)
			{
				return found;
			}
			if (origin.IsAdvanced || now.IsAdvanced)
			{
				OrderedJson was = AbilityJson.Write(origin);
				OrderedJson made = AbilityJson.Write(now);
				foreach (string name in was.Members.Select(m => m.Key).Concat(made.Members.Select(m => m.Key)).Distinct().Where(n => !OwnFields.Contains(n)))
				{
					OrderedJson a = was[name];
					OrderedJson b = made[name];
					if (a == null || b == null || !a.SameAs(b))
					{
						found.Add(new AbilityChange { Field = AbilityChangeFields.Field, Name = name });
					}
				}
				return found;
			}
			Add(found, origin.Kind != now.Kind, AbilityChangeFields.Kind);
			Add(found, origin.Target != now.Target, AbilityChangeFields.Target);
			Add(found, !origin.Reach.Equals(now.Reach), AbilityChangeFields.Reach);
			Add(found, origin.MinReach != now.MinReach, AbilityChangeFields.MinReach);
			Add(found, !origin.Area.Equals(now.Area), AbilityChangeFields.Area);
			List<AbilityEffect> before = origin.Effects.ToList();
			List<AbilityEffect> after = now.Effects.ToList();
			int offset = now.Main != null ? 0 : 1;
			for (int i = 0; i < Math.Min(before.Count, after.Count); i++)
			{
				AbilityEffect a = before[i];
				AbilityEffect b = after[i];
				int clause = i + offset;
				if (clause == 0 && origin.Kind != now.Kind)
				{
					continue;
				}
				if (a.What != b.What)
				{
					found.Add(new AbilityChange { Field = AbilityChangeFields.Removed, Clause = clause });
					found.Add(new AbilityChange { Field = AbilityChangeFields.Added, Clause = clause });
					continue;
				}
				Add(found, a.Who != b.Who, AbilityChangeFields.Who, clause);
				bool amounts = b.What == EffectKind.Damage || b.What == EffectKind.Heal;
				Add(found, amounts && !a.Amount.Equals(b.Amount), AbilityChangeFields.Amount, clause);
				Add(found, b.What == EffectKind.Damage && a.Type != b.Type, AbilityChangeFields.Type, clause);
				bool status = b.What == EffectKind.Status;
				Add(found, status && (a.Status != b.Status || a.StatusId != b.StatusId), AbilityChangeFields.Status, clause);
				Add(found, status && a.Turns != b.Turns, AbilityChangeFields.Turns, clause);
				Add(found, status && b.StatusId == null && AbilityEffect.Sized(b.Status) && a.Status == b.Status && a.Size != b.Size, AbilityChangeFields.Size, clause);
				Add(found, (b.What == EffectKind.Push || b.What == EffectKind.Pull) && a.Distance != b.Distance, AbilityChangeFields.Distance, clause);
			}
			for (int i = before.Count; i < after.Count; i++)
			{
				found.Add(new AbilityChange { Field = AbilityChangeFields.Added, Clause = i + offset });
			}
			for (int i = after.Count; i < before.Count; i++)
			{
				found.Add(new AbilityChange { Field = AbilityChangeFields.Removed, Clause = i + offset });
			}
			Add(found, origin.Cooldown != now.Cooldown, AbilityChangeFields.Cooldown);
			Add(found, origin.ApCost != now.ApCost, AbilityChangeFields.Cost);
			Add(found, (origin.Animation ?? "") != (now.Animation ?? ""), AbilityChangeFields.Animation);
			Add(found, (origin.CastEffect ?? "") != (now.CastEffect ?? ""), AbilityChangeFields.CastEffect);
			Add(found, (origin.HitEffect ?? "") != (now.HitEffect ?? ""), AbilityChangeFields.HitEffect);
			Add(found, (origin.Projectile ?? "") != (now.Projectile ?? ""), AbilityChangeFields.Projectile);
			Add(found, (origin.Icon ?? "") != (now.Icon ?? ""), AbilityChangeFields.Icon);
			Add(found, origin.CanMiss != now.CanMiss, AbilityChangeFields.CanMiss);
			return found;
		}

		/// <summary>The ability now with one change reset to the original's value (a new draft; the one given is left as it is), its parts made to fit together again.</summary>
		public static AbilityDraft Reset(AbilityDraft origin, AbilityDraft now, AbilityChange change)
		{
			if (origin == null || now == null || change == null)
			{
				return now;
			}
			if (change.Field == AbilityChangeFields.Field)
			{
				OrderedJson made = AbilityJson.Write(now).Clone();
				OrderedJson was = AbilityJson.Write(origin)[change.Name];
				if (was == null)
				{
					made.Remove(change.Name);
				}
				else
				{
					made.Set(change.Name, was.Clone());
				}
				return Reparsed(now.Id, made);
			}
			AbilityDraft copy = now.Clone();
			List<AbilityEffect> before = origin.Effects.ToList();
			int offset = copy.Main != null ? 0 : 1;
			AbilityEffect Original() => change.Clause - offset >= 0 && change.Clause - offset < before.Count ? before[change.Clause - offset] : null;
			AbilityEffect Mine() => change.Clause == 0 ? copy.Main : change.Clause - 1 >= 0 && change.Clause - 1 < copy.Then.Count ? copy.Then[change.Clause - 1] : null;
			AbilityEffect a = Original();
			AbilityEffect b = Mine();
			string field = change.Clause == 0 && (change.Field == AbilityChangeFields.Added || change.Field == AbilityChangeFields.Removed) ? AbilityChangeFields.Kind : change.Field;
			switch (field)
			{
				case AbilityChangeFields.Kind:
					copy.Kind = origin.Kind;
					copy.Target = origin.Target;
					copy.Main = origin.Main?.Clone();
					break;
				case AbilityChangeFields.Target:
					copy.Target = origin.Target;
					copy.Area = origin.Area;
					break;
				case AbilityChangeFields.Reach:
					copy.Reach = origin.Reach;
					break;
				case AbilityChangeFields.MinReach:
					copy.MinReach = origin.MinReach;
					break;
				case AbilityChangeFields.Area:
					copy.Area = origin.Area;
					break;
				case AbilityChangeFields.Who:
					if (a != null && b != null)
					{
						b.Who = a.Who;
					}
					break;
				case AbilityChangeFields.Amount:
					if (a != null && b != null)
					{
						b.Amount = a.Amount;
					}
					break;
				case AbilityChangeFields.Type:
					if (a != null && b != null)
					{
						b.Type = a.Type;
					}
					break;
				case AbilityChangeFields.Status:
					if (a != null && b != null)
					{
						b.Status = a.Status;
						b.Size = a.Size;
					}
					break;
				case AbilityChangeFields.Turns:
					if (a != null && b != null)
					{
						b.Turns = a.Turns;
					}
					break;
				case AbilityChangeFields.Size:
					if (a != null && b != null)
					{
						b.Size = a.Size;
					}
					break;
				case AbilityChangeFields.Distance:
					if (a != null && b != null)
					{
						b.Distance = a.Distance;
					}
					break;
				case AbilityChangeFields.Added:
					if (b != null && change.Clause >= 1)
					{
						if (a != null)
						{
							copy.Then[change.Clause - 1] = a.Clone();
						}
						else
						{
							copy.Then.RemoveAt(change.Clause - 1);
						}
					}
					break;
				case AbilityChangeFields.Removed:
					if (a != null && change.Clause >= 1)
					{
						if (b != null)
						{
							copy.Then[change.Clause - 1] = a.Clone();
						}
						else
						{
							copy.Then.Add(a.Clone());
						}
					}
					break;
				case AbilityChangeFields.Cooldown:
					copy.Cooldown = origin.Cooldown;
					break;
				case AbilityChangeFields.Cost:
					copy.ApCost = origin.ApCost;
					break;
				case AbilityChangeFields.Animation:
					copy.Animation = origin.Animation;
					break;
				case AbilityChangeFields.CastEffect:
					copy.CastEffect = origin.CastEffect;
					break;
				case AbilityChangeFields.HitEffect:
					copy.HitEffect = origin.HitEffect;
					break;
				case AbilityChangeFields.Projectile:
					copy.Projectile = origin.Projectile;
					break;
				case AbilityChangeFields.Icon:
					copy.Icon = origin.Icon;
					break;
				case AbilityChangeFields.CanMiss:
					copy.CanMiss = origin.CanMiss;
					break;
			}
			copy.Fix();
			return copy;
		}

		/// <summary>The original as the ability now would be with every change reset: its values, the ability now's id and text id.</summary>
		public static AbilityDraft ResetAll(AbilityDraft origin, AbilityDraft now)
		{
			if (origin == null || now == null)
			{
				return now;
			}
			if (origin.IsAdvanced)
			{
				OrderedJson made = AbilityJson.Write(origin).Clone();
				OrderedJson mine = AbilityJson.Write(now);
				foreach (string own in OwnFields)
				{
					made.Remove(own);
					if (mine[own] != null)
					{
						made.Set(own, mine[own].Clone());
					}
				}
				return Reparsed(now.Id, made);
			}
			AbilityDraft copy = origin.Clone();
			copy.Id = now.Id;
			copy.TextId = now.TextId;
			return copy;
		}

		/// <summary>An ability as it starts when copied under a new id: the original's values, no text id of its own (its name and description keys are the copy's); for one beyond the sentence its JSON without the original's text id.</summary>
		public static AbilityDraft Copied(AbilityDraft origin, string id)
		{
			if (origin.IsAdvanced)
			{
				OrderedJson made = AbilityJson.Write(origin).Clone();
				foreach (string own in OwnFields)
				{
					made.Remove(own);
				}
				return Reparsed(id, made);
			}
			AbilityDraft copy = origin.Clone();
			copy.Id = id;
			copy.TextId = null;
			return copy;
		}

		/// <summary>An ability's JSON object read again under an id (written out and parsed, so it is written as it now is).</summary>
		private static AbilityDraft Reparsed(string id, OrderedJson ability)
		{
			return AbilityJson.Read(id, OrderedJson.Parse(ability.ToString()));
		}

		private static void Add(List<AbilityChange> found, bool changed, string field, int clause = -1)
		{
			if (changed)
			{
				found.Add(new AbilityChange { Field = field, Clause = clause });
			}
		}
	}
}
