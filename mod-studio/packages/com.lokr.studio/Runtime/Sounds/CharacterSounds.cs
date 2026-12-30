using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.IronJSON;
using Lokr.Studio.Characters;

namespace Lokr.Studio.Sounds
{
	/// <summary>A moment a unit plays a sound at, as its soundConfig names it: its key, the animation the fight plays with it (the stage plays it with the sound), whether only heroes have it (the hero room, promotions, victory) and the game's sound when none is set (walking's footsteps), if any.</summary>
	public sealed class SoundMoment
	{
		/// <summary>Its key in soundConfig.sounds.</summary>
		public string Key;

		/// <summary>The animation the fight plays with it.</summary>
		public string Animation;

		/// <summary>Whether only a hero plays it.</summary>
		public bool HeroOnly;

		/// <summary>What the game plays when the unit names no sound for it, or null for nothing.</summary>
		public string Default;
	}

	/// <summary>A character's sounds (its first level's soundConfig.sounds, as the game merges them over its parents: a level's own moment replaces its parent's, a blank one silences it): read into the draft, written back into its first level as only what differs from what it inherits (a moment it inherits taken out written blank), its asset id kept; and the moments the game plays (receiveDamage, receiveArmorDamage, death, startTurn, walk, step; a hero's selectHero, promote, victory, finalDeath), each with its animation.</summary>
	public static class CharacterSounds
	{
		/// <summary>The game's footsteps, which walking plays when a unit names none.</summary>
		public const string Footsteps = "krl_sfx_combatGeneric_softFootsteps_dirt";

		/// <summary>The moments the game plays, in the order shown.</summary>
		public static readonly IReadOnlyList<SoundMoment> Moments = new[]
		{
			new SoundMoment { Key = "receiveDamage", Animation = "TakeDamage" },
			new SoundMoment { Key = "receiveArmorDamage", Animation = "TakeDamage" },
			new SoundMoment { Key = "death", Animation = "Death" },
			new SoundMoment { Key = "startTurn", Animation = "Idle" },
			new SoundMoment { Key = "walk", Animation = "Walk", Default = Footsteps },
			new SoundMoment { Key = "step", Animation = "Walk" },
			new SoundMoment { Key = "selectHero", Animation = "Speak", HeroOnly = true },
			new SoundMoment { Key = "promote", Animation = "Victory", HeroOnly = true },
			new SoundMoment { Key = "victory", Animation = "Victory", HeroOnly = true },
			new SoundMoment { Key = "finalDeath", Animation = "Death", HeroOnly = true }
		};

		/// <summary>The moment of a key, or null for one the game doesn't play by itself.</summary>
		public static SoundMoment Moment(string key)
		{
			return Moments.FirstOrDefault(m => m.Key == key);
		}

		/// <summary>The moments a character of a kind has (an enemy's without a hero's own).</summary>
		public static IEnumerable<SoundMoment> For(CharacterKind kind)
		{
			return Moments.Where(m => kind == CharacterKind.Hero || !m.HeroOnly);
		}

		/// <summary>The sound a moment plays as the game decides it: the draft's own (blank: silent, null), else the game's default for it.</summary>
		public static string Played(CharacterDraft draft, string moment)
		{
			if (draft.Sounds.TryGetValue(moment, out string name))
			{
				return string.IsNullOrWhiteSpace(name) ? null : name.Trim();
			}
			return Moment(moment)?.Default;
		}

		/// <summary>The sounds of a unit as the game merges them over its chain (its farthest parent first, each nearer one's moments replacing).</summary>
		public static Dictionary<string, string> Merged(CharacterChain chain, string unitId)
		{
			return Merged(chain.Ancestry(unitId));
		}

		/// <summary>Reads a character's sounds from its chain into the draft.</summary>
		public static void Read(CharacterDraft draft, CharacterChain chain, string firstLevel)
		{
			draft.Sounds.Clear();
			foreach (KeyValuePair<string, string> sound in Merged(chain, firstLevel))
			{
				draft.Sounds[sound.Key] = sound.Value;
			}
		}

		private static readonly Dictionary<ICharacterSource, Dictionary<string, string>> groups = new Dictionary<ICharacterSource, Dictionary<string, string>>();

		/// <summary>The game's sounds that are a unit's voice lines, each with the sound group the game loads them from (a game unit's soundConfig.assetId, DynamicSoundGroupRangerSounds for the Ranger's): those only units of that group name (a sound units of other groups or none name too is one the game always has, a hit's), read once from the game's units.</summary>
		public static Dictionary<string, string> VoiceGroups(ICharacterSource game)
		{
			if (game == null)
			{
				return new Dictionary<string, string>();
			}
			lock (groups)
			{
				if (groups.TryGetValue(game, out Dictionary<string, string> known))
				{
					return known;
				}
				Dictionary<string, HashSet<string>> named = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
				foreach (string id in game.UnitIds)
				{
					JSONNode config = game.Unit(id)?.Own?["soundConfig"];
					if (CharacterJson.Missing(config) || !config.IsObject || CharacterJson.Missing(config["sounds"]))
					{
						continue;
					}
					string group = CharacterJson.Missing(config["assetId"]) ? "" : config["assetId"].Value;
					foreach (KeyValuePair<string, JSONNode> sound in config["sounds"].Linq.Where(s => s.Value.IsString && s.Value.Value.Length > 0))
					{
						if (!named.TryGetValue(sound.Value.Value, out HashSet<string> by))
						{
							named[sound.Value.Value] = by = new HashSet<string>(StringComparer.Ordinal);
						}
						by.Add(group);
					}
				}
				Dictionary<string, string> found = named.Where(n => n.Value.Count == 1 && n.Value.First().Length > 0).ToDictionary(n => n.Key, n => n.Value.First(), StringComparer.Ordinal);
				groups[game] = found;
				return found;
			}
		}

