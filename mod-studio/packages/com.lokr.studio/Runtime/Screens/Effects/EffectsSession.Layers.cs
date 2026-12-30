using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lokr.Studio.Art;
using Lokr.Studio.Effects;

namespace Lokr.Studio
{
	/// <summary>A particle effect's layers on the effects session (F5): the layer picked to edit, layers hidden on the stage while editing (never in the file), and adding (from ParticlePresets or a copy), naming, ordering and taking out layers; a layer's picture (the game's soft dot, one of our bundle's pictures, one of the mod's, or one of the modder's own copied in) and its sprite sheet (a picture of rows and columns, or separate frames copied in side by side). Every change is written at once, as ChangeParticles.</summary>
	public sealed partial class EffectsSession
	{
		private readonly HashSet<int> hidden = new HashSet<int>();

		private int layer;

		/// <summary>The layer picked to edit (an index of ParticleDraft.Layers).</summary>
		public int Layer
		{
			get => Particles == null ? 0 : Math.Max(0, Math.Min(layer, Particles.Layers.Count - 1));
			set => layer = value;
		}

		/// <summary>The layer picked to edit, or null for a look that isn't a particle effect.</summary>
		public ParticleLayer PickedLayer => Particles?.Layers[Layer];

		/// <summary>The layers hidden on the stage while editing (by index), which the file still has.</summary>
		public IReadOnlyCollection<int> Hidden => hidden;

		/// <summary>Changes the layer picked (or one by index), as ChangeParticles.</summary>
		public void ChangeLayer(Action<ParticleLayer> change, int? index = null)
		{
			int at = index ?? Layer;
			ChangeParticles(d => change(d.Layers[Math.Max(0, Math.Min(at, d.Layers.Count - 1))]));
		}

		/// <summary>Adds a layer after the others (one of ParticlePresets.Layers, or "copy": a copy of the layer picked) and picks it; false, nothing changed, when it has the most layers already.</summary>
		public bool AddLayer(string preset)
		{
			if (Particles == null || Particles.Layers.Count >= ParticleDraft.MostLayers)
			{
				return false;
			}
			ParticleLayer added = preset == "copy" ? ParticlePresets.CopyOf(PickedLayer, Particles.Layers.Select(l => l.Name)) : ParticlePresets.Layer(preset);
			int count = Particles.Layers.Count;
			if (Particles.First.Name == null && count == 1)
			{
				ChangeParticles(d =>
				{
					d.First.Name = StudioText.Get("effects.layers.first_name");
					d.Layers.Add(added);
				});
			}
			else
			{
				ChangeParticles(d => d.Layers.Add(added));
			}
			if (Particles.Layers.Count > count)
			{
				layer = Particles.Layers.Count - 1;
				Changed?.Invoke();
				return true;
			}
			return false;
		}

		/// <summary>Moves a layer up (-1: drawn earlier, under the others) or down (+1), the picked and hidden ones following it.</summary>
		public void MoveLayer(int index, int by)
		{
			if (Particles == null || index < 0 || index >= Particles.Layers.Count || index + by < 0 || index + by >= Particles.Layers.Count)
			{
				return;
			}
			int other = index + by;
			ChangeParticles(d =>
			{
				ParticleLayer moved = d.Layers[index];
				d.Layers[index] = d.Layers[other];
				d.Layers[other] = moved;
			});
			if (LastRefused != null)
			{
				return;
			}
			bool hiddenHere = hidden.Remove(index);
			bool hiddenThere = hidden.Remove(other);
			if (hiddenHere)
			{
				hidden.Add(other);
			}
			if (hiddenThere)
			{
				hidden.Add(index);
			}
			layer = layer == index ? other : layer == other ? index : layer;
			Changed?.Invoke();
		}

