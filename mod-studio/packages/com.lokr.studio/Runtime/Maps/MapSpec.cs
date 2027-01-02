using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.View.Map;
using UnityEngine;

namespace Lokr.Studio.Maps
{
	/// <summary>A map.json as the map screen holds it: every setting the game's builder reads (ModMaps.Keys), each node and road as written (a road's settings the game doesn't read kept), the settings of content API 3.31 ("plain", "zoom", "roads", "groups", "scenery") as JSON trees read by the game's reader (a piece's settings the screen doesn't know kept), and any other setting kept as it was; read leniently and written in the shape the game's export writes (ModMaps.Export: the same text for a shipped map's export), so the game's builder (ModMaps.Build) is what says whether it works.</summary>
	public sealed class MapSpec
	{
		/// <summary>A node: its id and place in the map's units, its depth only when the file gives one (else the base's nodes' depth).</summary>
		public sealed class Node
		{
			public string id;

			public Vector2 position;

			public float? z;

			/// <summary>A copy of it.</summary>
			public Node Copy()
			{
				return new Node { id = id, position = position, z = z };
			}
		}

		/// <summary>A road from one node to another: its curve's points in the map's units (the first at its from node, the last at its to node, bends between), and the curve's settings and stops only when the file gives them (else the game's: curvature 0.5, 5 samples, open, one stop in the middle).</summary>
		public sealed class Road
		{
			public string from;

			public string to;

			public List<Vector2> points = new List<Vector2>();

			public float? z;

			public float? curvature;

			public int? samples;

			public bool closed;

			/// <summary>Where its stops are, each a share of the way from its from node (none: no stops); null: the game's one stop in the middle.</summary>
			public List<float> intermediates;

			/// <summary>Whether the game draws it when the map has "roads" (false: "road": false, none drawn there; null: drawn).</summary>
			public bool? road;

			/// <summary>Its settings the game's builder doesn't read, kept as they were (name, JSON).</summary>
			public List<KeyValuePair<string, string>> others = new List<KeyValuePair<string, string>>();

			/// <summary>A copy of it.</summary>
			public Road Copy()
			{
				return new Road { from = from, to = to, points = new List<Vector2>(points), z = z, curvature = curvature, samples = samples, closed = closed, intermediates = intermediates == null ? null : new List<float>(intermediates), road = road, others = new List<KeyValuePair<string, string>>(others) };
			}
		}

		/// <summary>The shipped map it builds on (null: the game's default, ModMaps.DefaultBase).</summary>
		public string baseMap;

		/// <summary>The name of its own art in its folder (null: the base's art).</summary>
		public string background;

		/// <summary>Its own art's pixels per unit (null: as wide as the base's art).</summary>
		public float? pixelsPerUnit;

		/// <summary>Whether the base's scenery stays over its own art (null: not given, so it goes).</summary>
		public bool? keepDecorations;

		/// <summary>The box its camera keeps inside, in the map's units (null: the base's, or its own art's).</summary>
		public Rect? bounds;

		/// <summary>The song it plays in place of its base's (null: the base's).</summary>
		public string music;

		/// <summary>"plain" as written (true: a plain surface of our own in place of the base's art and scenery), or null.</summary>
		public JSONNode plain;

		/// <summary>"zoom" as written ([nearest, farthest], the heights of the camera's view in the map's units), or null.</summary>
		public JSONNode zoom;

		/// <summary>"roads" as written ("plain", or {"picture": ..., "width": ..., "tile": ...}), or null: no roads drawn.</summary>
		public JSONNode roads;

		/// <summary>"groups" as written ({"name": {"chance": ...}, ...}), or null.</summary>
		public JSONNode groups;

		/// <summary>"scenery" as written (a list of pieces, each a JSON object of its settings), or null.</summary>
		public JSONNode scenery;

		public List<Node> nodes = new List<Node>();

		public List<Road> connections = new List<Road>();

		/// <summary>Settings the game's builder doesn't read, kept as they were (name, JSON).</summary>
		public List<KeyValuePair<string, string>> others = new List<KeyValuePair<string, string>>();

		/// <summary>The base it builds on, the game's default when it names none.</summary>
		public string Base => string.IsNullOrEmpty(baseMap) ? ModMaps.DefaultBase : baseMap;

		/// <summary>A node by id, or null.</summary>
		public Node NodeOf(string id)
		{
			return nodes.FirstOrDefault(n => n.id == id);
		}

