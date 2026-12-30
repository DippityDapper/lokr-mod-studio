using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Abilities;
using Lokr.Studio.Abilities.Advanced;
using Lokr.Studio.Ai;

namespace Lokr.Studio
{
	/// <summary>The advanced view's state of an ability being edited, apart from its look: the ability's JSON (its draft's, AbilityJson), its outline and problems (made again when the draft changes), the part picked, the parts folded, and the changes (each a new JSON given to the editor as a draft: one the sentence can say when the JSON reads back exactly as written, else an advanced one keeping it as written), its Undo the editor's own (AbilityEditor.Undo: one history for the ability, the checks' fixes and the sentence's changes among its steps).</summary>
	public sealed class AdvancedSession
	{
		private AbilityDraft seen;

		private OrderedJson json;

		private List<OutlineNode> outline;

		private List<AdvancedProblem> problems;

		/// <summary>A session over an ability's editor; others finds another ability's JSON by id (its parents in the mod), modifiers lists the modifiers the mod's other abilities define.</summary>
		public AdvancedSession(AbilityEditor editor, Func<string, OrderedJson> others = null, ICollection<string> modifiers = null)
		{
			Editor = editor ?? throw new ArgumentNullException(nameof(editor));
			Others = others;
			ModModifiers = modifiers ?? new List<string>();
			Selected = new OutlineNode { Kind = OutlineKind.Settings, Path = JsonPath.Root }.Key;
		}

		/// <summary>The modifiers a mod's abilities define (in their Modifiers), by id.</summary>
		public static List<string> ModifiersOf(string modRoot)
		{
			List<string> ids = new List<string>();
			foreach ((string id, string file) in AbilityFiles.List(modRoot))
			{
				AbilityDraft draft = AbilityFiles.Load(modRoot, id);
				OrderedJson table = draft == null ? null : AbilityJson.Write(draft)?[AdvancedFormat.ModifiersField];
				ids.AddRange((table?.Members ?? Array.Empty<KeyValuePair<string, OrderedJson>>()).Select(m => m.Key));
			}
			return ids.Distinct().ToList();
		}

		/// <summary>The ability's editor.</summary>
		public AbilityEditor Editor { get; private set; }

		/// <summary>The content the ability is edited in (the game's with the mods folder's mods: the screen's), or null (the content set in use): its mods' C# actions are known, and the pickers list its units, abilities, modifiers and looks.</summary>
		public Func<StudioContent> Content;

		/// <summary>Tells whoever reads the content that the mod's C# changed (these files), so its next read compiles it again (the screen's: AbilityLiveStage.Changed); null: the content is read again at once.</summary>
		public Action<IEnumerable<string>> ScriptsChanged;

		/// <summary>The mod's C# changed (a C# action written, a script saved): the content told (ScriptsChanged, else read again now) and the outline and problems made again on the next ask, with the format of the content as it then is.</summary>
		public void TellScriptsChanged(IEnumerable<string> files)
		{
			if (ScriptsChanged != null)
			{
				ScriptsChanged(files);
			}
			else
			{
				Content?.Invoke()?.Reload(files);
			}
			Reread();
		}

		/// <summary>Makes the outline and problems again on the next ask (the format changed under the same draft: the mod's C# compiled again).</summary>
		public void Reread()
		{
			seen = null;
		}

		/// <summary>Makes a look from the modder's art on the effects screen (its kind, how it is made, the mod's look to change or null for a new one), then calls back with the name used (null: none) once back on the ability screen; null where there's no effects screen to go to.</summary>
		public Action<Lokr.Studio.Effects.LookKind, Lokr.Studio.Effects.LookForm, string, Action<string>> MakeLook;

