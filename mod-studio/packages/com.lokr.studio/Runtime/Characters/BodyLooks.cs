using System;
using System.IO;
using Ironhide.IronJSON;
using Lokr.Studio.Effects;

namespace Lokr.Studio.Characters
{
	/// <summary>A game body recoloured, two ways the game reads (its docs/modding variants.md and shader-presets.md): a unit variant of the body's game view (variants/&lt;character&gt;Look.json, kind unit: hue, saturation, brightness, tint and size), the unit's Model naming the variant; or a shader preset on the unit (its first level's "shader": glow, outline, dissolve, tint or flash with their values), which its later levels inherit. Read with the character and written when it is saved (and as its unsaved files), the variant only while it changes something.</summary>
	public static class BodyLooks
	{
		/// <summary>The name a character's look is saved under (its variant file's and the Model its unit names).</summary>
		public static string NameFor(CharacterDraft draft)
		{
			return draft.Id + "Look";
		}

		/// <summary>The look the character's unit is drawn with now: its Look while its body is a game body and the look's base is that body (a body changed since leaves the look behind), else null.</summary>
		public static VariantDraft Of(CharacterDraft draft)
		{
			VariantDraft look = draft?.Look;
			return look != null && draft.Body.Kind == BodyKind.Game && !string.IsNullOrEmpty(draft.Body.Model) && string.Equals(look.Base, draft.Body.Model, StringComparison.Ordinal) ? look : null;
		}

		/// <summary>Whether a look changes anything of its base (a hue, saturation, brightness, tint, size or sound, or a setting kept from its file).</summary>
		public static bool Changes(VariantDraft look)
		{
			return look != null && (look.Hue != 0 || Math.Abs(look.Saturation - 1) > 1e-6 || Math.Abs(look.Brightness - 1) > 1e-6 || !string.IsNullOrEmpty(look.Tint) || Math.Abs(look.Scale - 1) > 1e-6 || look.ScaleY.HasValue || !string.IsNullOrEmpty(look.Sound) || look.Kept.Count > 0);
		}

		/// <summary>The Model the character's unit names: its look's name while it has one that changes something, else its body's game view.</summary>
		public static string Model(CharacterDraft draft)
		{
			VariantDraft look = Of(draft);
			return Changes(look) ? look.Name : draft.Body.Model;
		}

		/// <summary>A new look of the character's game body, changing nothing yet.</summary>
		public static VariantDraft Start(CharacterDraft draft)
		{
			return new VariantDraft { Name = NameFor(draft), Base = draft.Body.Model ?? "", Kind = "unit" };
		}

		/// <summary>Reads the character's look: when its unit's Model names a unit variant of the mod's, that variant is its look and its body the variant's base.</summary>
		public static void Read(CharacterDraft draft)
		{
			draft.Look = null;
			draft.files.lookPath = null;
			string model = draft.Body.Model;
			if (draft.Body.Kind != BodyKind.Game || string.IsNullOrEmpty(model) || !Directory.Exists(draft.ModRoot))
			{
				return;
			}
			VariantDraft variant = ParticleFiles.LoadVariant(draft.ModRoot, model);
			if (variant == null || string.IsNullOrEmpty(variant.Base) || variant.Base == model || variant.Kind != null && variant.Kind != "unit")
			{
				return;
			}
			draft.Look = variant;
			draft.files.lookPath = Path.GetFullPath(ParticleFiles.PathOf(draft.ModRoot, ParticleFiles.VariantsFolder, model));
			draft.Body.Model = variant.Base;
		}

		/// <summary>Writes the character's look: its variant file while it changes something; the file it was read from taken away once it no longer does (or the body changed).</summary>
		public static void Write(CharacterDraft draft, CharacterFilesOut output)
		{
			VariantDraft look = Of(draft);
			string had = draft.files.lookPath;
			if (Changes(look))
			{
				string path = had != null && string.Equals(Path.GetFileNameWithoutExtension(had), look.Name, StringComparison.OrdinalIgnoreCase) ? had : Path.GetFullPath(ParticleFiles.PathOf(draft.ModRoot, ParticleFiles.VariantsFolder, look.Name));
				output.Write(path, look.Text());
				if (had != null && had != path && File.Exists(had))
				{
					output.Delete(had);
				}
			}
			else if (had != null && File.Exists(had))
			{
				output.Delete(had);
			}
			else if (look == null || !Changes(look))
			{
				string mine = Path.GetFullPath(ParticleFiles.PathOf(draft.ModRoot, ParticleFiles.VariantsFolder, NameFor(draft)));
				VariantDraft left = File.Exists(mine) ? ParticleFiles.LoadVariant(draft.ModRoot, NameFor(draft)) : null;
				if (left != null && left.Kind == "unit")
				{
					output.Delete(mine);
				}
			}
		}

		/// <summary>The shader preset the character's first level states itself ("shader"), or null.</summary>
		public static JSONNode Shader(CharacterDraft draft)
		{
			JSONNode fields = draft?.Levels.Count > 0 ? draft.Levels[0].Fields : null;
			return fields == null || !fields.HasKey("shader") || !fields["shader"].IsObject ? null : fields["shader"];
		}

		/// <summary>Sets the shader preset on the character's first level (its later levels inherit it), or takes its own away (null); returns whether it changed.</summary>
		public static bool SetShader(CharacterDraft draft, JSONNode shader)
		{
			if (draft == null || draft.Levels.Count == 0)
			{
				return false;
			}
			JSONNode fields = draft.Levels[0].fields;
			JSONNode now = fields.HasKey("shader") ? fields["shader"] : null;
			if (shader == null)
			{
				if (now == null)
				{
					return false;
				}
				fields.Remove("shader");
				return true;
			}
			if (now != null && GamePatch.Same(now, shader))
			{
				return false;
			}
			fields["shader"] = shader.Clone();
			return true;
		}
	}
}
