using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Lokr.Studio.Abilities;

namespace Lokr.Studio.Effects
{
	/// <summary>Who uses one of a mod's looks: the mod's abilities that name it (those the sentence edits, which a delete changes for the game's usual one, and advanced ones, which name it in their parts and are left as they are) and the mod's variants made from it.</summary>
	public sealed class LookUses
	{
		/// <summary>The abilities the sentence edits that use it (id, name in words).</summary>
		public readonly List<(string id, string name)> Abilities = new List<(string, string)>();

		/// <summary>The advanced abilities that name it in their parts (id, name in words).</summary>
		public readonly List<(string id, string name)> Advanced = new List<(string, string)>();

		/// <summary>The mod's variants made from it, by name.</summary>
		public readonly List<string> Variants = new List<string>();

		/// <summary>Whether nothing of the mod uses it.</summary>
		public bool None => Abilities.Count == 0 && Advanced.Count == 0 && Variants.Count == 0;
	}

	/// <summary>Taking one of a mod's looks out of it (the effects screen's Delete): who uses it (LookUses), then its files deleted (a sprite effect's or projectile's folder, a particle effect's file and the picture only it uses, a variant's file, and its note), the abilities the sentence edits that used it changed to the game's usual one (a shot to the simple arrow, an effect to none) and saved; the files touched returned, so the content and a running game read them again.</summary>
	public static class LookDelete
	{
		/// <summary>Who in a mod uses a look of this name (in a language for the abilities' names).</summary>
		public static LookUses Uses(string modRoot, string name, string language)
		{
			LookUses uses = new LookUses();
			if (string.IsNullOrEmpty(modRoot) || string.IsNullOrEmpty(name))
			{
				return uses;
			}
			Regex named = Named(name);
			foreach ((string id, string file) in AbilityFiles.List(modRoot))
			{
				AbilityDraft draft = AbilityFiles.Load(modRoot, id);
				if (draft == null)
				{
					continue;
				}
				string shown = AbilityFiles.NameOf(modRoot, id, language);
				if (draft.IsAdvanced)
				{
					if (named.IsMatch(draft.Original.ToString()))
					{
						uses.Advanced.Add((id, shown));
					}
				}
				else if (Uses(draft, name))
				{
					uses.Abilities.Add((id, shown));
				}
			}
			foreach ((string variant, string _) in ParticleFiles.List(modRoot, ParticleFiles.VariantsFolder))
			{
				VariantDraft draft = ParticleFiles.LoadVariant(modRoot, variant);
				if (draft != null && string.Equals(draft.Base, name, StringComparison.OrdinalIgnoreCase) && !string.Equals(variant, name, StringComparison.OrdinalIgnoreCase))
				{
					uses.Variants.Add(variant);
				}
			}
			return uses;
		}

		/// <summary>The keys of an ability's JSON that name a look not put on a unit: its cast effect (CastFXId) and its animation (AnimationID, which may share an effect's name).</summary>
		public static readonly IReadOnlyList<string> NotPutOn = new[] { "CastFXId", "AnimationID" };