		/// <summary>The keys of content API 3.31 the screen keeps as JSON trees, in the order they are written.</summary>
		public static readonly string[] TreeKeys = { "plain", "zoom", "roads", "groups", "scenery" };

		/// <summary>The settings of a road the screen reads (the rest are kept as they were).</summary>
		public static readonly string[] RoadKeys = { "from", "to", "points", "z", "curvature", "samples", "closed", "intermediates", "road" };

		/// <summary>Whether it draws a plain surface of our own ("plain": true, as the game reads it: ModMaps.IsPlain).</summary>
		public bool IsPlain => plain != null && plain.IsBoolean && plain.AsBool;

		/// <summary>Its pieces of scenery (the JSON objects in "scenery"), none when it has none or it isn't a list.</summary>
		public IEnumerable<JSONNode> Pieces => scenery != null && scenery.IsArray ? scenery.Children.Where(p => p != null && p.IsObject) : Enumerable.Empty<JSONNode>();

		/// <summary>A piece of its scenery by id, or null.</summary>
		public JSONNode PieceOf(string id)
		{
			return id == null ? null : Pieces.FirstOrDefault(p => p.HasKey("id") && p["id"].IsString && p["id"].Value == id);
		}

		/// <summary>Its pieces' ids in order (a piece without one left out).</summary>
		public List<string> PieceIds => Pieces.Where(p => p.HasKey("id") && p["id"].IsString).Select(p => p["id"].Value).ToList();

		/// <summary>"zoom" as [nearest, farthest] as the game reads it (ModMaps.Zoom), or null.</summary>
		public float[] Zoom => ModMaps.Zoom(ZoomSpec());

		private JSONNode ZoomSpec()
		{
			JSONObject spec = new JSONObject();
			if (zoom != null)
			{
				spec["zoom"] = zoom;
			}
			return spec;
		}

		/// <summary>Reads a map.json (comments allowed, as the game reads one); what doesn't fit the map's shape is said in problems and left out or kept as the game would read it; null when it isn't a JSON object.</summary>
		public static MapSpec Parse(string text, out List<string> problems)
		{
			problems = new List<string>();
			JSONNode json;
			try
			{
				json = JSONNode.Parse(JsonText.StripComments(text ?? ""));
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				problems.Add("not valid JSON (" + exception.Message + ")");
				return null;
			}
			if (json == null || !json.IsObject)
			{
				problems.Add("a map.json is a JSON object with its \"nodes\" and \"connections\"");
				return null;
			}
			MapSpec spec = new MapSpec
			{
				baseMap = Text(json["base"]),
				background = Text(json["background"]),
				music = Given(json["music"]) ? json["music"].Value : null
			};
			if (Given(json["pixelsPerUnit"]))
			{
				spec.pixelsPerUnit = json["pixelsPerUnit"].AsFloat;
			}
			if (Given(json["keepDecorations"]))
			{
				spec.keepDecorations = json["keepDecorations"].AsBool;
			}
			if (Given(json["bounds"]))
			{
				JSONNode box = json["bounds"];
				if (box.IsArray && box.Count == 4 && box.Children.All(v => v.IsNumber))
				{
					spec.bounds = Rect.MinMaxRect(box[0].AsFloat, box[1].AsFloat, box[2].AsFloat, box[3].AsFloat);
				}
				else
				{
					problems.Add("\"bounds\" is [minX, minY, maxX, maxY]: left out");
				}
			}
			foreach (JSONNode entry in Given(json["nodes"]) && json["nodes"].IsArray ? json["nodes"].Children : Enumerable.Empty<JSONNode>())
			{
				Node node = new Node { id = entry["id"].Value };
				JSONNode at = entry["position"];
				if (at != null && at.IsArray && at.Count >= 2)
				{
					node.position = new Vector2(at[0].AsFloat, at[1].AsFloat);
					if (at.Count > 2)
					{
						node.z = at[2].AsFloat;
					}
				}
				else
				{
					problems.Add("node " + node.id + ": a position is [x, y] or [x, y, z]");
				}
				spec.nodes.Add(node);
			}
			foreach (JSONNode entry in Given(json["connections"]) && json["connections"].IsArray ? json["connections"].Children : Enumerable.Empty<JSONNode>())
			{
				Road road = new Road { from = entry["from"].Value, to = entry["to"].Value, closed = Given(entry["closed"]) && entry["closed"].AsBool };
				foreach (JSONNode point in Given(entry["points"]) && entry["points"].IsArray ? entry["points"].Children : Enumerable.Empty<JSONNode>())
				{
					if (point.IsArray && point.Count >= 2)
					{
						road.points.Add(new Vector2(point[0].AsFloat, point[1].AsFloat));
					}
					else
					{
						problems.Add("the road " + road.from + "-" + road.to + ": a point is [x, y]");
					}
				}
				if (Given(entry["z"]))
				{
					road.z = entry["z"].AsFloat;
				}
				if (Given(entry["curvature"]))
				{
					road.curvature = entry["curvature"].AsFloat;
				}
				if (Given(entry["samples"]))
				{
					road.samples = entry["samples"].AsInt;
				}
				if (Given(entry["intermediates"]) && entry["intermediates"].IsArray)
				{
					road.intermediates = entry["intermediates"].Children.Select(at => at.AsFloat).ToList();
				}
				if (entry.HasKey("road") && entry["road"].IsBoolean)
				{
					road.road = entry["road"].AsBool;
				}
				foreach (KeyValuePair<string, JSONNode> other in entry.Linq.Where(p => !RoadKeys.Contains(p.Key) || p.Key == "road" && !p.Value.IsBoolean))
				{
					road.others.Add(new KeyValuePair<string, string>(other.Key, other.Value.ToString()));
				}
				spec.connections.Add(road);
			}
			foreach (string key in TreeKeys)
			{
				if (json.HasKey(key) && !json[key].IsNull)
				{
					JSONNode tree = json[key];
					switch (key)
					{
						case "plain": spec.plain = tree; break;
						case "zoom": spec.zoom = tree; break;
						case "roads": spec.roads = tree; break;
						case "groups": spec.groups = tree; break;
						default: spec.scenery = tree; break;
					}
				}
			}
			foreach (string key in json.Keys)
			{
				if (!ModMaps.Keys.Contains(key))
				{
					spec.others.Add(new KeyValuePair<string, string>(key, json[key].ToString()));
				}
			}
			return spec;
		}