		/// <summary>The format the ability is read with: the game parser's, with the C# actions and functions the content's mods register (AdvancedFormat.Current with the content in use), and the actions its own mod's C# declares that the content doesn't have, with the parameters their scripts write out (AdvancedFormat.WithDeclared, the mod's C# as last compiled, compiled now when it never was).</summary>
		public AdvancedFormat Format
		{
			get
			{
				AdvancedFormat format;
				using (Content?.Invoke()?.Use())
				{
					format = AdvancedFormat.Current;
				}
				string modRoot = Editor?.ModRoot;
				if (string.IsNullOrEmpty(modRoot))
				{
					return format;
				}
				Lokr.Studio.Scripts.ScriptResult compiled = Lokr.Studio.Scripts.ScriptCompile.Last(modRoot);
				if (compiled == null && !askedScripts)
				{
					askedScripts = true;
					compiled = Lokr.Studio.Scripts.ScriptCompile.Sources(modRoot).Count > 0 ? Lokr.Studio.Scripts.ScriptCompile.Of(modRoot) : null;
				}
				return format.WithDeclared(compiled);
			}
		}

		private bool askedScripts;

		/// <summary>Finds another ability's JSON by id (null: none).</summary>
		public Func<string, OrderedJson> Others { get; }

		/// <summary>The modifiers the mod's other abilities define.</summary>
		public ICollection<string> ModModifiers { get; }

		/// <summary>The key of the part picked (OutlineNode.Key).</summary>
		public string Selected { get; set; }

		/// <summary>The keys of the parts folded in the tree.</summary>
		public HashSet<string> Folded { get; } = new HashSet<string>(StringComparer.Ordinal);

		/// <summary>The value whose new name was refused last (taken or not a name), or null.</summary>
		public string Refused;

		/// <summary>The part of the outline a path is in (the deepest whose path it is within), or the settings.</summary>
		public OutlineNode NodeFor(JsonPath path)
		{
			OutlineNode best = null;
			foreach (OutlineNode node in AbilityOutline.All(Outline).Where(n => n.Kind != OutlineKind.Settings))
			{
				if (path.Within(node.Path) && (best == null || node.Path.Depth > best.Path.Depth))
				{
					best = node;
				}
			}
			return best ?? Outline[0];
		}

		/// <summary>How far down the tree was scrolled, in canvas units from its top (0: the top), kept across a change: an offset, so a part growing under what is seen (a setting Set) moves nothing above it.</summary>
		public float TreeScroll;

		/// <summary>How far down the part's panel was scrolled, in canvas units from its top, kept across a change of the same part.</summary>
		public float DetailScroll;

		/// <summary>The ability's JSON now.</summary>
		public OrderedJson Json
		{
			get
			{
				Refresh();
				return json;
			}
		}

		/// <summary>Its outline now.</summary>
		public List<OutlineNode> Outline
		{
			get
			{
				Refresh();
				return outline;
			}
		}

		/// <summary>Its problems now (the advanced checks with the game's names and modifiers and the mod's), then the game's own checks' at their lines (AbilityEditor.GameAdvancedProblems), then its statuses shown with no words (AbilityEditor.StatusTextProblems).</summary>
		public List<AdvancedProblem> Problems
		{
			get
			{
				Refresh();
				List<AdvancedProblem> game = Editor.GameAdvancedProblems(json);
				List<AdvancedProblem> statuses = Editor.StatusTextProblems(json);
				if (game.Count == 0 && statuses.Count == 0)
				{
					return problems;
				}
				if (!ReferenceEquals(gameFor, game) || !ReferenceEquals(gameOver, problems) || !ReferenceEquals(statusesFor, statuses))
				{
					gameFor = game;
					gameOver = problems;
					statusesFor = statuses;
					withGame = problems.Concat(game).Concat(statuses).ToList();
				}
				return withGame;
			}
		}

		private List<AdvancedProblem> statusesFor;

		private List<AdvancedProblem> gameFor;

		private List<AdvancedProblem> gameOver;

		private List<AdvancedProblem> withGame;

