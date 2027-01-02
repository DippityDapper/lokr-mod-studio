using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Lokr.Studio.Art
{
	/// <summary>What the program keeps about a unit's own art that the game never reads (source/studio/art/Unit.json, beside the other art settings kept there): its ground shadow and its size, whether its standing frames' feet are lined up on the ground line, the frames a second chosen in the program for an animation (kept over the art's own when it is read again), the attach points placed in the program and where from the feet (kept over an art program's slices and through frames growing), where it last wrote the game's default points, what each animation was set to play as (roles, by the artist's name: ArtAnimationRoles), its recolour (ArtRecolour) and the artist's name of each animation last written (writtenFrom). Read and written whole, keeping every other key the file holds.</summary>
	public sealed class FlipbookChoices
	{
		/// <summary>Where in a mod the program keeps each unit's art settings, under source/, which the game never reads.</summary>
		public const string Folder = "source/studio/art";

		/// <summary>The smallest a shadow is drawn, of its usual size.</summary>
		public const double LeastShadow = 0.3;

		/// <summary>The largest a shadow is drawn, of its usual size.</summary>
		public const double MostShadow = 2.5;

		/// <summary>The file's object as read, every key kept.</summary>
		readonly ArtJsonObject root;

		/// <summary>The file it was read from and is written to.</summary>
		public readonly string Path;

		/// <summary>Choices read from a file (none when it isn't there or can't be read).</summary>
		FlipbookChoices(string path, ArtJsonObject root)
		{
			Path = path;
			this.root = root;
		}

		/// <summary>A unit's choices file in a mod folder.</summary>
		public static string FileOf(string modFolder, string unit)
		{
			return System.IO.Path.Combine(System.IO.Path.Combine(modFolder, Folder.Replace('/', System.IO.Path.DirectorySeparatorChar)), unit + ".json");
		}

		/// <summary>A unit's choices as its file holds them now.</summary>
		public static FlipbookChoices Of(string modFolder, string unit)
		{
			string path = FileOf(modFolder, unit);
			ArtJsonObject root = null;
			try
			{
				if (File.Exists(path))
					root = ArtJson.Parse(File.ReadAllText(path)) as ArtJsonObject;
			}
			catch (Exception e)
			{
				if (!(e is FormatException || e is ArgumentException || e is IOException || e is UnauthorizedAccessException))
					throw;
			}
			return new FlipbookChoices(path, root ?? new ArtJsonObject());
		}

		/// <summary>The ground shadow's size (1: its usual size, as wide as two thirds of what the unit draws standing), or 0 when it has none.</summary>
		public double Shadow
		{
			get
			{
				object v = root.Get("shadow");
				return v is double ? Clamp((double)v) : 0;
			}
			set
			{
				if (value <= 0)
					root.Remove("shadow");
				else
					root.Set("shadow", Math.Round(Clamp(value), 2));
			}
		}

		/// <summary>Whether each standing frame's feet are moved onto the ground line when the art is written.</summary>
		public bool FeetOnGround
		{
			get { return root.Get("feetOnGround") is bool && (bool)root.Get("feetOnGround"); }
			set
			{
				if (value)
					root.Set("feetOnGround", true);
				else
					root.Remove("feetOnGround");
			}
		}

		/// <summary>The frames a second chosen in the program for an animation, or 0 when the art's own are used.</summary>
		public int FpsOf(string animation)
		{
			ArtJsonObject fps = root.Get("fps") as ArtJsonObject;
			object v = fps == null ? null : fps.Get(animation);
			return v is double && (double)v > 0 ? (int)Math.Round((double)v) : 0;
		}

		/// <summary>The animations given their own frames a second in the program, with them.</summary>
		public Dictionary<string, int> AllFps()
		{
			Dictionary<string, int> all = new Dictionary<string, int>(StringComparer.Ordinal);
			ArtJsonObject fps = root.Get("fps") as ArtJsonObject;
			if (fps != null)
				foreach (string name in fps.Keys)
					if (FpsOf(name) > 0)
						all[name] = FpsOf(name);
			return all;
		}

		/// <summary>The frames a second chosen in the program for an animation as chosen (decimals kept), or 0 when the art's own are used.</summary>
		public double ExactFpsOf(string animation)
		{
			ArtJsonObject fps = root.Get("fps") as ArtJsonObject;
			object v = fps == null ? null : fps.Get(animation);
			return v is double && (double)v > 0 ? (double)v : 0;
		}

		/// <summary>Chooses an animation's frames a second, decimals kept (0: back to the art's own).</summary>
		public void SetFps(string animation, double fps)
		{
			ArtJsonObject all = root.Get("fps") as ArtJsonObject;
			if (fps > 0)
			{
				if (all == null)
					all = root.Child("fps");
				all.Set(animation, fps);
				return;
			}
			if (all == null)
				return;
			all.Remove(animation);
			if (all.Keys.Count == 0)
				root.Remove("fps");
		}

		/// <summary>Whether an attach point was placed in the program (so an art program's slice no longer moves it).</summary>
		public bool Placed(string point)
		{
			List<object> placed = root.Get("points") as List<object>;
			return placed != null && placed.Contains(point) || PlacedAt(point).HasValue;
		}

		/// <summary>Where an attach point was placed in the program, in the art's pixels right of and up from the feet (so frames growing round the figure don't move it), or null.</summary>
		public (double right, double up)? PlacedAt(string point)
		{
			ArtJsonObject at = root.Get("placedAt") as ArtJsonObject;
			List<object> xy = at == null ? null : at.Get(point) as List<object>;
			return xy != null && xy.Count == 2 && xy[0] is double && xy[1] is double ? ((double)xy[0], (double)xy[1]) : ((double, double)?)null;
		}

		/// <summary>Notes where an attach point was placed, in the art's pixels from the feet.</summary>
		public void SetPlacedAt(string point, double right, double up)
		{
			root.Child("placedAt").Set(point, new List<object> { Math.Round(right, 2), Math.Round(up, 2) });
		}

		/// <summary>Where the program last wrote one of the game's default points (fractions of the frame), so a later write knows the point is still its own to place again; null when it never did.</summary>
		public (double x, double y)? DefaultAt(string point)
		{
			ArtJsonObject at = root.Get("defaultsAt") as ArtJsonObject;
			List<object> xy = at == null ? null : at.Get(point) as List<object>;
			return xy != null && xy.Count == 2 && xy[0] is double && xy[1] is double ? ((double)xy[0], (double)xy[1]) : ((double, double)?)null;
		}

		/// <summary>Notes where the program wrote one of the game's default points.</summary>
		public void SetDefaultAt(string point, double x, double y)
		{
			root.Child("defaultsAt").Set(point, new List<object> { x, y });
		}

		/// <summary>Notes an attach point as placed in the program, or not.</summary>
		public void SetPlaced(string point, bool placed)
		{
			List<object> all = root.Get("points") as List<object>;
			if (placed)
			{
				if (all == null)
				{
					all = new List<object>();
					root.Set("points", all);
				}
				if (!all.Contains(point))
					all.Add(point);
				return;
			}
			ArtJsonObject at = root.Get("placedAt") as ArtJsonObject;
			if (at != null)
			{
				at.Remove(point);
				if (at.Keys.Count == 0)
					root.Remove("placedAt");
			}
			if (all == null)
				return;
			all.Remove(point);
			if (all.Count == 0)
				root.Remove("points");
		}

		/// <summary>What each animation was set to play as in the program, by its artist's name (ArtAnimationRoles): kept as "roles": {name: [game names]} (an empty list: left out) or {name: "own"} (its own name).</summary>
		public Dictionary<string, ArtRole> Roles()
		{
			Dictionary<string, ArtRole> all = new Dictionary<string, ArtRole>(StringComparer.Ordinal);
			ArtJsonObject roles = root.Get("roles") as ArtJsonObject;
			if (roles == null)
				return all;
			foreach (string name in roles.Keys)
			{
				object v = roles.Get(name);
				if (v is string && (string)v == OwnWord)
					all[name] = ArtRole.OwnName();
				else if (v is List<object>)
					all[name] = ArtRole.As(((List<object>)v).OfType<string>().ToArray());
			}
			return all;
		}

		/// <summary>The word a choice keeping an animation's own name is kept as.</summary>
		public const string OwnWord = "own";

		/// <summary>What an animation (by its artist's name) was set to play as, or null when nothing was (its name's guess is used).</summary>
		public ArtRole RoleOf(string artistName)
		{
			Dictionary<string, ArtRole> all = Roles();
			string at = ArtAnimationRoles.Match(all, artistName);
			return at == null ? null : all[at];
		}

		/// <summary>Sets what an animation (by its artist's name) plays as; null forgets the choice (its name's guess is used again).</summary>
		public void SetRole(string artistName, ArtRole role)
		{
			if (string.IsNullOrEmpty(artistName))
				return;
			ArtJsonObject roles = root.Get("roles") as ArtJsonObject;
			if (role == null)
			{
				if (roles == null)
					return;
				roles.Remove(artistName);
				if (roles.Keys.Count == 0)
					root.Remove("roles");
				return;
			}
			if (roles == null)
				roles = root.Child("roles");
			roles.Set(artistName, role.Own ? (object)OwnWord : role.Roles.Cast<object>().ToList());
		}

		/// <summary>Moves a choice kept under one artist's name to another (an animation renamed in the art), over any the other had.</summary>
		public void MoveRole(string from, string to)
		{
			ArtRole role;
			if (from == to || !Roles().TryGetValue(from, out role))
				return;
			SetRole(from, null);
			SetRole(to, role);
		}

		/// <summary>The choices as one text (to remember for undo, and compare), or null when there are none.</summary>
		public string RolesText
		{
			get
			{
				ArtJsonObject roles = root.Get("roles") as ArtJsonObject;
				return roles == null || roles.Keys.Count == 0 ? null : ArtJson.Write(roles);
			}
			set
			{
				ArtJsonObject roles = null;
				try
				{
					roles = string.IsNullOrEmpty(value) ? null : ArtJson.Parse(value) as ArtJsonObject;
				}
				catch (FormatException)
				{
				}
				if (roles == null || roles.Keys.Count == 0)
					root.Remove("roles");
				else
					root.Set("roles", roles);
			}
		}

		/// <summary>The artist's name of each animation the program last wrote into the flipbook, by the game name it was written under (so screens that don't read the art can name it as the artist did).</summary>
		public Dictionary<string, string> WrittenFrom()
		{
			Dictionary<string, string> all = new Dictionary<string, string>(StringComparer.Ordinal);
			ArtJsonObject from = root.Get("writtenFrom") as ArtJsonObject;
			if (from != null)
				foreach (string name in from.Keys)
					if (from.Get(name) is string)
						all[name] = (string)from.Get(name);
			return all;
		}

		/// <summary>The artist's name of each animation a unit's own art plays as, by the game's name (WrittenFrom), for a unit drawn by a flipbook of own art in a mod (its rig name, MetaExo); empty for any other body.</summary>
		public static Dictionary<string, string> ArtistNamesOf(string modFolder, string unit)
		{
			if (string.IsNullOrEmpty(modFolder) || string.IsNullOrEmpty(unit) || !Directory.Exists(FlipbookWriter.UnitFolder(modFolder, unit)))
				return new Dictionary<string, string>(StringComparer.Ordinal);
			return Of(modFolder, unit).WrittenFrom();
		}

		/// <summary>Notes the artist's name of each animation written, by game name (none: forgotten).</summary>
		public void SetWrittenFrom(IEnumerable<KeyValuePair<string, string>> written)
		{
			ArtJsonObject from = new ArtJsonObject();
			foreach (KeyValuePair<string, string> kv in written)
				from.Set(kv.Key, kv.Value);
			if (from.Keys.Count == 0)
				root.Remove("writtenFrom");
			else
				root.Set("writtenFrom", from);
		}

		/// <summary>Whether colour is bled into the clear pixels round the art as it is written (ArtScale.Bleed: art saved with black or white in its clear pixels draws without a fringe); off unless chosen (new art gets it on: WorkbenchSession.UseArt).</summary>
		public bool CleanEdges
		{
			get { return root.Get("cleanEdges") is bool && (bool)root.Get("cleanEdges"); }
			set { root.Set("cleanEdges", value); }
		}

		/// <summary>Whether clean edges was ever chosen (on or off) for the unit.</summary>
		public bool CleanEdgesChosen => root.Get("cleanEdges") is bool;

		/// <summary>How the art's pixels are drawn when chosen in the program: "point" (sharp, pixel art) or "smooth"; null when not chosen (the flipbook's own, else decided by the art).</summary>
		public string Filter
		{
			get
			{
				string f = root.Get("filter") as string;
				return f == "point" || f == "smooth" ? f : null;
			}
			set
			{
				if (value == "point" || value == "smooth")
					root.Set("filter", value);
				else
					root.Remove("filter");
			}
		}

		/// <summary>An animation's transform chosen in the program (bigger or smaller, moved, turned, faded: ArtTransform), by its game name; the identity when none.</summary>
		public ArtTransform TransformOf(string animation)
		{
			ArtJsonObject all = root.Get("transforms") as ArtJsonObject;
			return ArtTransform.From(all == null ? null : all.Get(animation) as ArtJsonObject);
		}

		/// <summary>The animations given a transform, by game name.</summary>
		public List<string> Transformed()
		{
			ArtJsonObject all = root.Get("transforms") as ArtJsonObject;
			return all == null ? new List<string>() : all.Keys.Where(k => !TransformOf(k).Identity).ToList();
		}

		/// <summary>Sets an animation's transform (the identity forgets it).</summary>
		public void SetTransform(string animation, ArtTransform transform)
		{
			ArtJsonObject all = root.Get("transforms") as ArtJsonObject;
			if (transform == null || transform.Identity)
			{
				if (all == null)
					return;
				all.Remove(animation);
				if (all.Keys.Count == 0)
					root.Remove("transforms");
				return;
			}
			if (all == null)
				all = root.Child("transforms");
			all.Set(animation, transform.ToJson());
		}

		/// <summary>The art's recolour chosen in the program (colours swapped, the rest turned: ArtRecolour); the identity when none.</summary>
		public ArtRecolour Recolour
		{
			get { return ArtRecolour.From(root.Get("recolour") as ArtJsonObject); }
			set
			{
				ArtJsonObject kept = value?.Limited().ToJson();
				if (kept == null)
					root.Remove("recolour");
				else
					root.Set("recolour", kept);
			}
		}

		/// <summary>The choices that change how the art is read: its loose PNG files as named poses and the animations typed from them, and each sheet's cut and animations typed (ArtReadChoices).</summary>
		public ArtReadChoices Reading()
		{
			ArtReadChoices read = new ArtReadChoices();
			ArtJsonObject poses = root.Get("poses") as ArtJsonObject;
			if (poses != null)
			{
				read.Poses = true;
				read.PosePicks = ArtPicks.From(poses.Get("animations") as ArtJsonObject);
			}
			ArtJsonObject sheets = root.Get("sheets") as ArtJsonObject;
			if (sheets != null)
				foreach (string file in sheets.Keys)
				{
					SheetChoice c = SheetChoice.From(sheets.Get(file) as ArtJsonObject);
					if (c != null)
						read.Sheets[file] = c;
				}
			return read;
		}

		/// <summary>Reads loose PNG files as a pack of named poses with these animations typed (none: one per run of poses), or not (off: numbered frames grouped by name).</summary>
		public void SetPoses(bool on, ArtPicks picks = null)
		{
			if (!on)
			{
				root.Remove("poses");
				return;
			}
			ArtJsonObject poses = new ArtJsonObject();
			if (picks != null && picks.Any)
				poses.Set("animations", picks.ToJson());
			root.Set("poses", poses);
		}

		/// <summary>Sets how a sheet file (by its name) is read: its grid and animations typed; null forgets it (a PNG is then frames again, a sheet with data read by its data).</summary>
		public void SetSheet(string file, SheetChoice choice)
		{
			string name = System.IO.Path.GetFileName(file ?? "");
			ArtJsonObject sheets = root.Get("sheets") as ArtJsonObject;
			ArtJsonObject kept = choice?.ToJson();
			if (kept == null || kept.Keys.Count == 0)
			{
				if (sheets == null)
					return;
				sheets.Remove(name);
				if (sheets.Keys.Count == 0)
					root.Remove("sheets");
				return;
			}
			if (sheets == null)
				sheets = root.Child("sheets");
			sheets.Set(name, kept);
		}

		/// <summary>The keys of how the art is read and drawn (poses, sheets, transforms, filter, clean edges, recolour).</summary>
		static readonly string[] ArtKeys = { "poses", "sheets", "transforms", "filter", "cleanEdges", "recolour" };

		/// <summary>How the art is read and drawn (ArtKeys) as one text (to remember for undo, and compare), or null when none is chosen.</summary>
		public string ArtText
		{
			get
			{
				ArtJsonObject o = new ArtJsonObject();
				foreach (string k in ArtKeys)
					if (root.Get(k) != null)
						o.Set(k, root.Get(k));
				return o.Keys.Count == 0 ? null : ArtJson.Write(o);
			}
			set
			{
				ArtJsonObject o = null;
				try
				{
					o = string.IsNullOrEmpty(value) ? null : ArtJson.Parse(value) as ArtJsonObject;
				}
				catch (FormatException)
				{
				}
				foreach (string k in ArtKeys)
				{
					object v = o?.Get(k);
					if (v == null)
						root.Remove(k);
					else
						root.Set(k, v);
				}
			}
		}

		/// <summary>Writes the choices (and every other key the file held), taking the file away when nothing is left in it; returns whether the file changed.</summary>
		public bool Save()
		{
			if (root.Keys.Count == 0)
			{
				if (!File.Exists(Path))
					return false;
				File.Delete(Path);
				return true;
			}
			Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path));
			return FlipbookWriter.WriteIfChanged(Path, System.Text.Encoding.UTF8.GetBytes(ArtJson.Write(root)));
		}

		/// <summary>A shadow size kept within LeastShadow and MostShadow.</summary>
		static double Clamp(double size)
		{
			return Math.Max(LeastShadow, Math.Min(MostShadow, size));
		}
	}
}