		/// <summary>The map.json text: "base", then the settings it gives (its own art and its size, the scenery kept, the plain surface, the camera's box, its zoom, the music, the roads drawn, then settings the game doesn't read, as they were), then its nodes and roads in the shape the game's export writes them, then its groups and its scenery, a piece a line.</summary>
		public string Write()
		{
			List<string> parts = new List<string> { "\t\"base\": " + JsonText.Quote(Base) };
			if (background != null)
			{
				parts.Add("\t\"background\": " + JsonText.Quote(background));
			}
			if (pixelsPerUnit.HasValue)
			{
				parts.Add("\t\"pixelsPerUnit\": " + Number(pixelsPerUnit.Value));
			}
			if (keepDecorations.HasValue)
			{
				parts.Add("\t\"keepDecorations\": " + (keepDecorations.Value ? "true" : "false"));
			}
			if (plain != null)
			{
				parts.Add("\t\"plain\": " + Inline(plain));
			}
			if (bounds.HasValue)
			{
				Rect box = bounds.Value;
				parts.Add("\t\"bounds\": [" + Number(box.xMin) + ", " + Number(box.yMin) + ", " + Number(box.xMax) + ", " + Number(box.yMax) + "]");
			}
			if (zoom != null)
			{
				parts.Add("\t\"zoom\": " + Inline(zoom));
			}
			if (music != null)
			{
				parts.Add("\t\"music\": " + JsonText.Quote(music));
			}
			if (roads != null)
			{
				parts.Add("\t\"roads\": " + Inline(roads));
			}
			foreach (KeyValuePair<string, string> other in others)
			{
				parts.Add("\t" + JsonText.Quote(other.Key) + ": " + other.Value);
			}
			StringBuilder list = new StringBuilder("\t\"nodes\": [\n");
			for (int i = 0; i < nodes.Count; i++)
			{
				Node node = nodes[i];
				list.Append("\t\t{ \"id\": ").Append(JsonText.Quote(node.id ?? "")).Append(", \"position\": [").Append(Number(node.position.x)).Append(", ").Append(Number(node.position.y));
				if (node.z.HasValue)
				{
					list.Append(", ").Append(Number(node.z.Value));
				}
				list.Append("] }").Append(i < nodes.Count - 1 ? ",\n" : "\n");
			}
			list.Append("\t]");
			parts.Add(list.ToString());
			list = new StringBuilder("\t\"connections\": [\n");
			for (int i = 0; i < connections.Count; i++)
			{
				Road road = connections[i];
				list.Append("\t\t{ \"from\": ").Append(JsonText.Quote(road.from ?? "")).Append(", \"to\": ").Append(JsonText.Quote(road.to ?? ""));
				list.Append(", \"points\": [").Append(string.Join(", ", road.points.Select(p => "[" + Number(p.x) + ", " + Number(p.y) + "]"))).Append("]");
				if (road.z.HasValue)
				{
					list.Append(", \"z\": ").Append(Number(road.z.Value));
				}
				if (road.curvature.HasValue)
				{
					list.Append(", \"curvature\": ").Append(Number(road.curvature.Value));
				}
				if (road.samples.HasValue)
				{
					list.Append(", \"samples\": ").Append(road.samples.Value.ToString(CultureInfo.InvariantCulture));
				}
				if (road.closed)
				{
					list.Append(", \"closed\": true");
				}
				if (road.intermediates != null)
				{
					list.Append(", \"intermediates\": [").Append(string.Join(", ", road.intermediates.Select(Number))).Append("]");
				}
				if (road.road.HasValue)
				{
					list.Append(", \"road\": ").Append(road.road.Value ? "true" : "false");
				}
				foreach (KeyValuePair<string, string> other in road.others)
				{
					list.Append(", ").Append(JsonText.Quote(other.Key)).Append(": ").Append(other.Value);
				}
				list.Append(" }").Append(i < connections.Count - 1 ? ",\n" : "\n");
			}
			list.Append("\t]");
			parts.Add(list.ToString());
			if (groups != null)
			{
				parts.Add("\t\"groups\": " + Inline(groups));
			}
			if (scenery != null)
			{
				parts.Add("\t\"scenery\": " + (scenery.IsArray && scenery.Count > 0 ? "[\n" + string.Join(",\n", scenery.Children.Select(p => "\t\t" + Inline(p))) + "\n\t]" : Inline(scenery)));
			}
			return "{\n" + string.Join(",\n", parts) + "\n}\n";
		}