		/// <summary>The part picked, or the settings when it is gone.</summary>
		public OutlineNode Picked => AbilityOutline.All(Outline).FirstOrDefault(n => n.Key == Selected) ?? Outline[0];

		/// <summary>Whether Undo has a change to go back (the editor's: AbilityEditor.CanUndo).</summary>
		public bool CanUndo => Editor.CanUndo;

		/// <summary>Uses another editor (another ability opened): its own history, its settings picked.</summary>
		public void Use(AbilityEditor editor)
		{
			if (ReferenceEquals(editor, Editor))
			{
				return;
			}
			Editor = editor;
			seen = null;
			Folded.Clear();
			Selected = new OutlineNode { Kind = OutlineKind.Settings, Path = JsonPath.Root }.Key;
			TreeScroll = 0f;
			DetailScroll = 0f;
		}

		/// <summary>Picks a part by kind and path.</summary>
		public void Pick(OutlineKind kind, JsonPath path)
		{
			string key = new OutlineNode { Kind = kind, Path = path }.Key;
			if (key != Selected)
			{
				DetailScroll = 0f;
			}
			Selected = key;
		}

		/// <summary>Folds a part of the tree, or unfolds it.</summary>
		public void Fold(string key, bool folded)
		{
			if (folded)
			{
				Folded.Add(key);
			}
			else
			{
				Folded.Remove(key);
			}
		}

		/// <summary>Uses a changed JSON (unchanged: nothing happens), picking a part when given: the draft before it kept for Undo (by the editor, AbilityEditor.Replace); ability.changed is raised (part Advanced).</summary>
		public void Apply(OrderedJson changed, OutlineKind? kind = null, JsonPath select = null)
		{
			if (changed == null)
			{
				return;
			}
			if (kind.HasValue && select != null)
			{
				Pick(kind.Value, select);
			}
			OrderedJson now = Json;
			if (changed.SameAs(now))
			{
				return;
			}
			AbilityDraft draft = DraftOf(Editor.Draft.Id, changed);
			Editor.Replace(draft);
			StudioEvents.Raise("ability.changed", ("part", "Advanced"));
		}

		/// <summary>Goes back one change of the ability, whatever made it (the advanced view, a check's fix, the sentence): AbilityEditor.Undo.</summary>
		public void Undo()
		{
			Editor.Undo();
		}

		/// <summary>A draft of an ability's JSON: one the sentence can say when it writes the JSON back exactly as it is, else an advanced one keeping the JSON as written.</summary>
		public static AbilityDraft DraftOf(string id, OrderedJson json)
		{
			AbilityDraft read = AbilityJson.Read(id, json.Detached());
			if (read.IsAdvanced)
			{
				return read;
			}
			if (AbilityJson.Write(read).SameAs(json))
			{
				return read;
			}
			read.Original = json.Detached();
			read.AdvancedBecause.Add("written");
			return read;
		}

		/// <summary>The draft the sentence can say of an advanced one kept as written (the sentence's own way of writing it), or null when it says nothing of it.</summary>
		public static AbilityDraft SentenceOf(AbilityDraft draft)
		{
			if (draft == null || !draft.IsAdvanced || !draft.AdvancedBecause.Contains("written"))
			{
				return null;
			}
			AbilityDraft read = AbilityJson.Read(draft.Id, draft.Original.Detached());
			return read.IsAdvanced ? null : read;
		}

		/// <summary>Makes the JSON, outline and problems again when the draft changed.</summary>
		private void Refresh()
		{
			if (ReferenceEquals(seen, Editor.Draft))
			{
				return;
			}
			seen = Editor.Draft;
			json = AbilityJson.Write(seen) ?? OrderedJson.Object();
			AdvancedFormat format = Format;
			outline = AbilityOutline.Of(json, format);
			HashSet<string> known = new HashSet<string>(ModModifiers, StringComparer.Ordinal);
			problems = AdvancedChecks.Of(json, known, Others, GameAbilityUsage.Game, format, Editor.Stats);
			problems = Lokr.Studio.Scripts.ScriptChecks.With(problems, json, format, Editor.ModRoot);
		}