		/// <summary>Takes a layer out (one always stays), the picked and hidden ones after it moved up.</summary>
		public void RemoveLayer(int index)
		{
			if (Particles == null || Particles.Layers.Count <= 1 || index < 0 || index >= Particles.Layers.Count)
			{
				return;
			}
			ChangeParticles(d => d.Layers.RemoveAt(index));
			if (LastRefused != null)
			{
				return;
			}
			List<int> after = hidden.Where(h => h != index).Select(h => h > index ? h - 1 : h).ToList();
			hidden.Clear();
			after.ForEach(h => hidden.Add(h));
			layer = layer > index ? layer - 1 : Math.Min(layer, Particles.Layers.Count - 1);
			Changed?.Invoke();
		}

		/// <summary>Picks a layer to edit.</summary>
		public void PickLayer(int index)
		{
			if (Particles != null && index >= 0 && index < Particles.Layers.Count && index != layer)
			{
				layer = index;
				Changed?.Invoke();
			}
		}

		/// <summary>Hides a layer on the stage while editing (or shows it again); the file keeps it.</summary>
		public void HideLayer(int index, bool hide)
		{
			if (Particles == null || index < 0 || index >= Particles.Layers.Count)
			{
				return;
			}
			if (hide ? hidden.Add(index) : hidden.Remove(index))
			{
				Changed?.Invoke();
			}
		}

		/// <summary>Names the layer picked (empty: no name); why not in words, or null.</summary>
		public string RenameLayer(string name, int? index = null)
		{
			string trimmed = (name ?? "").Trim();
			if (trimmed.Length > 60 || trimmed.IndexOfAny(new[] { '"', '\\', '\n', '\r', '\t' }) >= 0)
			{
				return StudioText.Get("effects.layers.name_wrong", ("typed", trimmed));
			}
			ChangeLayer(l => l.Name = trimmed.Length == 0 ? null : trimmed, index);
			return null;
		}

		/// <summary>The folder of the particle effect's file, from the mods' particles folder ("" at its top, else "arcanist/"): its pictures are named from there and copied in there, where the game finds them.</summary>
		public string PicturesUnder => Particles == null ? "" : ParticleFiles.Under(ModRoot, Particles.Name);

		/// <summary>The folder its pictures are named from and copied into: its file's own.</summary>
		public string PicturesFolder => Path.Combine(ModRoot, ParticleFiles.ParticlesFolder, PicturesUnder.Replace('/', Path.DirectorySeparatorChar));

		/// <summary>The file name a picture of the modder's own is copied in as for the layer picked: the effect's name, the layer's number past the first, and what it is ("texture", "sheet").</summary>
		private string OwnPictureName(string what)
		{
			return Particles.Name + (Layer > 0 ? "_" + (Layer + 1) : "") + "_" + what;
		}

		/// <summary>Gives the layer picked a picture: null the game's soft dot, a name of our bundle's pictures (ParticleFiles.BundlePictures), a path of the mod's particles folder, or a picture of the modder's own (copied in); its sprite sheet's own frames given up for it. Nothing changes when it can't be written (Refused says why).</summary>
		public void UseLayerPicture(string picture)
		{
			string relative = picture;
			string copiedTo = null;
			if (!string.IsNullOrEmpty(picture) && File.Exists(picture) && Path.IsPathRooted(picture))
			{
				string target = Path.Combine(PicturesFolder, OwnPictureName("texture") + ".png");
				if (!Wrote(() =>
				{
					ModChange.Check(new[] { target, ParticleFiles.PathOf(ModRoot, ParticleFiles.ParticlesFolder, Particles.Name) }, null, ModRoot);
					return ParticleFiles.CopyPicture(ModRoot, OwnPictureName("texture"), picture, PicturesUnder);
				}, out relative))
				{
					return;
				}
				copiedTo = Path.Combine(PicturesFolder, relative.Replace('/', Path.DirectorySeparatorChar));
			}
			ChangeLayer(l =>
			{
				l.SetRaw("textureSheetAnimation.frames", null);
				l.Texture = string.IsNullOrEmpty(picture) ? null : relative;
			});
			if (copiedTo != null && LastRefused == null)
			{
				Touch(new[] { copiedTo });
			}
		}

