using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Lokr.Studio.Art
{
	/// <summary>What is wrong with an animation's frames as typed (ArtFrameText.Parse): nothing, no frames, a word naming no frame, or a hold of less than one frame.</summary>
	public enum ArtFrameTextProblem
	{
		/// <summary>Read.</summary>
		None,
		/// <summary>It names no frame.</summary>
		Empty,
		/// <summary>A word names no frame of the art (Word).</summary>
		Unknown,
		/// <summary>A frame held for less than one frame (pose*0).</summary>
		BadHold
	}

	/// <summary>An animation's frames typed as words, as the kit typed a pack of named poses: frames by name or by number (counted from 1), separated by commas or spaces (a name holding spaces, "ana 3", between commas); name*3 a frame held for three frames; walk0-7 (or walk_01-08, walk7-0, 3-6) a run of numbered frames; Write gives the shortest such text for frames in order.</summary>
	public static class ArtFrameText
	{
		/// <summary>The frames a text names, as places in names (a frame held repeated), or null with what is wrong and the word it is about.</summary>
		public static List<int> Parse(string text, IList<string> names, out ArtFrameTextProblem problem, out string word)
		{
			problem = ArtFrameTextProblem.None;
			word = null;
			Dictionary<string, int> byName = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
			for (int i = 0; i < names.Count; i++)
				if (!byName.ContainsKey(names[i]))
					byName[names[i]] = i;
			List<int> frames = new List<int>();
			foreach (string part in Regex.Split(text ?? "", "[,;]+"))
			{
				string whole = part.Trim();
				if (whole.Length == 0)
					continue;
				if (Token(whole, byName, names.Count, frames, out problem, out word))
					continue;
				if (problem == ArtFrameTextProblem.BadHold)
					return null;
				foreach (string token in Regex.Split(whole, "\\s+"))
				{
					if (token.Length == 0)
						continue;
					if (!Token(token, byName, names.Count, frames, out problem, out word))
						return null;
				}
				problem = ArtFrameTextProblem.None;
				word = null;
			}
			if (frames.Count == 0)
			{
				problem = ArtFrameTextProblem.Empty;
				return null;
			}
			return frames;
		}

		/// <summary>Adds the frames one word names (a name, a number, a run, any of them held: name*3) to frames; false with what is wrong and the word when it names none.</summary>
		static bool Token(string token, Dictionary<string, int> byName, int count, List<int> frames, out ArtFrameTextProblem problem, out string word)
		{
			problem = ArtFrameTextProblem.None;
			word = null;
			Match held = Regex.Match(token, "^(.+?)\\s*\\*\\s*([0-9]{1,4})$");
			string what = held.Success ? held.Groups[1].Value.Trim() : token;
			int times = held.Success ? int.Parse(held.Groups[2].Value, CultureInfo.InvariantCulture) : 1;
			if (times < 1)
			{
				problem = ArtFrameTextProblem.BadHold;
				word = token;
				return false;
			}
			List<int> run = RunOf(byName, count, what);
			if (run == null)
			{
				problem = ArtFrameTextProblem.Unknown;
				word = what;
				return false;
			}
			foreach (int f in run)
				for (int k = 0; k < times; k++)
					frames.Add(f);
			return true;
		}

		/// <summary>Frames in order (places in names) as their shortest text: each frame by its name, one held as name*N, a run of numbered frames held alike as walk0-7 (Parse reads it back).</summary>
		public static string Write(IList<int> frames, IList<string> names)
		{
			List<KeyValuePair<string, int>> held = new List<KeyValuePair<string, int>>();
			foreach (int f in frames)
			{
				string name = f >= 0 && f < names.Count ? names[f] : (f + 1).ToString(CultureInfo.InvariantCulture);
				if (held.Count > 0 && held[held.Count - 1].Key == name)
					held[held.Count - 1] = new KeyValuePair<string, int>(name, held[held.Count - 1].Value + 1);
				else
					held.Add(new KeyValuePair<string, int>(name, 1));
			}
			List<string> parts = new List<string>();
			for (int i = 0; i < held.Count;)
			{
				Match first = Regex.Match(held[i].Key, "^(.*?)([0-9]{1,6})$");
				int number = first.Success ? int.Parse(first.Groups[2].Value, CultureInfo.InvariantCulture) : 0;
				int step = first.Success && i + 1 < held.Count && held[i + 1].Key == Numbered(first.Groups[1].Value, first.Groups[2].Value, number - 1) ? -1 : 1;
				int j = i;
				while (first.Success && j + 1 < held.Count && held[j + 1].Value == held[i].Value && held[j + 1].Key == Numbered(first.Groups[1].Value, first.Groups[2].Value, number + step * (j + 1 - i)))
					j++;
				string part = j > i ? held[i].Key + "-" + Regex.Match(held[j].Key, "[0-9]+$").Value : held[i].Key;
				parts.Add(part + (held[i].Value > 1 ? "*" + held[i].Value.ToString(CultureInfo.InvariantCulture) : ""));
				i = j + 1;
			}
			return string.Join(", ", parts.ToArray());
		}

		/// <summary>Plain numbers from 1 to count, as the names of frames known only by their place (a grid sheet's cells).</summary>
		public static List<string> Numbers(int count)
		{
			List<string> names = new List<string>();
			for (int i = 1; i <= count; i++)
				names.Add(i.ToString(CultureInfo.InvariantCulture));
			return names;
		}

		/// <summary>A numbered frame's name in a run starting at a number: the run's name, then the number, with as many digits as the first when it has leading zeros (walk_08, walk_09, walk_10).</summary>
		static string Numbered(string stem, string first, int number)
		{
			string digits = number.ToString(CultureInfo.InvariantCulture);
			return stem + (first.Length > 1 && first[0] == '0' ? digits.PadLeft(first.Length, '0') : digits);
		}

		/// <summary>The frames a word names: the frame of that name, a number counted from 1, else the run of numbered frames it names (walk0-7, walk7-0 backwards, 3-6), or null.</summary>
		static List<int> RunOf(Dictionary<string, int> byName, int count, string what)
		{
			int at;
			if (byName.TryGetValue(what, out at))
				return new List<int> { at };
			int place;
			if (int.TryParse(what, NumberStyles.None, CultureInfo.InvariantCulture, out place) && place >= 1 && place <= count)
				return new List<int> { place - 1 };
			Match range = Regex.Match(what, "^(.*?)([0-9]{1,6})-([0-9]{1,6})$");
			if (!range.Success)
				return null;
			string stem = range.Groups[1].Value;
			string start = range.Groups[2].Value;
			int from = int.Parse(start, CultureInfo.InvariantCulture);
			int to = int.Parse(range.Groups[3].Value, CultureInfo.InvariantCulture);
			if (Math.Abs(to - from) > 1000)
				return null;
			List<int> run = new List<int>();
			for (int n = from; ; n += Math.Sign(to - from))
			{
				int next;
				if (byName.TryGetValue(Numbered(stem, start, n), out next))
					run.Add(next);
				else if (stem.Length == 0 && n >= 1 && n <= count)
					run.Add(n - 1);
				else
					return null;
				if (n == to)
					return run;
			}
		}
	}
}