		/// <summary>The stat names a unit can have, as the checks read them (the editor's, else the game's, and those the ability itself sets), for the words of a formula (FormulaWords: a stat no unit has said so).</summary>
		public IReadOnlyCollection<string> StatNames
		{
			get
			{
				HashSet<string> names = new HashSet<string>(Editor?.Stats ?? GameStats.Game, StringComparer.Ordinal);
				names.UnionWith(GameStats.Named(json ?? OrderedJson.Object(), false));
				return names;
			}
		}

		private readonly Dictionary<string, string> opened = new Dictionary<string, string>(StringComparer.Ordinal);

		private string openedFor;

		/// <summary>The text a code box at a path held when its part was picked (Undo my changes goes back to it), kept while that part stays picked across the view laying itself out after each change; now is noted the first time.</summary>
		public string OpenedText(JsonPath path, string now)
		{
			if (openedFor != Selected)
			{
				opened.Clear();
				openedFor = Selected;
			}
			string key = (path ?? JsonPath.Root).ToString();
			if (!opened.TryGetValue(key, out string text))
			{
				text = now ?? "";
				opened[key] = text;
			}
			return text;
		}

		/// <summary>The problems at a path (under it, with within).</summary>
		public IEnumerable<AdvancedProblem> At(JsonPath path, bool within = false)
		{
			return AdvancedChecks.At(Problems, path, within);
		}

		/// <summary>Fixes a problem by its one-click change.</summary>
		public void Fix(AdvancedProblem problem)
		{
			if (problem?.Fixed != null)
			{
				Apply(problem.Fixed(Json));
			}
		}

		/// <summary>Sets a value at a path (a field, a parameter).</summary>
		public void Set(JsonPath path, OrderedJson value)
		{
			Apply(AdvancedEdits.Set(Json, path, value));
		}

		/// <summary>Takes a value out at a path.</summary>
		public void Remove(JsonPath path)
		{
			Apply(AdvancedEdits.Remove(Json, path));
		}

		/// <summary>Adds an action to a list at a place (past the end: last), with its needed parameters filled (who: the iterator around it, else %TARGET), and picks it.</summary>
		public void AddAction(JsonPath list, int index, string action)
		{
			ActionSpec spec = Format.Action(action);
			if (spec == null)
			{
				return;
			}
			OrderedJson now = Json;
			OrderedJson at = list.In(now);
			int place = Math.Max(0, Math.Min(index, at != null && at.IsArray ? at.Items.Count : 0));
			OrderedJson item = ActionMaker.New(spec, TargetAround(list));
			Apply(AdvancedEdits.Insert(now, list, place, item), OutlineKind.Action, list.Index(place).Key(spec.Name));
		}

		/// <summary>Who a new action in a list is on: the iterator of the nearest For each around it, else %TARGET.</summary>
		public string TargetAround(JsonPath list)
		{
			OrderedJson ability = Json;
			for (JsonPath at = list; at.Depth > 0; at = at.Parent)
			{
				if (at.Last is string name && at.Parent.Last is int && (name == "ActOnTargets" || name == "EachInList"))
				{
					string iterator = AdvancedScope.Named(at.In(ability)?["IteratorName"]?.Text ?? (name == "ActOnTargets" ? "#TARGET" : null));
					return iterator != null ? "%" + iterator : null;
				}
			}
			return null;
		}

		/// <summary>Moves an action up (-1) or down (+1) in its list, keeping it picked.</summary>
		public void Move(JsonPath action, int by)
		{
			JsonPath item = AdvancedEdits.ItemOf(action);
			int to = item.LastIndex + by;
			Apply(AdvancedEdits.Move(Json, item, to), OutlineKind.Action, item.Sibling(to).Key(action.LastKey));
		}

