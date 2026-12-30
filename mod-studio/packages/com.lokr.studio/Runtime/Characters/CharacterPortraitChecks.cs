using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Lokr.Studio.Art;

namespace Lokr.Studio.Characters
{
	/// <summary>The fight portraits' check (the kit's RigPortraitFit, as the brief words it: a portrait pose with no head): the game draws the fight's initiative and turn portraits live from a pose of the body (PortraitInitiative or PortraitTurn, else Portrait, else StandStatic; a flipbook's stand-in Stand when it has none), framed round its origin (CharacterPortraits.Frame), so a pose whose Head attach point is outside that frame, or that has none, shows no face there. For the mod's own body only (a game body has the game's poses): a part rig's Head at the pose's first frame; a flipbook's Head (one for all its frames), unless the pose is one the program placed (placed.json) or will place when the character is saved (its portraits drawn from its pose).</summary>
	public static class CharacterPortraitChecks
	{
		/// <summary>A fight portrait whose pose has no Head point (Values: place, pose).</summary>
		public const string NoHead = "portrait_no_head";

		/// <summary>A fight portrait whose pose's Head point is outside its frame (Values: place, pose, where: above, below or beside).</summary>
		public const string HeadOutside = "portrait_head_outside";

		/// <summary>The fight's places drawn from a pose.</summary>
		public static readonly PortraitPlace[] Places = { PortraitPlace.Initiative, PortraitPlace.Turn };

		/// <summary>The character's fight portraits' problems: one for each place whose pose shows no head, its fix drawing the portraits from its pose when saving would then place the pose (a hero's flipbook whose portraits aren't drawn from its pose, the pose not its own).</summary>
		public static List<CharacterProblem> Of(CharacterDraft draft, ICharacterSource game)
		{
			List<CharacterProblem> problems = new List<CharacterProblem>();
			CharacterBody body = draft.Body;
			if (body == null || body.Kind == BodyKind.None || body.Kind == BodyKind.Game || body.Kind == BodyKind.Repaint || string.IsNullOrEmpty(body.Folder) || string.IsNullOrEmpty(draft.ModRoot))
			{
				return problems;
			}
			string folder = Path.Combine(draft.ModRoot, body.Folder.Replace('/', Path.DirectorySeparatorChar));
			if (!Directory.Exists(folder))
			{
				return problems;
			}
			bool rig = RigDetails.Is(folder);
			bool drawn = draft.Kind == CharacterKind.Enemy || draft.PortraitsFromPose && !(game != null && game.HasUniqueId(draft.UniqueId));
			foreach (PortraitPlace place in Places)
			{
				bool skip = false;
				(string pose, double x, double y)? head = rig ? RigHead(folder, place) : FlipbookHead(folder, place, drawn, out skip);
				if (skip || head == null)
				{
					continue;
				}
				string code = CharacterPortraits.Code(place);
				bool fixable = !rig && !drawn && head.Value.pose != CharacterPortraits.PoseFolder(place);
				if (double.IsNaN(head.Value.x))
				{
					problems.Add(Problem(NoHead, fixable, ("place", code), ("pose", head.Value.pose)));
					continue;
				}
				PortraitArea frame = CharacterPortraits.Frame(place);
				(string pose, double hx, double hy) = head.Value;
				if (hx >= frame.X && hx <= frame.Right && hy >= frame.Y && hy <= frame.Top)
				{
					continue;
				}
				string where = hy > frame.Top ? "above" : hy < frame.Y ? "below" : "beside";
				problems.Add(Problem(HeadOutside, fixable, ("place", code), ("pose", pose), ("where", where), ("units", Math.Round(hy > frame.Top ? hy - frame.Top : hy < frame.Y ? frame.Y - hy : Math.Min(Math.Abs(hx - frame.X), Math.Abs(hx - frame.Right)), 2).ToString(CultureInfo.InvariantCulture))));
			}
			return Grouped(problems);
		}