		/// <summary>The sound group a character's sounds need loaded (soundConfig.assetId): the group of the game's units' voice lines most of them are, or null when none is a game unit's voice line (the mod's own sounds, the game's always-loaded ones).</summary>
		public static string VoiceGroup(IEnumerable<string> sounds, ICharacterSource game)
		{
			Dictionary<string, string> known = VoiceGroups(game);
			return sounds.Where(s => !string.IsNullOrWhiteSpace(s) && known.ContainsKey(s.Trim())).Select(s => known[s.Trim()]).GroupBy(g => g).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Key).FirstOrDefault();
		}

		/// <summary>The sound group a unit's chain loads its voice from (its own soundConfig.assetId, else its nearest parent's), or null.</summary>
		public static string LoadedGroup(CharacterChain chain, string unitId)
		{
			foreach (CharacterUnit unit in chain.Ancestry(unitId))
			{
				JSONNode config = unit.Own?["soundConfig"];
				if (!CharacterJson.Missing(config) && config.IsObject && !CharacterJson.Missing(config["assetId"]) && config["assetId"].Value.Length > 0)
				{
					return config["assetId"].Value;
				}
			}
			return null;
		}

		/// <summary>Writes the draft's sounds into its first level's own soundConfig when they differ from what its files give now: the moments that differ from what it inherits, a moment it inherits but no longer has written blank, soundConfig taken out when nothing is left in it; and the sound group the game's voice lines among them are loaded from (assetId, VoiceGroup) when its chain loads another or none, else its asset id kept.</summary>
		public static void Write(CharacterDraft draft, CharacterChain chain, CharacterUnit first)
		{
			string voice = VoiceGroup(draft.Sounds.Values, chain.Game);
			if (voice != null && voice != LoadedGroup(chain, first.Id))
			{
				JSONNode had = first.Own["soundConfig"];
				if (CharacterJson.Missing(had) || !had.IsObject)
				{
					had = new JSONObject();
					first.Own["soundConfig"] = had;
				}
				had["assetId"] = voice;
				first.File.Changed = true;
			}
			if (Same(Merged(chain, first.Id), draft.Sounds))
			{
				return;
			}
			Dictionary<string, string> inherited = Merged(chain.Ancestry(first.Id).Skip(1));
			JSONObject own = new JSONObject();
			foreach (string key in Order(draft.Sounds.Keys))
			{
				string value = draft.Sounds[key] ?? "";
				if (!inherited.TryGetValue(key, out string from) || from != value)
				{
					own[key] = value;
				}
			}
			foreach (string key in Order(inherited.Keys.Where(k => !draft.Sounds.ContainsKey(k))))
			{
				own[key] = "";
			}
			JSONNode config = first.Own["soundConfig"];
			bool hasConfig = !CharacterJson.Missing(config) && config.IsObject;
			if (own.Count == 0)
			{
				if (hasConfig && config.HasKey("sounds"))
				{
					config.Remove("sounds");
					if (config.Count == 0)
					{
						first.Own.Remove("soundConfig");
					}
					first.File.Changed = true;
				}
				return;
			}
			if (!hasConfig)
			{
				config = new JSONObject();
				first.Own["soundConfig"] = config;
			}
			config["sounds"] = own;
			first.File.Changed = true;
		}

		/// <summary>Whether two sets of sounds are the same (blank and missing told apart).</summary>
		public static bool Same(IReadOnlyDictionary<string, string> a, IReadOnlyDictionary<string, string> b)
		{
			return a.Count == b.Count && a.All(p => b.TryGetValue(p.Key, out string other) && (other ?? "") == (p.Value ?? ""));
		}

		private static Dictionary<string, string> Merged(IEnumerable<CharacterUnit> ancestry)
		{
			Dictionary<string, string> sounds = new Dictionary<string, string>(StringComparer.Ordinal);
			foreach (CharacterUnit unit in ancestry.Reverse())
			{
				JSONNode config = unit.Own?["soundConfig"];
				JSONNode named = CharacterJson.Missing(config) || !config.IsObject ? null : config["sounds"];
				if (CharacterJson.Missing(named) || !named.IsObject)
				{
					continue;
				}
				foreach (KeyValuePair<string, JSONNode> sound in named.Linq)
				{
					sounds[sound.Key] = sound.Value.Value ?? "";
				}
			}
			return sounds;
		}

		private static IEnumerable<string> Order(IEnumerable<string> keys)
		{
			List<string> order = Moments.Select(m => m.Key).ToList();
			return keys.OrderBy(k => order.IndexOf(k) < 0 ? order.Count : order.IndexOf(k)).ThenBy(k => k, StringComparer.Ordinal).ToList();
		}
	}
}