		/// <summary>Moves an action into a list at a place (counted in the list as it is before the move), keeping it picked: dragged in the tree within its list or into another (an event's, an "if"'s, a "for each"'s); false when it stays where it is or can't go there (its own list inside it).</summary>
		public bool MoveTo(JsonPath action, JsonPath list, int index)
		{
			JsonPath item = AdvancedEdits.ItemOf(action);
			(OrderedJson changed, JsonPath at) = AdvancedEdits.MoveTo(Json, item, list, index);
			if (at == null)
			{
				return false;
			}
			Apply(changed, OutlineKind.Action, action.Last is string name ? at.Key(name) : at);
			return true;
		}

		/// <summary>Moves one of the ability's own modifiers to another place among them (counted as they are before the move), keeping it picked; false when it stays where it is.</summary>
		public bool MoveModifier(string id, int index)
		{
			JsonPath path = JsonPath.Root.Key(AdvancedFormat.ModifiersField).Key(id);
			OrderedJson changed = AdvancedEdits.MoveMember(Json, path, index);
			if (ReferenceEquals(changed, Json))
			{
				return false;
			}
			Apply(changed, OutlineKind.Modifier, path);
			return true;
		}

		/// <summary>Copies an action (its item in its list, as the file writes it) to the clipboard (AdvancedClipboard), to paste into another list or another ability.</summary>
		public void Copy(JsonPath action)
		{
			AdvancedClipboard.Copy(AdvancedEdits.ItemOf(action).In(Json));
		}

		/// <summary>Whether the clipboard holds an action to paste.</summary>
		public bool CanPaste => AdvancedClipboard.Actions(Format).Count > 0;

		/// <summary>Pastes the clipboard's actions into a list at a place (past the end: last), in their order, picking the first; false when it holds none.</summary>
		public bool Paste(JsonPath list, int index)
		{
			List<OrderedJson> items = AdvancedClipboard.Actions(Format);
			if (items.Count == 0)
			{
				return false;
			}
			OrderedJson now = Json;
			OrderedJson at = list.In(now);
			int place = Math.Max(0, Math.Min(index, at != null && at.IsArray ? at.Items.Count : 0));
			OrderedJson changed = now;
			for (int i = 0; i < items.Count; i++)
			{
				changed = AdvancedEdits.Insert(changed, list, place + i, items[i]);
			}
			Apply(changed, OutlineKind.Action, list.Index(place).Key(items[0].Members[0].Key));
			return true;
		}

		/// <summary>Copies an action after itself and picks the copy.</summary>
		public void Duplicate(JsonPath action)
		{
			JsonPath item = AdvancedEdits.ItemOf(action);
			Apply(AdvancedEdits.Duplicate(Json, item), OutlineKind.Action, item.Sibling(item.LastIndex + 1).Key(action.LastKey));
		}

		/// <summary>Deletes an action (or an unreadable item), picking what held it.</summary>
		public void Delete(JsonPath action)
		{
			JsonPath item = AdvancedEdits.ItemOf(action);
			OutlineNode holder = AbilityOutline.All(Outline).FirstOrDefault(n => n.AddsTo != null && n.AddsTo.Equals(item.Parent));
			Apply(AdvancedEdits.Remove(Json, item), holder?.Kind ?? OutlineKind.Settings, holder?.Path ?? JsonPath.Root);
		}

		/// <summary>Switches an action off (kept, not run) or on again, keeping it picked.</summary>
		public void Switch(JsonPath action, bool on)
		{
			(OrderedJson changed, JsonPath path) = AdvancedEdits.Switch(Json, action, on);
			Apply(changed, OutlineKind.Action, path);
		}

		/// <summary>Adds an event to the ability (owner Root) or a modifier, and picks it.</summary>
		public void AddEvent(JsonPath owner, string name)
		{
			Apply(AdvancedEdits.AddEvent(Json, owner, name), OutlineKind.Event, owner.Key(name));
		}

