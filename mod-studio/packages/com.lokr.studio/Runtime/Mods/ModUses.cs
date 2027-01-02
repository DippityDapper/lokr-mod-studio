using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;
using Lokr.Studio.Art;
using Lokr.Studio.Characters;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The kinds of thing one mod can use from another, as codes (ModUses' words: needs.kind.*).</summary>
	public static class ModUseKinds
	{
		public const string Unit = "unit";
		public const string Ability = "ability";
		public const string Status = "status";
		public const string Effect = "effect";
		public const string Projectile = "projectile";
		public const string Particle = "particle";
		public const string Variant = "variant";
		public const string Sound = "sound";
		public const string Music = "music";
		public const string Picture = "picture";
		public const string Body = "body";
		public const string Map = "map";
		public const string Battlefield = "battlefield";
		public const string Piece = "piece";
		public const string Marker = "marker";
		public const string Comic = "comic";
		public const string Text = "text";
		public const string Code = "code";
		public const string Hook = "hook";
		public const string Patch = "patch";
	}

	/// <summary>One thing a mod uses from another: its kind (ModUseKinds, or a content kind folder's name: quests, items, ...), its id, what in the mod uses it (a character's or an ability's id, else its file's name), where in that (a field's key, a pick's level) and the mod's file it is in.</summary>
	public sealed class ModUse
	{
		/// <summary>What it is.</summary>
		public string Kind;

		/// <summary>Its id in the other mod.</summary>
		public string Id;

		/// <summary>What in the mod uses it: a unit's or character's id, an ability's id, else its file's name.</summary>
		public string Thing;

		/// <summary>Whether Thing is one of the mod's abilities (its name then comes from the mod's text).</summary>
		public bool ThingIsAbility;

		/// <summary>The key it is under (the field naming it, or the key it is itself: an action's name).</summary>
		public string Field;

		/// <summary>The level a pick is at ("2"), or null.</summary>
		public string Level;

		/// <summary>The mod's file it is in, relative to the mod.</summary>
		public string File;

		/// <summary>The kind and id as one key ("ability:proto_earthshatter"), as needs remember it.</summary>
		public string Key => Kind + ":" + Id;
	}

	/// <summary>Another mod of the folder with what a mod uses of it, each thing once (the first place it is used kept), in the order found.</summary>
	public sealed class ModUsesOf
	{
		/// <summary>The other mod.</summary>
		public StudioMod Mod;

		/// <summary>What the mod uses of it.</summary>
		public List<ModUse> Uses = new List<ModUse>();
	}

	/// <summary>What a mod uses from the other mods of its folder: every id its content files name (each key and text value of its JSON, and each #name in an expression; its text, C#, sources and kit left aside) that another mod of the folder defines and neither the mod itself nor the game has, read where the game reads them (ContentPackages' kind folders at the mod's root, in the old layout and in packages; ModFolders' particles, variants, ui and asset folders: art, rig, sounds, music, effects, projectiles, maps, battlefields), and each of its patches of a file another mod brings (the game loads a patch only after the file it patches). What a mod defines: its units and characters, abilities and their statuses, items and map modifiers by key, its other content files by name and id (quests, encounters, loot tables, adventures, atlases, ...), its particle effects and variants, its pictures, sounds, music, bodies, sprite effects, projectiles, maps, pieces, markers, comics and battlefields by folder or file name as the game indexes them (ModAssets), its text keys, its C#'s registrations ([...Type("name")]) and hooks (a [ContentHooks] class's methods).</summary>
	public static class ModUses
	{
		/// <summary>The shortest id counted (shorter ones are too likely to be a word or a number by chance).</summary>
		public const int ShortestId = 3;

		private static readonly Regex Named = new Regex("#([A-Za-z_][A-Za-z0-9_.\\-]*)");

		private static readonly Regex Registration = new Regex("\\[\\s*(?:[A-Za-z0-9_.]*\\.)?[A-Za-z0-9_]+Type\\s*\\(\\s*\"([^\"]+)\"");

		private static readonly Regex HooksClass = new Regex("\\[\\s*ContentHooks\\s*\\][^{]*?\\bclass\\s+([A-Za-z_][A-Za-z0-9_]*)", RegexOptions.Singleline);

		private static readonly Regex StaticMethod = new Regex("\\bpublic\\s+static\\s+[A-Za-z0-9_<>,\\[\\]\\s.]+?\\s+([A-Za-z_][A-Za-z0-9_]*)\\s*\\(");

		private static readonly HashSet<string> KeyedKinds = new HashSet<string>(StringComparer.Ordinal) { "items", "mapmodifiers" };

		private static readonly string[] ImageEnds = { ".png", ".jpg", ".jpeg" };

		private static Dictionary<string, string> gameKinds;

		private static ContentSet gameKindsOf;

		/// <summary>The other mods of the mod's folder it uses something of (on or off: a mod switched off is still needed), each with what it uses, the mods by the order the folder lists them; none when the mod has no mod.json.</summary>
		public static List<ModUsesOf> Of(string modRoot)
		{
			List<ModUsesOf> found = new List<ModUsesOf>();
			StudioMod own = string.IsNullOrWhiteSpace(modRoot) ? null : StudioMods.Read(modRoot);
			if (own == null)
			{
				return found;
			}
			List<StudioMod> others = OtherMods.Of(modRoot).Where(m => m.readable && m.Id != own.Id && m.Id != ModPack.CoreId).ToList();
			if (others.Count == 0)
			{
				return found;
			}
			Dictionary<string, string> ownOffers = OffersOf(own.Root);
			Dictionary<string, (StudioMod mod, string kind)> offered = new Dictionary<string, (StudioMod, string)>(StringComparer.Ordinal);
			foreach (StudioMod other in others.OrderBy(m => m.Enabled && m.Problem == null ? 1 : 0))
			{
				foreach (KeyValuePair<string, string> offer in OffersOf(other.Root))
				{
					if (!ownOffers.ContainsKey(offer.Key))
					{
						offered[offer.Key] = (other, offer.Value);
					}
				}
			}
			Dictionary<string, ModUsesOf> byMod = new Dictionary<string, ModUsesOf>(StringComparer.Ordinal);
			HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
			List<(ModUse use, StudioMod mod)> candidates = new List<(ModUse, StudioMod)>();
			foreach ((string path, string folderKind) in ContentFiles(own.Root))
			{
				JSONNode root = ReadJson(path);
				if (root == null)
				{
					continue;
				}
				string relative = Relative(own.Root, path);
				string fileName = NameOf(path);
				if (fileName.EndsWith(ContentFileSystem.PatchSuffix, StringComparison.OrdinalIgnoreCase))
				{
					string target = fileName.Substring(0, fileName.Length - ContentFileSystem.PatchSuffix.Length);
					if (folderKind != null && offered.TryGetValue(target, out (StudioMod mod, string kind) patched) && patched.kind == folderKind)
					{
						candidates.Add((new ModUse { Kind = ModUseKinds.Patch, Id = target, Thing = target, Field = ModUseKinds.Patch, File = relative }, patched.mod));
					}
				}
				Walk(root, new List<string>(), (value, keys, isKey) =>
				{
					foreach (string named in isKey ? new[] { value } : Names(value, keys.Count > 0 ? keys[keys.Count - 1] : null))
					{
						if (!offered.TryGetValue(named, out (StudioMod mod, string kind) offer))
						{
							continue;
						}
						ModUse use = Place(folderKind, fileName, keys, named, offer.kind, relative);
						if (isKey && use.Thing != named)
						{
							use.Field = KeyField;
						}
						candidates.Add((use, offer.mod));
					}
				});
			}
			foreach ((ModUse use, StudioMod mod) in candidates)
			{
				if (GameHas(use.Kind, use.Id) || !seen.Add(mod.Id + "\n" + use.Key))
				{
					continue;
				}
				if (!byMod.TryGetValue(mod.Id, out ModUsesOf of))
				{
					of = byMod[mod.Id] = new ModUsesOf { Mod = mod };
				}
				of.Uses.Add(use);
			}
			foreach (StudioMod other in others)
			{
				if (byMod.TryGetValue(other.Id, out ModUsesOf of) && !found.Contains(of))
				{
					found.Add(of);
				}
			}
			return found;
		}

		/// <summary>What a mod defines, by id (the kind of the first found), as ModUses reads it; ids shorter than ShortestId or without a letter left out.</summary>
		public static Dictionary<string, string> OffersOf(string modRoot)
		{
			Dictionary<string, string> offers = new Dictionary<string, string>(StringComparer.Ordinal);
			void Offer(string id, string kind)
			{
				if (Countable(id) && !offers.ContainsKey(id))
				{
					offers[id] = kind;
				}
			}
			if (string.IsNullOrWhiteSpace(modRoot) || !Directory.Exists(modRoot))
			{
				return offers;
			}
			foreach (KeyValuePair<string, string> kind in ContentPackages.Kinds)
			{
				foreach (string path in JsonFiles(ContentPackages.ModFoldersOnDisk(kind.Value, modRoot)))
				{
					string name = NameOf(path);
					if (name.EndsWith(ContentFileSystem.PatchSuffix, StringComparison.OrdinalIgnoreCase))
					{
						continue;
					}
					foreach ((string id, string what) in KindOffers(kind.Key, name, ReadJson(path)))
					{
						Offer(id, what);
					}
				}
			}
			foreach (string path in JsonFiles(ModFolders.In(modRoot, ModFolders.Particles)))
			{
				Offer(NameOf(path), ModUseKinds.Particle);
			}
			foreach (string path in JsonFiles(ModFolders.In(modRoot, ModFolders.Variants)))
			{
				Offer(NameOf(path), ModUseKinds.Variant);
			}
			foreach ((string folder, string bundle) in AssetFolders(modRoot))
			{
				foreach ((string id, string what) in AssetOffers(folder, bundle))
				{
					Offer(id, what);
				}
			}
			foreach (string path in JsonFiles(ModFolders.In(modRoot, ModFolders.Strings), false))
			{
				JSONNode table = ReadJson(path);
				if (table != null && table.IsObject)
				{
					foreach (KeyValuePair<string, JSONNode> text in table.Linq)
					{
						Offer(text.Key, ModUseKinds.Text);
					}
				}
			}
			foreach (string path in Files(ModFolders.In(modRoot, ModFolders.Scripts), "*.cs"))
			{
				string code = Read(path) ?? "";
				foreach (Match registered in Registration.Matches(code))
				{
					Offer(registered.Groups[1].Value, ModUseKinds.Code);
				}
				foreach (Match hooks in HooksClass.Matches(code))
				{
					foreach (Match method in StaticMethod.Matches(code))
					{
						Offer(hooks.Groups[1].Value + "." + method.Groups[1].Value, ModUseKinds.Hook);
					}
				}
			}
			return offers;
		}

		/// <summary>What one use is in words, as a sentence piece: what in the mod uses it, where, and the thing with the mod it is from ("ProtoBlade's level 2 pick uses Earthshatter from Pixel Prototype").</summary>
		public static string Words(ModUse use, StudioMod from, string modRoot)
		{
			if (use.Kind == ModUseKinds.Patch)
			{
				return StudioText.Get("needs.use_patch", ("id", use.Id), ("mod", from?.Name ?? ""));
			}
			return StudioText.Get("needs.use", ("thing", ThingWords(use, modRoot)), ("place", PlaceWords(use)), ("what", WhatWords(use, from)), ("mod", from?.Name ?? ""));
		}

		/// <summary>The thing used in words: an ability by its name in the other mod's text, else its kind and id ("the effect BladeTakeoff").</summary>
		public static string WhatWords(ModUse use, StudioMod from)
		{
			if (use.Kind == ModUseKinds.Ability && from != null)
			{
				string name = AbilityFiles.NameOf(from.Root, use.Id, StudioText.Current.Code);
				if (!string.IsNullOrEmpty(name) && name != use.Id)
				{
					return name;
				}
			}
			return StudioText.Get("needs.what", ("kind", KindWords(use.Kind)), ("id", use.Id));
		}

		/// <summary>A kind of thing in words ("ability", "sprite effect", "quest", ...); a content kind folder Mod Studio has no word for by its folder's name.</summary>
		public static string KindWords(string kind)
		{
			switch (kind)
			{
				case ModUseKinds.Unit: return StudioText.Get("needs.kind.unit");
				case ModUseKinds.Ability: return StudioText.Get("needs.kind.ability");
				case ModUseKinds.Status: return StudioText.Get("needs.kind.status");
				case ModUseKinds.Effect: return StudioText.Get("needs.kind.effect");
				case ModUseKinds.Projectile: return StudioText.Get("needs.kind.projectile");
				case ModUseKinds.Particle: return StudioText.Get("needs.kind.particle");
				case ModUseKinds.Variant: return StudioText.Get("needs.kind.variant");
				case ModUseKinds.Sound: return StudioText.Get("needs.kind.sound");
				case ModUseKinds.Music: return StudioText.Get("needs.kind.music");
				case ModUseKinds.Picture: return StudioText.Get("needs.kind.picture");
				case ModUseKinds.Body: return StudioText.Get("needs.kind.body");
				case ModUseKinds.Map: return StudioText.Get("needs.kind.map");
				case ModUseKinds.Battlefield: return StudioText.Get("needs.kind.battlefield");
				case ModUseKinds.Piece: return StudioText.Get("needs.kind.piece");
				case ModUseKinds.Marker: return StudioText.Get("needs.kind.marker");
				case ModUseKinds.Comic: return StudioText.Get("needs.kind.comic");
				case ModUseKinds.Text: return StudioText.Get("needs.kind.text");
				case ModUseKinds.Code: return StudioText.Get("needs.kind.code");
				case ModUseKinds.Hook: return StudioText.Get("needs.kind.hook");
				case ModUseKinds.Patch: return StudioText.Get("needs.kind.patch");
				case "quests": return StudioText.Get("needs.kind.quest");
				case "encounters": return StudioText.Get("needs.kind.encounter");
				case "items": return StudioText.Get("needs.kind.item");
				case "loottables": return StudioText.Get("needs.kind.loot_table");
				case "mapmodifiers": return StudioText.Get("needs.kind.map_buff");
				case "assigners": return StudioText.Get("needs.kind.assigner");
				case "adventures": return StudioText.Get("needs.kind.adventure");
				case "atlases": return StudioText.Get("needs.kind.atlas");
				default: return kind ?? "";
			}
		}

		/// <summary>What in the mod uses it in words: one of its abilities by its name, else its id or file's name.</summary>
		public static string ThingWords(ModUse use, string modRoot)
		{
			if (use.ThingIsAbility && modRoot != null)
			{
				string name = AbilityFiles.NameOf(modRoot, use.Thing, StudioText.Current.Code);
				if (!string.IsNullOrEmpty(name))
				{
					return name;
				}
			}
			return use.Thing;
		}

		/// <summary>Where in it, in words: a pick's level ("level 2 pick"), a field Mod Studio knows by name (basic attack, always has, body, parent, effect, status, icon, sound, a C# action or hook), else the field's key.</summary>
		public static string PlaceWords(ModUse use)
		{
			if (use.Level != null)
			{
				return StudioText.Get("needs.place.pick", ("level", use.Level));
			}
			switch (use.Field ?? "")
			{
				case "defaultSkill": return StudioText.Get("needs.place.basic_attack");
				case "skills": return StudioText.Get("needs.place.always_has");
				case "skillPool": return StudioText.Get("needs.place.skill_pool");
				case "Model":
				case "MetaExo": return StudioText.Get("needs.place.body");
				case "base":
				case Lokr.Studio.Abilities.Advanced.AdvancedFormat.ParentField: return StudioText.Get("needs.place.parent");
				case "ModifierName": return StudioText.Get("needs.place.status");
				case "Icon":
				case "icon": return StudioText.Get("needs.place.icon");
				case "hook": return StudioText.Get("needs.place.hook");
				case KeyField: return StudioText.Get("needs.place.action");
			}
			string field = use.Field ?? "";
			if (field.EndsWith("FX", StringComparison.Ordinal) || field.EndsWith("FXId", StringComparison.Ordinal) || field.IndexOf("Effect", StringComparison.Ordinal) >= 0)
			{
				return StudioText.Get("needs.place.effect");
			}
			if (field.IndexOf("Sound", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				return StudioText.Get("needs.place.sound");
			}
			return StudioText.Get("needs.place.field", ("field", field));
		}

		/// <summary>The Field of a thing used as a key of its own (an ability action of another mod's C#, by its name).</summary>
		public const string KeyField = "$key";

		/// <summary>Whether the game itself has this thing (so a mod naming it needs no other mod, even when another replaces the game's): its units, abilities, statuses, text and sounds, and its content files by name and key, read once a session from the game's own content (StudioContent.Game).</summary>
		public static bool GameHas(string kind, string id)
		{
			switch (kind)
			{
				case ModUseKinds.Unit:
					return ContentCharacterSource.Game.Unit(id) != null;
				case ModUseKinds.Ability:
					return ContentCharacterSource.Game.AbilityJson(id) != null;
				case ModUseKinds.Status:
					return ContentCharacterSource.Game.ModifierJson(id) != null;
				case ModUseKinds.Text:
					return ContentCharacterSource.Game.Text(id, StudioText.English) != null;
				case ModUseKinds.Sound:
					return Lokr.Studio.Sounds.GameSounds.Has(id);
				case ModUseKinds.Patch:
					return false;
				default:
					return ContentPackages.Kinds.ContainsKey(kind) && GameKinds().ContainsKey(id);
			}
		}

		/// <summary>The game's own content files' ids by kind folder, read once a session from its content (ContentFileSystem.LoadFolder, core only).</summary>
		private static Dictionary<string, string> GameKinds()
		{
			ContentSet game = StudioContent.Game;
			if (gameKinds != null && gameKindsOf == game)
			{
				return gameKinds;
			}
			Dictionary<string, string> ids = new Dictionary<string, string>(StringComparer.Ordinal);
			using (ContentSet.Use(game))
			{
				foreach (KeyValuePair<string, string> kind in ContentPackages.Kinds.Where(k => k.Key != "units" && k.Key != "abilities" && k.Key != "roster"))
				{
					TextAsset[] assets;
					try
					{
						assets = ContentFileSystem.LoadFolder(kind.Value);
					}
					catch (Exception exception)
					{
						Debug.LogWarning("STUDIO_NEEDS couldn't read the game's " + kind.Key + ": " + exception.Message);
						continue;
					}
					foreach (TextAsset asset in assets.Where(a => a != null))
					{
						foreach ((string id, string what) in KindOffers(kind.Key, asset.name, Parse(asset.text)))
						{
							ids[id] = what;
						}
					}
				}
			}
			gameKinds = ids;
			gameKindsOf = game;
			return ids;
		}

		/// <summary>The ids a content file of a kind defines: a unit file's units and characters (and their levels), an ability file's abilities and their statuses, an item or map modifier file's keys, else the file's name and its "id" (or its entries' ids, for a file of several).</summary>
		private static IEnumerable<(string id, string kind)> KindOffers(string kind, string name, JSONNode root)
		{
			if (kind == "units")
			{
				if (root == null || !root.IsObject)
				{
					yield break;
				}
				if (root.HasKey("units") && root["units"].IsObject)
				{
					foreach (KeyValuePair<string, JSONNode> unit in root["units"].Linq)
					{
						yield return (unit.Key, ModUseKinds.Unit);
					}
				}
				if (root.HasKey("characters") && root["characters"].IsObject)
				{
					foreach (KeyValuePair<string, JSONNode> character in root["characters"].Linq)
					{
						yield return (character.Key, ModUseKinds.Unit);
						if (character.Value != null && character.Value.IsObject && character.Value.HasKey("levels") && character.Value["levels"].IsObject)
						{
							foreach (KeyValuePair<string, JSONNode> level in character.Value["levels"].Linq)
							{
								yield return (level.Key, ModUseKinds.Unit);
							}
						}
					}
				}
				yield break;
			}
			if (kind == "abilities")
			{
				if (root == null || !root.IsObject)
				{
					yield break;
				}
				foreach (KeyValuePair<string, JSONNode> ability in root.Linq.Where(a => a.Value != null && a.Value.IsObject))
				{
					yield return (ability.Key, ModUseKinds.Ability);
					if (ability.Value.HasKey(Lokr.Studio.Abilities.Advanced.AdvancedFormat.ModifiersField) && ability.Value[Lokr.Studio.Abilities.Advanced.AdvancedFormat.ModifiersField].IsObject)
					{
						foreach (KeyValuePair<string, JSONNode> status in ability.Value[Lokr.Studio.Abilities.Advanced.AdvancedFormat.ModifiersField].Linq)
						{
							yield return (status.Key, ModUseKinds.Status);
						}
					}
				}
				yield break;
			}
			if (kind == "roster")
			{
				yield break;
			}
			yield return (name, kind);
			if (root == null)
			{
				yield break;
			}
			if (KeyedKinds.Contains(kind) && root.IsObject)
			{
				foreach (KeyValuePair<string, JSONNode> entry in root.Linq.Where(e => e.Value != null && e.Value.IsObject))
				{
					yield return (entry.Key, kind);
				}
				yield break;
			}
			IEnumerable<JSONNode> entries = root.IsArray ? root.Children : new[] { root };
			foreach (JSONNode entry in entries.Where(e => e != null && e.IsObject && e.HasKey("id") && e["id"].IsString))
			{
				yield return (entry["id"].Value, kind);
			}
		}

		/// <summary>What an asset folder of a mod holds by name, as the game indexes it (ModAssets): pictures (images, still or a folder of frames), sounds by group and music by track, bodies (units), and in scenario and templates each folder by what its settings file makes (fx.json an effect, projectile.json a projectile, map.json a map, piece.json, marker.json, comic.json; board.json a battlefield).</summary>
		private static IEnumerable<(string id, string kind)> AssetOffers(string folder, string bundle)
		{
			switch (bundle.ToLowerInvariant())
			{
				case "images":
					foreach (string path in Files(new[] { folder }, "*"))
					{
						if (ImageEnds.Any(e => path.EndsWith(e, StringComparison.OrdinalIgnoreCase)))
						{
							string name = NameOf(path);
							string parent = Path.GetFileName(Path.GetDirectoryName(path));
							yield return (name.Length > 0 && char.IsDigit(name[0]) && parent != null ? parent : name, ModUseKinds.Picture);
						}
					}
					break;
				case "sounds":
					foreach (string path in Files(new[] { folder }, "*.wav"))
					{
						string group = NameOf(path);
						int dot = group.LastIndexOf('.');
						yield return (dot > 0 && int.TryParse(group.Substring(dot + 1), out int _) ? group.Substring(0, dot) : group, ModUseKinds.Sound);
					}
					break;
				case "music":
					foreach (string path in Files(new[] { folder }, "*.wav"))
					{
						yield return (NameOf(path), ModUseKinds.Music);
					}
					break;
				case "units":
					foreach (string sub in SubFolders(folder))
					{
						yield return (Path.GetFileName(sub), ModUseKinds.Body);
					}
					break;
				case "scenario":
				case "templates":
					foreach (string spec in Files(new[] { folder }, "*.json"))
					{
						string kind = SpecKind(Path.GetFileName(spec));
						if (kind != null)
						{
							yield return (Path.GetFileName(Path.GetDirectoryName(spec)), kind);
						}
					}
					break;
			}
		}

		/// <summary>What a settings file in a scenario or templates folder makes, or null.</summary>
		private static string SpecKind(string file)
		{
			switch (file.ToLowerInvariant())
			{
				case "fx.json": return ModUseKinds.Effect;
				case "projectile.json": return ModUseKinds.Projectile;
				case "map.json": return ModUseKinds.Map;
				case "piece.json": return ModUseKinds.Piece;
				case "marker.json": return ModUseKinds.Marker;
				case "comic.json": return ModUseKinds.Comic;
				case "board.json": return ModUseKinds.Battlefield;
				default: return null;
			}
		}

		/// <summary>A mod's asset folders with the bundle each stands for: each assets/&lt;bundle&gt;/ (at its root and in its packages) and each named folder (art, rig, sounds, music, effects, projectiles, maps, battlefields: ModFolders.Named).</summary>
		private static IEnumerable<(string folder, string bundle)> AssetFolders(string modRoot)
		{
			foreach (string assets in ModFolders.In(modRoot, ModFolders.Assets))
			{
				foreach (string bundle in SubFolders(assets))
				{
					yield return (bundle, Path.GetFileName(bundle));
				}
			}
			foreach (KeyValuePair<string, string> named in ModFolders.Named)
			{
				foreach (string folder in ModFolders.In(modRoot, named.Key))
				{
					yield return (folder, named.Value);
				}
			}
		}

		/// <summary>A mod's content files, each with the kind folder it is in (null outside one): its kind folders' JSON, its particles', variants' and ui's, and the settings files in its asset folders.</summary>
		private static IEnumerable<(string path, string kind)> ContentFiles(string modRoot)
		{
			HashSet<string> done = new HashSet<string>(StringComparer.Ordinal);
			foreach (KeyValuePair<string, string> kind in ContentPackages.Kinds)
			{
				foreach (string path in JsonFiles(ContentPackages.ModFoldersOnDisk(kind.Value, modRoot)))
				{
					if (done.Add(path))
					{
						yield return (path, kind.Key);
					}
				}
			}
			foreach (string folder in new[] { ModFolders.Particles, ModFolders.Variants, ModFolders.Ui })
			{
				foreach (string path in JsonFiles(ModFolders.In(modRoot, folder)))
				{
					if (done.Add(path))
					{
						yield return (path, null);
					}
				}
			}
			foreach ((string folder, string _) in AssetFolders(modRoot))
			{
				foreach (string path in JsonFiles(new[] { folder }))
				{
					if (done.Add(path))
					{
						yield return (path, null);
					}
				}
			}
		}

		/// <summary>A use found at a key path in a file: what in the mod it is in (the unit, character or ability whose entry holds it, else the file's name) and where (the key naming it, a pick's level).</summary>
		private static ModUse Place(string folderKind, string fileName, List<string> keys, string id, string kind, string relative)
		{
			ModUse use = new ModUse { Kind = kind, Id = id, Thing = fileName, File = relative };
			int from = 0;
			if (folderKind == "units" && keys.Count >= 2 && (keys[0] == "units" || keys[0] == "characters"))
			{
				use.Thing = keys[1];
				from = 2;
			}
			else if (folderKind == "abilities" && keys.Count >= 1)
			{
				use.Thing = keys[0];
				use.ThingIsAbility = true;
				from = 1;
			}
			int progression = keys.IndexOf("skillProgression", from);
			if (progression >= 0 && progression + 1 < keys.Count)
			{
				use.Level = keys[progression + 1];
			}
			use.Field = keys.Count > from ? keys.Skip(from).LastOrDefault(k => !int.TryParse(k, out int _)) ?? keys[keys.Count - 1] : fileName;
			return use;
		}

		/// <summary>Calls found with each key and text value of a JSON tree, the keys down to it (a key itself under its own path) and whether it is a key.</summary>
		private static void Walk(JSONNode node, List<string> keys, Action<string, List<string>, bool> found)
		{
			if (node == null)
			{
				return;
			}
			if (node.IsObject)
			{
				foreach (KeyValuePair<string, JSONNode> member in node.Linq)
				{
					keys.Add(member.Key);
					found(member.Key, keys, true);
					Walk(member.Value, keys, found);
					keys.RemoveAt(keys.Count - 1);
				}
			}
			else if (node.IsArray)
			{
				int i = 0;
				foreach (JSONNode child in node.Children)
				{
					keys.Add((i++).ToString(System.Globalization.CultureInfo.InvariantCulture));
					Walk(child, keys, found);
					keys.RemoveAt(keys.Count - 1);
				}
			}
			else if (node.IsString)
			{
				found(node.Value, keys, false);
			}
		}

		/// <summary>The ids a text names: itself (an ability's Icon also as the picture the game draws it with: ArtIcon.Prefix and the icon), and each #name in it (an expression's).</summary>
		private static IEnumerable<string> Names(string value, string field)
		{
			if (string.IsNullOrEmpty(value))
			{
				yield break;
			}
			yield return value.Trim();
			if (field == "Icon")
			{
				yield return ArtIcon.Prefix + value.Trim();
			}
			if (value.IndexOf('#') < 0)
			{
				yield break;
			}
			foreach (Match named in Named.Matches(value))
			{
				yield return named.Groups[1].Value;
			}
		}

		/// <summary>Whether an id is counted: ShortestId or longer, with a letter.</summary>
		private static bool Countable(string id)
		{
			return !string.IsNullOrEmpty(id) && id.Length >= ShortestId && id.Any(char.IsLetter);
		}

		private static JSONNode ReadJson(string path)
		{
			string text = Read(path);
			return text == null ? null : Parse(text);
		}

		private static JSONNode Parse(string text)
		{
			try
			{
				JSONNode node = JSONNode.Parse(JsonText.StripComments(text ?? ""));
				return node != null && (node.IsObject || node.IsArray) ? node : null;
			}
			catch (Exception)
			{
				return null;
			}
		}

		private static string Read(string path)
		{
			try
			{
				return File.ReadAllText(path);
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				return null;
			}
		}

		/// <summary>A file's name without its folders and its .json (or other) extension.</summary>
		private static string NameOf(string path)
		{
			return Path.GetFileNameWithoutExtension(path) ?? "";
		}

		private static string Relative(string root, string path)
		{
			string full = Path.GetFullPath(path);
			string start = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
			return (full.StartsWith(start, StringComparison.Ordinal) ? full.Substring(start.Length) : full).Replace('\\', '/');
		}

		private static IEnumerable<string> JsonFiles(IEnumerable<string> folders, bool deep = true)
		{
			return Files(folders, "*.json", deep);
		}

		private static IEnumerable<string> Files(IEnumerable<string> folders, string pattern, bool deep = true)
		{
			foreach (string folder in folders.Where(Directory.Exists).Distinct())
			{
				string[] files;
				try
				{
					files = Directory.GetFiles(folder, pattern, deep ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly);
				}
				catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
				{
					continue;
				}
				foreach (string file in files.Where(f => !f.EndsWith(ModChange.AsideEnd, StringComparison.Ordinal)).OrderBy(f => f, StringComparer.Ordinal))
				{
					yield return file;
				}
			}
		}

		private static IEnumerable<string> SubFolders(string folder)
		{
			try
			{
				return Directory.Exists(folder) ? Directory.GetDirectories(folder).OrderBy(f => f, StringComparer.Ordinal).ToArray() : new string[0];
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				return new string[0];
			}
		}
	}
}