		/// <summary>Whether any of a mod's abilities (its abilities folder's files, patches of the game's too) puts a look of this name on a unit: names it under a key other than NotPutOn (a hit's effect, a status's, a shown effect's EffectName).</summary>
		public static bool PutOnBy(string modRoot, string name)
		{
			string folder = Path.Combine(modRoot ?? "", AbilityFiles.Folder);
			if (string.IsNullOrEmpty(name) || !Directory.Exists(folder))
			{
				return false;
			}
			Regex named = new Regex("\"([^\"]+)\"\\s*:\\s*\"" + Regex.Escape(name) + "\"", RegexOptions.IgnoreCase);
			foreach (string file in Directory.GetFiles(folder, "*.json"))
			{
				string text;
				try
				{
					text = File.ReadAllText(file);
				}
				catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
				{
					continue;
				}
				if (named.Matches(text).Cast<Match>().Any(m => !NotPutOn.Contains(m.Groups[1].Value)))
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>Whether an ability the sentence edits shows a look of this name (its projectile, its cast effect or its hit effect).</summary>
		public static bool Uses(AbilityDraft draft, string name)
		{
			return Same(draft.Projectile, name) || Same(draft.CastEffect, name) || Same(draft.HitEffect, name);
		}

		/// <summary>Deletes a look of a mod (made as form) and changes the abilities the sentence edits that used it to the game's usual one, whole or not at all (ModChange: nothing changed when the computer won't let any of it be, ModChangeBlocked; what was changed put back when a step fails, ModChangeFailed); the files deleted or written (full paths).</summary>
		public static List<string> Delete(string modRoot, string name, LookForm form)
		{
			List<string> touched = new List<string>();
			if (string.IsNullOrEmpty(modRoot) || string.IsNullOrEmpty(name))
			{
				return touched;
			}
			ModChange.Run(modRoot, change => touched = Steps(modRoot, name, form, change));
			return touched;
		}

		/// <summary>The steps of deleting a look, each file written or taken away through a change; the files touched.</summary>
		private static List<string> Steps(string modRoot, string name, LookForm form, ModChange change)
		{
			List<string> touched = new List<string>();
			foreach ((string id, string _) in AbilityFiles.List(modRoot).ToList())
			{
				AbilityDraft draft = AbilityFiles.Load(modRoot, id);
				if (draft == null || draft.IsAdvanced || !Uses(draft, name))
				{
					continue;
				}
				if (Same(draft.Projectile, name))
				{
					draft.Projectile = LookDraft.DefaultTemplate;
				}
				if (Same(draft.CastEffect, name))
				{
					draft.CastEffect = null;
				}
				if (Same(draft.HitEffect, name))
				{
					draft.HitEffect = null;
				}
				(string file, string text) = AbilityFiles.Saved(modRoot, draft);
				change.Write(file, text);
				touched.Add(Path.GetFullPath(file));
			}
			switch (form)
			{
				case LookForm.Particles:
					touched.AddRange(DeleteParticles(modRoot, name, change));
					break;
				case LookForm.Variant:
					touched.AddRange(DeleteFile(ParticleFiles.PathOf(modRoot, ParticleFiles.VariantsFolder, name), change));
					break;
				default:
					string folder = LookFiles.FolderOf(modRoot, name);
					if (Directory.Exists(folder))
					{
						touched.AddRange(Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Select(Path.GetFullPath));
						change.Delete(folder);
					}
					break;
			}
			touched.AddRange(DeleteFile(LookFiles.NotePath(modRoot, name), change));
			return touched.Distinct().ToList();
		}

		/// <summary>A particle effect's file and the pictures copied for it (its layers' pictures, sheets and folders of frames named after it: name_..., those it names and those it no longer does), when no other particle effect of the mod uses them.</summary>
		private static List<string> DeleteParticles(string modRoot, string name, ModChange change)
		{
			ParticleDraft draft = ParticleFiles.LoadParticles(modRoot, name);
			string under = ParticleFiles.Under(modRoot, name);
			List<string> touched = DeleteFile(ParticleFiles.PathOf(modRoot, ParticleFiles.ParticlesFolder, name), change);
			List<string> others = ParticleFiles.List(modRoot, ParticleFiles.ParticlesFolder).Where(f => !string.Equals(f.name, name, StringComparison.OrdinalIgnoreCase)).SelectMany(f => ParticleFiles.PicturesOf(ParticleFiles.LoadParticles(modRoot, f.name), ParticleFiles.Under(modRoot, f.name))).ToList();
			string root = Path.Combine(Path.GetFullPath(modRoot), ParticleFiles.ParticlesFolder);
			foreach (string picture in ParticleFiles.PicturesOf(draft, under))
			{
				string first = picture.Substring(under.Length).Split('/')[0];
				if (first.StartsWith(name + "_", StringComparison.Ordinal) && !others.Contains(picture))
				{
					touched.AddRange(DeleteFile(Path.Combine(root, picture.Replace('/', Path.DirectorySeparatorChar)), change));
				}
			}
			string own = Path.Combine(root, under.Replace('/', Path.DirectorySeparatorChar)).TrimEnd(Path.DirectorySeparatorChar);
			if (Directory.Exists(own))
			{
				foreach (string left in Directory.GetFiles(own).Where(f => Path.GetFileName(f).StartsWith(name + "_", StringComparison.Ordinal) && LookFiles.IsFrame(f) && !others.Contains(under + Path.GetFileName(f)) && !touched.Contains(Path.GetFullPath(f))))
				{
					touched.AddRange(DeleteFile(left, change));
				}
				foreach (string folder in Directory.GetDirectories(own).Where(d => Path.GetFileName(d).StartsWith(name + "_", StringComparison.Ordinal) && !others.Any(o => o.StartsWith(under + Path.GetFileName(d) + "/", StringComparison.Ordinal))))
				{
					touched.AddRange(Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Select(Path.GetFullPath));
					change.Delete(folder);
				}
			}
			return touched;
		}

		private static List<string> DeleteFile(string path, ModChange change)
		{
			List<string> touched = new List<string>();
			if (!string.IsNullOrEmpty(path) && File.Exists(path))
			{
				change.Delete(path);
				touched.Add(Path.GetFullPath(path));
			}
			return touched;
		}

		private static bool Same(string a, string b)
		{
			return !string.IsNullOrEmpty(a) && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
		}

		private static Regex Named(string name)
		{
			return new Regex("\"" + Regex.Escape(name) + "\"", RegexOptions.IgnoreCase);
		}
	}
}