		/// <summary>Takes an event out (with its actions), picking its owner.</summary>
		public void RemoveEvent(JsonPath path)
		{
			bool modifier = path.Depth > 1;
			Apply(AdvancedEdits.Remove(Json, path), modifier ? OutlineKind.Modifier : OutlineKind.Settings, modifier ? path.Parent : JsonPath.Root);
		}

		/// <summary>Adds a modifier of the ability's own and picks it.</summary>
		public void AddModifier()
		{
			string id = ActionMaker.ModifierId(Json, Editor.Draft.Id, ModModifiers);
			Apply(AdvancedEdits.AddModifier(Json, id, ActionMaker.Modifier()), OutlineKind.Modifier, JsonPath.Root.Key(AdvancedFormat.ModifiersField).Key(id));
		}

		/// <summary>Renames a modifier and the actions naming it; false when the name is taken or empty.</summary>
		public bool RenameModifier(string id, string newId)
		{
			string trimmed = (newId ?? "").Trim();
			if (trimmed.Length == 0 || trimmed == id || Json[AdvancedFormat.ModifiersField]?[trimmed] != null)
			{
				return false;
			}
			Apply(AdvancedEdits.RenameModifier(Json, id, trimmed), OutlineKind.Modifier, JsonPath.Root.Key(AdvancedFormat.ModifiersField).Key(trimmed));
			return true;
		}

		/// <summary>Deletes a modifier, picking the modifiers' list.</summary>
		public void DeleteModifier(string id)
		{
			Apply(AdvancedEdits.Remove(Json, JsonPath.Root.Key(AdvancedFormat.ModifiersField).Key(id)), OutlineKind.Modifiers, JsonPath.Root.Key(AdvancedFormat.ModifiersField));
		}

		/// <summary>+ Add a named brain: a brain of the ability's own (AIBrain&lt;name&gt;, the name asked for or the next free Custom), starting as AiNamed.Starting, after its AI and its other brains, picked; returns its name (null: the name can't be one or is taken).</summary>
		public string AddBrain(string name = null)
		{
			OrderedJson ability = Json;
			string made = name == null ? AiNamed.NewName(ability) : AiNamed.NameFrom(name);
			if (!AiNamed.IsName(made) || AiNamed.Has(ability, made))
			{
				return null;
			}
			Apply(AiNamed.Added(ability, made, AiNamed.Starting()), OutlineKind.Ai, JsonPath.Root.Key(AiNamed.Field(made)));
			return made;
		}

		/// <summary>Renames a named brain and every BrainId naming it, picking it; false when the new name can't be one or is taken.</summary>
		public bool RenameBrain(string name, string typed)
		{
			string made = AiNamed.NameFrom(typed);
			OrderedJson ability = Json;
			if (made == name || !AiNamed.IsName(made) || AiNamed.Has(ability, made) || !AiNamed.Has(ability, name))
			{
				return false;
			}
			Apply(AiNamed.Renamed(ability, name, made), OutlineKind.Ai, JsonPath.Root.Key(AiNamed.Field(made)));
			return true;
		}

		/// <summary>Takes a named brain out, picking the settings.</summary>
		public void DeleteBrain(string name)
		{
			Apply(AiNamed.Without(Json, name), OutlineKind.Settings, JsonPath.Root);
		}

		/// <summary>The actions of the ability giving a modifier (ApplyModifier naming it): where each is and its Duration's text.</summary>
		public List<(JsonPath path, string duration)> GivingActions(string id)
		{
			Givers givers = new Givers(id);
			AdvancedWalk.Walk(Json, givers, Format);
			return givers.Found;
		}