		/// <summary>Makes the layer picked's picture a sprite sheet of frames in rows and columns (a picture of the modder's own copied in, or one it has already: null), playing over each particle's life; why not in words, or null.</summary>
		public string UseSheet(string picture, int columns, int rows)
		{
			if (columns < 1 || rows < 1 || columns > 64 || rows > 64)
			{
				return StudioText.Get("effects.sheet.tiles_wrong");
			}
			string relative = PickedLayer.Texture;
			if (!string.IsNullOrEmpty(picture))
			{
				if (!File.Exists(picture) || !LookFiles.IsFrame(picture))
				{
					return StudioText.Get("effects.picture.missing", ("path", picture));
				}
				string target = Path.Combine(PicturesFolder, OwnPictureName("sheet") + ".png");
				if (!Wrote(() =>
				{
					ModChange.Check(new[] { target, ParticleFiles.PathOf(ModRoot, ParticleFiles.ParticlesFolder, Particles.Name) }, null, ModRoot);
					return ParticleFiles.CopyPicture(ModRoot, OwnPictureName("sheet"), picture, PicturesUnder);
				}, out relative))
				{
					return ModChange.Said(LastRefused, ModRoot);
				}
			}
			if (string.IsNullOrEmpty(relative) || ParticleFiles.BundlePictures.Contains(relative))
			{
				return StudioText.Get("effects.sheet.needs_picture");
			}
			ChangeLayer(l =>
			{
				l.SetRaw("textureSheetAnimation.frames", null);
				l.Texture = relative;
				l.SetRaw("textureSheetAnimation.tiles", new List<object> { (double)columns, (double)rows });
			});
			if (!string.IsNullOrEmpty(picture) && LastRefused == null)
			{
				Touch(new[] { Path.Combine(PicturesFolder, relative.Replace('/', Path.DirectorySeparatorChar)) });
			}
			return LastRefused != null ? ModChange.Said(LastRefused, ModRoot) : null;
		}

		/// <summary>Makes the layer picked's picture a sprite sheet of separate frames (a folder of PNG frames, or PNG files, copied in as frame_000.png onwards; the game lays them side by side), playing over each particle's life; why not in words, or null.</summary>
		public string UseFrames(IReadOnlyList<string> pictures)
		{
			List<string> frames = (pictures ?? new string[0]).Where(p => File.Exists(p) && LookFiles.IsFrame(p)).ToList();
			if (frames.Count == 0)
			{
				return StudioText.Get("effects.sheet.no_frames");
			}
			if (frames.Count > 64)
			{
				return StudioText.Get("effects.sheet.too_many_frames", ("count", frames.Count));
			}
			string folder = OwnPictureName("frames");
			List<string> copied = null;
			if (!Wrote(() =>
			{
				ModChange.Check(new[] { Path.Combine(PicturesFolder, folder, LookArt.FrameFile(0)), ParticleFiles.PathOf(ModRoot, ParticleFiles.ParticlesFolder, Particles.Name) }, null, ModRoot);
				return ParticleFiles.CopyFrames(ModRoot, folder, frames, PicturesUnder);
			}, out copied))
			{
				return ModChange.Said(LastRefused, ModRoot);
			}
			ChangeLayer(l =>
			{
				l.Texture = null;
				l.SetRaw("textureSheetAnimation.tiles", null);
				l.SetRaw("textureSheetAnimation.frames", copied.Select(c => (object)c).ToList());
			});
			if (LastRefused == null)
			{
				Touch(copied.Select(c => Path.Combine(PicturesFolder, c.Replace('/', Path.DirectorySeparatorChar))));
			}
			return LastRefused != null ? ModChange.Said(LastRefused, ModRoot) : null;
		}

		/// <summary>Turns the layer picked's sprite sheet off: one picture again (the sheet's picture whole; its own frames' first).</summary>
		public void NoSheet()
		{
			ChangeLayer(l =>
			{
				List<string> frames = l.Frames;
				l.SetOn("textureSheetAnimation", false);
				if (frames.Count > 0)
				{
					l.Texture = frames[0];
				}
			});
		}
	}
}