		/// <summary>The places' problems of one pose alike (the same code, pose and where) as one, its places one a line.</summary>
		private static List<CharacterProblem> Grouped(List<CharacterProblem> problems)
		{
			List<CharacterProblem> grouped = new List<CharacterProblem>();
			foreach (IGrouping<string, CharacterProblem> alike in problems.GroupBy(p => p.Code + "|" + p["pose"] + "|" + p["where"]))
			{
				CharacterProblem first = alike.First();
				first.Values["place"] = string.Join("\n", alike.Select(p => p["place"]));
				grouped.Add(first);
			}
			return grouped;
		}

		private static CharacterProblem Problem(string code, bool fixable, params (string name, string value)[] values)
		{
			CharacterProblem problem = new CharacterProblem { Code = code, Severity = ProblemSeverity.Warning, Place = ProblemPlace.Portraits, Fix = fixable ? CharacterProblems.FixDrawPoses : null };
			foreach ((string name, string value) in values)
			{
				problem.Values[name] = value;
			}
			return problem;
		}

		/// <summary>A part rig's pose for a place (the first of the place's poses it has) and its Head attach point at its first frame in rig units round the origin (NaN when it has none); null when it has none of the poses (or its rig.json can't be read).</summary>
		public static (string pose, double x, double y)? RigHead(string folder, PortraitPlace place)
		{
			ArtJsonObject root;
			try
			{
				root = ArtJson.Parse(File.ReadAllText(Path.Combine(folder, RigDetails.File))) as ArtJsonObject;
			}
			catch (Exception exception) when (exception is IOException || exception is FormatException || exception is UnauthorizedAccessException)
			{
				return null;
			}
			if (root == null)
			{
				return null;
			}
			double perUnit = root.Get("pixelsToUnits") is double p && p > 0 ? p : 100;
			List<ArtJsonObject> animations = (root.Get("animations") as List<object> ?? new List<object>()).OfType<ArtJsonObject>().ToList();
			foreach (string pose in CharacterPortraits.Poses(place))
			{
				ArtJsonObject animation = animations.FirstOrDefault(a => a.Get("name") as string == pose);
				if (animation == null)
				{
					continue;
				}
				ArtJsonObject frame = (animation.Get("frames") as List<object> ?? new List<object>()).OfType<ArtJsonObject>().FirstOrDefault();
				ArtJsonObject point = (frame?.Get("attachPoints") as List<object> ?? new List<object>()).OfType<ArtJsonObject>().FirstOrDefault(a => a.Get("name") as string == "Head");
				List<object> matrix = point?.Get("matrix") as List<object>;
				if (matrix == null || matrix.Count != 6 || !(matrix[4] is double) || !(matrix[5] is double))
				{
					return (pose, double.NaN, double.NaN);
				}
				return (pose, (double)matrix[4] / perUnit, -(double)matrix[5] / perUnit);
			}
			return null;
		}

		/// <summary>A flipbook's pose for a place (the first of the place's poses it has a folder of, else its stand-in Stand) and its Head attach point in units round its pivot (NaN when it names none); skip says the pose is (or will be) placed by the program: one with placed.json, or none of its own while its fight portraits are drawn from its pose on saving.</summary>
		public static (string pose, double x, double y)? FlipbookHead(string folder, PortraitPlace place, bool drawn, out bool skip)
		{
			skip = false;
			string pose = CharacterPortraits.Poses(place).FirstOrDefault(p => Directory.Exists(Path.Combine(folder, p)));
			string own = CharacterPortraits.PoseFolder(place);
			if (pose == own && File.Exists(Path.Combine(folder, own, CharacterPortraits.PoseNote)) || pose != own && drawn)
			{
				skip = true;
				return null;
			}
			FlipbookDetails flipbook = FlipbookDetails.Read(folder);
			if (flipbook.Width <= 0 || flipbook.Height <= 0)
			{
				skip = true;
				return null;
			}
			pose = pose ?? "Stand";
			FlipbookPoint head = flipbook.Points.FirstOrDefault(p => p.Name == "Head");
			if (head == null)
			{
				return (pose, double.NaN, double.NaN);
			}
			return (pose, (head.X - flipbook.PivotX) * flipbook.Width / flipbook.PixelsPerUnit, (head.Y - flipbook.PivotY) * flipbook.Height / flipbook.PixelsPerUnit);
		}
	}
}