		/// <summary>The names a formula at a path can read (the path of an action's parameter, or of a field): the ability's values, the names the actions around it make (and values passed to its projectile or modifiers), and the game's own names for its event.</summary>
		public (List<string> values, List<string> around, List<string> game) NamesAt(JsonPath path)
		{
			OrderedJson ability = Json;
			List<string> values = AdvancedValues.All(ability).Select(v => v.name).Distinct().ToList();
			Finder finder = new Finder(path);
			AdvancedWalk.Walk(ability, finder, Format);
			WalkScope scope = finder.Scope ?? new WalkScope { Event = EventOf(path), Modifier = ModifierOf(path), InProjectile = AdvancedWalk.ProjectileEvents.Contains(EventOf(path) ?? "") };
			HashSet<string> around = new HashSet<string>(scope.Names, StringComparer.Ordinal);
			if (scope.InProjectile)
			{
				around.UnionWith(AdvancedScope.ToProjectile(ability));
			}
			if (scope.Modifier != null)
			{
				around.UnionWith(AdvancedScope.ToModifiers(ability));
			}
			around.UnionWith(AdvancedScope.AbilityWide(ability).Where(n => !values.Contains(n) && !AdvancedScope.FromFields.Contains(n)));
			List<string> game = AdvancedScope.Always.Concat(scope.Event != null ? GameAbilityUsage.Game.ContextNames(scope.EventKey).OrderBy(n => n, StringComparer.Ordinal) : Enumerable.Empty<string>()).Where(n => !around.Contains(n) && !values.Contains(n)).Distinct().ToList();
			return (values, around.OrderBy(n => n, StringComparer.Ordinal).ToList(), game);
		}

		/// <summary>The event a path is in (its first step that is one, or a modifier's), or null.</summary>
		public static string EventOf(JsonPath path)
		{
			if (path.Depth > 0 && path.Steps[0] is string first && AdvancedFormat.IsEventName(first))
			{
				return AdvancedWalk.Plain(first);
			}
			if (path.Depth > 2 && Equals(path.Steps[0], AdvancedFormat.ModifiersField) && path.Steps[2] is string inner && AdvancedFormat.IsEventName(inner))
			{
				return AdvancedWalk.Plain(inner);
			}
			return null;
		}

		/// <summary>The modifier a path is in, or null.</summary>
		public static string ModifierOf(JsonPath path)
		{
			return path.Depth > 1 && Equals(path.Steps[0], AdvancedFormat.ModifiersField) ? path.Steps[1] as string : null;
		}

		/// <summary>Finds the scope inside the action a parameter path is of.</summary>
		private sealed class Finder : IAbilityVisitor
		{
			private readonly JsonPath target;

			public WalkScope Scope;

			public Finder(JsonPath target)
			{
				this.target = target;
			}

			public void Action(JsonPath path, string name, ActionSpec spec, OrderedJson parameters, WalkScope scope)
			{
				if (target.Within(path) && parameters.IsObject && (Scope == null || path.Depth >= ScopeDepth))
				{
					Scope = scope.With(AdvancedScope.Made(AdvancedWalk.Plain(name), parameters));
					ScopeDepth = path.Depth;
				}
			}

			private int ScopeDepth;

			public void Expression(JsonPath path, string text, ParamSpec spec, string action, WalkScope scope)
			{
			}
		}

		/// <summary>Finds the actions giving one modifier.</summary>
		private sealed class Givers : IAbilityVisitor
		{
			private readonly string id;

			public readonly List<(JsonPath, string)> Found = new List<(JsonPath, string)>();

			public Givers(string id)
			{
				this.id = id;
			}

			public void Action(JsonPath path, string name, ActionSpec spec, OrderedJson parameters, WalkScope scope)
			{
				if (name == "ApplyModifier" && parameters.IsObject && parameters["ModifierName"]?.Text?.Trim() == id)
				{
					Found.Add((path, parameters["Duration"] != null ? AdvancedValues.Text(parameters["Duration"]) : null));
				}
			}

			public void Expression(JsonPath path, string text, ParamSpec spec, string action, WalkScope scope)
			{
			}
		}
	}
}