		/// <summary>A JSON value on one line, as the map's nodes are written: objects as { "key": value, ... }, lists as [a, b], numbers as the game's reader holds them.</summary>
		public static string Inline(JSONNode value)
		{
			if (value == null || value.IsNull)
			{
				return "null";
			}
			if (value.IsObject)
			{
				List<KeyValuePair<string, JSONNode>> pairs = value.Linq.ToList();
				return pairs.Count == 0 ? "{}" : "{ " + string.Join(", ", pairs.Select(p => JsonText.Quote(p.Key) + ": " + Inline(p.Value))) + " }";
			}
			if (value.IsArray)
			{
				return "[" + string.Join(", ", value.Children.Select(Inline)) + "]";
			}
			if (value.IsString)
			{
				return JsonText.Quote(value.Value);
			}
			if (value.IsBoolean)
			{
				return value.AsBool ? "true" : "false";
			}
			return value.Value;
		}

		/// <summary>The map as the game's builder reads it (its text parsed by the game's reader).</summary>
		public JSONNode Json()
		{
			return JSONNode.Parse(Write());
		}

		/// <summary>A copy of it.</summary>
		public MapSpec Copy()
		{
			return Parse(Write(), out List<string> _);
		}

		/// <summary>A number as the game's export writes one (its shortest exact form), or, for a number of four decimals or fewer (each place Mod Studio rounds), those decimals.</summary>
		public static string Number(float value)
		{
			string exact = value.ToString("R", CultureInfo.InvariantCulture);
			if ((float)Math.Round(value, 4) != value)
			{
				return exact;
			}
			string short4 = value.ToString("0.####", CultureInfo.InvariantCulture);
			return float.TryParse(short4, NumberStyles.Float, CultureInfo.InvariantCulture, out float back) && back == value && short4.Length < exact.Length ? short4 : exact;
		}

		private static bool Given(JSONNode value)
		{
			return value != null && !value.IsNull;
		}

		private static string Text(JSONNode value)
		{
			return Given(value) && !string.IsNullOrEmpty(value.Value) ? value.Value : null;
		}
	}
}
