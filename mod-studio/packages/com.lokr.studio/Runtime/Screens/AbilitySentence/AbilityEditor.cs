using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Lokr.Studio.Abilities;
using Lokr.Studio.Ai;
using Lokr.Studio.Art;
using Lokr.Studio.Effects;

namespace Lokr.Studio
{
	/// <summary>The screen's own parts of an ability beyond the module's sentence: its cooldown, its cost, the animation its user plays and its look (the projectile a shot throws, the effect on its user as it casts, the effect on each unit it hits or helps).</summary>
	public enum ExtraField
	{
		Cooldown,
		Cost,
		Animation,
		Projectile,
		CastEffect,
		HitEffect,
		Sounds
	}

	/// <summary>A clickable part of the screen's own lines (cooldown, cost, animation): its field, its text and its choices, the current one marked.</summary>
	public sealed class ExtraSlot
	{
		/// <summary>A slot of the screen's own lines.</summary>
		public ExtraSlot(ExtraField field, string text, object value, IReadOnlyList<SlotChoice> choices)
		{
			Field = field;
			Text = text;
			Value = value;
			Choices = choices ?? Array.Empty<SlotChoice>();
		}

		/// <summary>The field it shows.</summary>
		public ExtraField Field { get; }

		/// <summary>Its text in the line.</summary>
		public string Text { get; }

		/// <summary>Its value (an int, or an animation's game name).</summary>
		public object Value { get; }

		/// <summary>The values it can take.</summary>
		public IReadOnlyList<SlotChoice> Choices { get; }
	}

	/// <summary>A piece of one of the screen's lines: literal text, a slot of the module's sentence, or a slot of the screen's own lines; its key (the slot's field, clause and place) tells a changed slot from one that stayed.</summary>
	public sealed class LinePart
	{
		/// <summary>Its text.</summary>
		public string Text;

		/// <summary>Its slot of the module's sentence, or null.</summary>
		public SentenceSlot Slot;

		/// <summary>Its slot of the screen's own lines, or null.</summary>
		public ExtraSlot Extra;

		/// <summary>Which slot it is, the same across changes (null for literal text).</summary>
		public string Key;

		/// <summary>Whether it is a slot that can be changed.</summary>
		public bool Editable => Slot != null ? Slot.Editable : Extra != null && Extra.Choices.Count > 0;
	}

	/// <summary>A problem the screen shows, in words, with the fix one click makes (null: none), whether it stops the ability working, and whether its fix is picking an icon.</summary>
	public sealed class ScreenProblem
	{
		/// <summary>The problem as a sentence.</summary>
		public string Text;

		/// <summary>The fix's button text, or null.</summary>
		public string Fix;

		/// <summary>The draft fixed, or null when the fix isn't a change of the draft.</summary>
		public Func<AbilityDraft, AbilityDraft> Fixed;

		/// <summary>Whether it stops the ability working as meant.</summary>
		public bool Error;

		/// <summary>Whether its fix is picking an icon.</summary>
		public bool PicksIcon;

		/// <summary>Whether its fix is giving the ability to a character (Give it to…: no unit has it yet).</summary>
		public bool GivesTo;

		/// <summary>The sounds or words problem it words, whose fix opens their panel (null for the others).</summary>
		public PanelProblem Panel;

		/// <summary>The warning about the caster's body it words (BodyNeedChecks: an animation played by a stand-in, a point or a moment the body lacks), or null.</summary>
		public Lokr.Studio.Characters.CharacterProblem Body;

		/// <summary>Its fix when it is something the screen does rather than a change of the draft (on the caster's workbench), or null.</summary>
		public Action Run;

		/// <summary>Its other fixes beside Fix, each with its words and what it changes (Fixed) or does (Run).</summary>
		public List<ScreenProblem> Also = new List<ScreenProblem>();
	}

	/// <summary>The ability sentence screen's state, apart from its look: the ability being made (a draft of the module's, kept whole: every change makes a new one through the module's Apply), its name in the language in use, the caster it is tried by, its lines as parts (the module's sentence, then the screen's cooldown, cost and look lines), its problems with their fixes (the module's checks, an aim out of reach, a cost over the caster's action points), its player-facing card and saving into its mod. Changed is raised after every change.</summary>
	public sealed partial class AbilityEditor
	{
		/// <summary>The most turns a cooldown is set to here.</summary>
		public const int MostCooldown = 6;

		/// <summary>The most action points a cost is set to here.</summary>
		public const int MostCost = 4;

		private static readonly string[] Looks = { "Attack", "SpecialAttack", "SpellCastA", "SpellCastB", "SpellCastC", "SpellCastD" };

		/// <summary>The reactions the game's unit views play by themselves: a hit taken, a death, a dodge, a line said, an appearance (ModFlipbooks.Reactions but the ones the game's abilities name: TeleportIn, TeleportOut, Enraged).</summary>
		private static readonly HashSet<string> GameReactions = new HashSet<string>(StringComparer.Ordinal) { "TakeDamage", "Death", "Death02", "Dodge", "Speak", "Spawn" };

		/// <summary>Whether the game plays an animation for a cast (an ability's AnimationID, as its own abilities name Attack, SpecialAttack, the SpellCasts or a body's own move such as ChainLighting): not one its unit views play by themselves (a loop: Stand, Walk, Victory, the portraits, ModFlipbooks.Looping; a reaction: GameReactions; a view's own name for one of those, ModFlipbooks.StandsFor), nor an angle of Attack or SpecialAttack (Attack45), which a view picks by itself for where its target is.</summary>
		public static bool ForACast(string animation)
		{
			if (string.IsNullOrEmpty(animation))
			{
				return false;
			}
			string main = Ironhide.Legends.Model.Content.ModFlipbooks.StandsFor.TryGetValue(animation, out string standsFor) ? standsFor : animation;
			if (Ironhide.Legends.Model.Content.ModFlipbooks.Looping.Contains(main) || GameReactions.Contains(main))
			{
				return false;
			}
			return !System.Text.RegularExpressions.Regex.IsMatch(animation, "^(Attack|SpecialAttack)[0-9]+$");
		}

		/// <summary>Whether a typed animation name is one the game reads as AnimationID (a letter, then letters, digits and _), else why not in words.</summary>
		public static string AnimationProblem(string name)
		{
			string typed = (name ?? "").Trim();
			if (typed.Length == 0)
			{
				return StudioText.Sentence(StudioText.Get("ability_screen.animation.own_empty"));
			}
			if (typed.Length > 64 || !System.Text.RegularExpressions.Regex.IsMatch(typed, "^[A-Za-z][A-Za-z0-9_]*$"))
			{
				return StudioText.Sentence(StudioText.Get("ability_screen.animation.own_bad", ("name", typed)));
			}
			return null;
		}

		/// <summary>Sets the animation its user plays to a name of one's own (any of the body's, or one its art will have); null when taken, else why not.</summary>
		public string SetAnimation(string name)
		{
			string problem = AnimationProblem(name);
			if (problem != null)
			{
				return problem;
			}
			ReadOnly();
			AbilityDraft copy = Draft.Clone();
			copy.Animation = name.Trim();
			Change(copy);
			StudioEvents.Raise("ability.changed", ("part", ExtraField.Animation));
			return null;
		}

		/// <summary>Sets a sized status's strength in a clause (0 the main effect).</summary>
		public void SetSize(int clause, int size)
		{
			ReadOnly();
			Change(AbilitySentence.WithSize(Draft, clause, size));
			StudioEvents.Raise("ability.changed", ("part", SlotField.Status));
		}

		private readonly Func<string, bool> gameHas;

		/// <summary>An editor of a draft in a mod, tried by a caster; gameHas says whether the game has an ability of an id (so a new one's id doesn't take it).</summary>
		public AbilityEditor(string modRoot, AbilityDraft draft, string name, AbilityCaster caster, bool isNew, Func<string, bool> gameHas = null)
		{
			ModRoot = modRoot;
			Draft = draft ?? throw new ArgumentNullException(nameof(draft));
			Name = name ?? "";
			Caster = caster ?? new AbilityCaster { UnitId = AbilityCaster.Gerald, Name = AbilityCaster.Gerald };
			IsNew = isNew;
			this.gameHas = gameHas ?? (id => false);
			MarkSaved();
		}

		/// <summary>The mod's folder.</summary>
		public string ModRoot { get; }

		/// <summary>The ability as it is now.</summary>
		public AbilityDraft Draft { get; private set; }

		/// <summary>Its name in the language in use.</summary>
		public string Name { get; private set; }

		/// <summary>Who tries it.</summary>
		public AbilityCaster Caster { get; set; }

		/// <summary>Whether it is new: not in the mod's files until saved.</summary>
		public bool IsNew { get; private set; }

		/// <summary>Whether it changed since it was read, made or saved.</summary>
		public bool Dirty { get; private set; }

		/// <summary>The stat names a unit can have, for its checks (the game's, the loaded mods' units' and those the mod's abilities set: GameStats); null: the game's own.</summary>
		public IReadOnlyCollection<string> Stats { get; set; }

		/// <summary>Raised after every change.</summary>
		public event Action Changed;

		/// <summary>Whether it is beyond the sentence (read-only, written back untouched).</summary>
		public bool Advanced => Draft.IsAdvanced;

		/// <summary>A new ability of a kind in a mod, named in the language in use, its id made from the name (not one of the mod's or the game's), with the AI its kind wants (AiPresets.For), which follows what it does until its AI is set by hand (Following); a shot plays its caster's throw or cast (AbilityAnimations.ForShot, its own ranged attack's found in the content when given), a strike or push its Attack.</summary>
		public static AbilityEditor New(string modRoot, AbilityKind kind, string name, AbilityCaster caster, Func<string, bool> gameHas = null, StudioContent content = null)
		{
			HashSet<string> mods = new HashSet<string>(AbilityFiles.List(modRoot).Select(f => f.id).Concat(OtherMods.AbilityIds(modRoot)));
			Func<string, bool> taken = id => mods.Contains(id) || (gameHas?.Invoke(id) ?? false);
			AbilityDraft draft = AbilityDraft.New(kind, AbilityFiles.IdFrom(name, taken));
			draft.Animation = kind == AbilityKind.Shoot ? AbilityAnimations.ForShot(content, caster?.UnitId, caster?.Animations) : kind == AbilityKind.Strike || kind == AbilityKind.Push ? AbilityAnimations.Attack : draft.Animation;
			AiBrain usual = AiPresets.Make(AiPresets.For(draft), AiAbility.ModifierOf(draft));
			if (kind == AbilityKind.Passive)
			{
				return new AbilityEditor(modRoot, draft, name, caster, true, gameHas) { startingAi = usual, aiParked = true };
			}
			return new AbilityEditor(modRoot, AiAbility.With(draft, usual), name, caster, true, gameHas) { startingAi = usual };
		}

		private AiBrain startingAi;

		/// <summary>Whether its AI preset is set aside while it is always on (a trait is never used, so it has none), to come back when it is another kind again.</summary>
		private bool aiParked;

		/// <summary>A changed draft whose AI follows what it does while that AI is still the preset it started with (none set by hand): the preset its kind and aim want now, so an ability that comes to be aimed at a hex never keeps one looking at its target; once its AI is set by hand it is left alone.</summary>
		private AbilityDraft Following(AbilityDraft draft)
		{
			if (startingAi == null || draft.IsAdvanced)
			{
				return draft;
			}
			if (draft.Kind == AbilityKind.Passive)
			{
				aiParked = true;
				return AiAbility.Of(draft) == null ? draft : AiAbility.With(draft, null);
			}
			AiBrain now = AiAbility.Of(draft);
			if (aiParked && now == null)
			{
				aiParked = false;
				startingAi = AiPresets.Make(AiPresets.For(draft), AiAbility.ModifierOf(draft));
				return AiAbility.With(draft, startingAi);
			}
			aiParked = false;
			if (now == null || !now.SameAs(startingAi))
			{
				startingAi = null;
				return draft;
			}
			AiBrain wanted = AiPresets.Make(AiPresets.For(draft), AiAbility.ModifierOf(draft));
			if (wanted.SameAs(startingAi))
			{
				return draft;
			}
			startingAi = wanted;
			return AiAbility.With(draft, wanted);
		}

		/// <summary>An ability of the mod read from its files (its name from the mod's text in the language in use, else English, else the id), or null when the mod has none of that id; changed (to save) when reading it renamed a value an older program named badly (AbilityDraft.NamesMadeSafe).</summary>
		public static AbilityEditor Open(string modRoot, string id, AbilityCaster caster, Func<string, bool> gameHas = null)
		{
			AbilityDraft draft = AbilityFiles.Load(modRoot, id);
			if (draft == null)
			{
				return null;
			}
			string name = AbilityFiles.Text(modRoot, draft.NameKey, ProgramLanguage) ?? AbilityFiles.Text(modRoot, draft.NameKey, StudioText.English) ?? (draft.GameFile != null ? ContentCharacterSource.Game.Text(draft.NameKey, StudioText.English) : null) ?? id;
			return new AbilityEditor(modRoot, draft, name, caster, false, gameHas) { Dirty = draft.NamesMadeSafe, otherChanges = draft.NamesMadeSafe };
		}

		/// <summary>The module's sentence of the ability, as parts.</summary>
		public List<LinePart> Sentence()
		{
			AbilitySentence sentence = AbilitySentence.Of(Draft, Caster.Name, Caster.Damage);
			Dictionary<string, int> seen = new Dictionary<string, int>();
			return sentence.Parts.Select(p => new LinePart { Text = OwnStatusName(p) ?? p.Text, Slot = p.Slot, Key = p.Slot == null ? null : Key("s:" + p.Slot.Field + ":" + p.Slot.Clause, seen) }).ToList();
		}

		/// <summary>The line of its cooldown and cost ("Ready again after 3 turns. Costs 1 action point."), from the language's template.</summary>
		public List<LinePart> Timing()
		{
			if (Draft.Kind == AbilityKind.Passive)
			{
				return new List<LinePart>();
			}
			string template = StudioText.Get("ability_screen.line.timing", ("cooldown", "{cooldown}"), ("cost", "{cost}"));
			return Line(template, name =>
			{
				if (name == "cooldown")
				{
					return new ExtraSlot(ExtraField.Cooldown, CooldownWords(Draft.Cooldown), Draft.Cooldown, WithCurrent(Enumerable.Range(0, MostCooldown + 1), Draft.Cooldown).Select(n => new SlotChoice(n, CooldownWords(n), n == Draft.Cooldown)).ToList());
				}
				if (name == "cost")
				{
					List<SlotChoice> costs = WithCurrent(Enumerable.Range(1, MostCost), Draft.ApCost).Where(n => n != AbilityDraft.UsersOwn).Select(n => new SlotChoice(n, CostWords(n), n == Draft.ApCost)).ToList();
					costs.Insert(0, new SlotChoice(AbilityDraft.UsersOwn, CostWords(AbilityDraft.UsersOwn), Draft.ApCost == AbilityDraft.UsersOwn));
					return new ExtraSlot(ExtraField.Cost, CostWords(Draft.ApCost), Draft.ApCost, costs);
				}
				return null;
			});
		}

		/// <summary>Whole numbers in order with the one now among them (a typed one put in its place, so a stepper moves on from it).</summary>
		private static List<int> WithCurrent(IEnumerable<int> values, int current)
		{
			List<int> all = values.ToList();
			if (!all.Contains(current))
			{
				all.Add(current);
			}
			all.Sort();
			return all;
		}

		/// <summary>The lines of how it looks ("As it does this, Gerald plays Cast. It throws Spark bolt. It shows no effect on Gerald and Splash on each unit it hits."): its animation's choices those the caster's body plays that the game plays for a cast (ForACast; all a body may have before the stage drew it; any other of the body's typed as a name of one's own); the projectile for a shot; the cast effect, and the hit effect when something of it hits or heals (the game shows it with a hit or a heal only). A look's chip opens the screen's look picker (its choices: the one now, and none).</summary>
		public List<LinePart> Look()
		{
			if (Draft.Kind == AbilityKind.Passive)
			{
				return new List<LinePart>();
			}
			string template = StudioText.Get("ability_screen.line.look", ("caster", "{caster}"), ("animation", "{animation}"));
			string animation = string.IsNullOrEmpty(Draft.Animation) ? "Attack" : Draft.Animation;
			List<string> offered = Looks.Where(a => Caster.Animations == null || Caster.Animations.Contains(a)).ToList();
			if (Caster.Animations != null)
			{
				offered.AddRange(Caster.Animations.Where(a => !offered.Contains(a) && ForACast(a)).OrderBy(a => a, StringComparer.OrdinalIgnoreCase));
			}
			if (!offered.Contains(animation))
			{
				offered.Insert(0, animation);
			}
			Dictionary<string, string> artists = ArtistNames();
			List<LinePart> lines = Line(template, name => name == "animation" ? new ExtraSlot(ExtraField.Animation, ArtWords.AnimationOf(animation, artists), animation, offered.Select(a => new SlotChoice(a, ArtWords.AnimationOf(a, artists), a == animation)).ToList()) : null);
			if (Draft.Kind == AbilityKind.Shoot)
			{
				lines.Add(new LinePart { Text = " " });
				lines.AddRange(Line(StudioText.Get("ability_screen.line.projectile", ("projectile", "{projectile}")), name => name == "projectile" ? LookSlot(ExtraField.Projectile, Draft.Projectile) : null));
				lines.AddRange(ShotOf(Draft.Projectile));
			}
			bool hits = ShowsHitEffect(Draft);
			string effects = hits ? (Helps(Draft) ? StudioText.Get("ability_screen.line.effects_help", ("cast_effect", "{cast_effect}"), ("caster", "{caster}"), ("hit_effect", "{hit_effect}")) : StudioText.Get("ability_screen.line.effects", ("cast_effect", "{cast_effect}"), ("caster", "{caster}"), ("hit_effect", "{hit_effect}"))) : StudioText.Get("ability_screen.line.cast_effect", ("cast_effect", "{cast_effect}"), ("caster", "{caster}"));
			lines.Add(new LinePart { Text = " " });
			lines.AddRange(Line(effects, name => name == "cast_effect" ? LookSlot(ExtraField.CastEffect, Draft.CastEffect) : name == "hit_effect" ? LookSlot(ExtraField.HitEffect, Draft.HitEffect) : null));
			lines.AddRange(StagesOf(Draft.CastEffect));
			lines.Add(new LinePart { Text = " " });
			lines.AddRange(Line(StudioText.Get("ability_screen.line.sounds", ("sounds", "{sounds}")), name => name == "sounds" ? SoundsSlot() : null));
			return lines;
		}

		/// <summary>What the look line says of a mod's projectile that is more than frames (F6): a ray from the caster's cast point to the target, a lightning, a particle effect alone ("Beam is a ray of your art from Gerald's cast point to the target."), nothing for one of frames or the game's.</summary>
		private List<LinePart> ShotOf(string projectile)
		{
			List<LinePart> parts = new List<LinePart>();
			LookDraft look = string.IsNullOrEmpty(projectile) || string.IsNullOrEmpty(ModRoot) ? null : LookFiles.Load(ModRoot, projectile);
			if (look == null || look.Kind != LookKind.Projectile || look.Shot == ShotKind.Frames)
			{
				return parts;
			}
			string shown = LookFiles.Shown(ModRoot, projectile);
			string said = look.Shot == ShotKind.Ray ? StudioText.Get("ability_screen.line.ray", ("projectile", shown), ("caster", Caster.Name)) : look.Shot == ShotKind.Lightning ? StudioText.Get("ability_screen.line.lightning", ("projectile", shown), ("caster", Caster.Name)) : StudioText.Get("ability_screen.line.particles", ("projectile", shown), ("particles", LookFiles.Shown(ModRoot, look.Particles[0])));
			parts.Add(new LinePart { Text = " " + said });
			return parts;
		}

		/// <summary>What the look line says of a mod's cast effect in stages and its shake ("Arcane glow comes in stages: charge on its hand until it strikes, then release until Gerald finishes."), nothing for any other effect.</summary>
		private List<LinePart> StagesOf(string effect)
		{
			List<LinePart> parts = new List<LinePart>();
			LookDraft look = string.IsNullOrEmpty(effect) || string.IsNullOrEmpty(ModRoot) ? null : LookFiles.Load(ModRoot, effect);
			if (look == null || look.Kind != LookKind.Effect)
			{
				return parts;
			}
			string shown = LookFiles.Shown(ModRoot, effect);
			if (look.Staged)
			{
				parts.Add(new LinePart { Text = " " + StudioText.Get("ability_screen.line.stages", ("effect", shown), ("stages", LookStages.Line(look.Stages, Caster.Name, EffectsScreen.ShortPointWords))) });
			}
			if (look.Shake != null || look.Stages.Any(st => st.Shake != null))
			{
				parts.Add(new LinePart { Text = " " + StudioText.Get("ability_screen.line.shakes", ("effect", shown)) });
			}
			return parts;
		}

		/// <summary>The artist's name of each animation the caster's own art plays as, by the game's name (FlipbookChoices.ArtistNamesOf its flipbook in the mod), empty for a body not of its own art in the mod.</summary>
		private Dictionary<string, string> ArtistNames()
		{
			return FlipbookChoices.ArtistNamesOf(ModRoot, Caster.Rig);
		}

		/// <summary>The look line's sound chip: its sounds as it is used and as it strikes, each by its name as words (SoundWords; or "no sound"), opening the Sounds panel.</summary>
		private ExtraSlot SoundsSlot()
		{
			List<string> named = new[] { Draft.UseSound, Draft.HitSound }.Where(s => !string.IsNullOrEmpty(s)).Distinct().Select(SoundWords).ToList();
			string shown = named.Count == 0 ? StudioText.Get("ability_screen.look.no_sound") : StudioText.List(named);
			return new ExtraSlot(ExtraField.Sounds, shown, null, new List<SlotChoice> { new SlotChoice(null, shown, true) });
		}

		/// <summary>Whether the game shows an ability's hit effect: it has damage or healing (a hit's EffectName, a heal's AttachEffect).</summary>
		public static bool ShowsHitEffect(AbilityDraft draft)
		{
			return draft.Effects.Any(e => e.What == EffectKind.Damage || e.What == EffectKind.Heal);
		}

		/// <summary>Whether an ability helps those it reaches (heals, or is used on allies or its user), so its look line says "helps" rather than "hits".</summary>
		private static bool Helps(AbilityDraft draft)
		{
			return draft.Kind == AbilityKind.Heal || draft.Target == AbilityTarget.OneAlly || draft.Target == AbilityTarget.EveryAlly || draft.Target == AbilityTarget.Itself;
		}

		/// <summary>A look's chip: its name as the mod's modder gave it, else in words (LookFiles.Shown), or "no effect"; its choices the one now and none.</summary>
		private ExtraSlot LookSlot(ExtraField field, string name)
		{
			string shown = string.IsNullOrEmpty(name) ? StudioText.Get("ability_screen.look.none") : LookFiles.Shown(ModRoot, name);
			List<SlotChoice> choices = new List<SlotChoice> { new SlotChoice(name, shown, true) };
			if (!string.IsNullOrEmpty(name) && field != ExtraField.Projectile)
			{
				choices.Add(new SlotChoice(null, StudioText.Get("ability_screen.look.none"), false));
			}
			return new ExtraSlot(field, shown, name, choices);
		}

		/// <summary>Whether a look field is one of the look's (a projectile or an effect), which the screen's look picker sets.</summary>
		public static bool IsLook(ExtraField field)
		{
			return field == ExtraField.Projectile || field == ExtraField.CastEffect || field == ExtraField.HitEffect;
		}

		/// <summary>Sets one of its look's fields to a look's name (the game's or a mod's; null or empty: none; a shot always throws one, the simple arrow when none is given).</summary>
		public void SetLook(ExtraField field, string name)
		{
			ReadOnly();
			AbilityDraft copy = Draft.Clone();
			string value = string.IsNullOrEmpty(name) ? null : name;
			switch (field)
			{
				case ExtraField.Projectile:
					copy.Projectile = value;
					break;
				case ExtraField.CastEffect:
					copy.CastEffect = value;
					break;
				case ExtraField.HitEffect:
					copy.HitEffect = value;
					break;
				default:
					throw new ArgumentException("not a look field: " + field);
			}
			copy.Fix();
			Change(copy);
		}

		/// <summary>Says whether the game or a mod has a look of a kind and name (set by the screen from its content; null: not checked).</summary>
		public Func<LookKind, string, bool> LookExists { get; set; }

		/// <summary>A template of the screen's own split into literal text and its slots (the caster's name filled in).</summary>
		private List<LinePart> Line(string template, Func<string, ExtraSlot> slot)
		{
			List<LinePart> parts = new List<LinePart>();
			foreach ((string text, string name, string span) in AbilitySentence.Tokens(template))
			{
				if (name == null)
				{
					parts.Add(new LinePart { Text = text });
				}
				else if (name == "caster")
				{
					parts.Add(new LinePart { Text = Caster.Name });
				}
				else
				{
					ExtraSlot made = slot(name);
					parts.Add(made == null ? new LinePart { Text = span ?? "" } : new LinePart { Text = made.Text, Extra = made, Key = "x:" + made.Field });
				}
			}
			return parts;
		}

		private static string Key(string key, Dictionary<string, int> seen)
		{
			seen[key] = seen.TryGetValue(key, out int n) ? n + 1 : 0;
			return key + ":" + seen[key];
		}

		/// <summary>A cooldown in words ("on the next turn", "after 3 turns").</summary>
		public static string CooldownWords(int turns)
		{
			return StudioText.Plural("ability_screen.word.cooldown", Math.Max(0, turns));
		}

		/// <summary>A cost in words ("1 action point"; an attack's cost for UsersOwn).</summary>
		public static string CostWords(int points)
		{
			return points == AbilityDraft.UsersOwn ? StudioText.Get("ability_screen.word.cost_attack") : StudioText.Plural("ability_screen.word.cost", points);
		}

		/// <summary>The keys of the slots whose text differs between two versions of the lines (or that only the newer has): what pulses after a change.</summary>
		public static HashSet<string> ChangedKeys(IEnumerable<LinePart> before, IEnumerable<LinePart> after)
		{
			Dictionary<string, string> old = before.Where(p => p.Key != null).GroupBy(p => p.Key).ToDictionary(g => g.Key, g => g.First().Text);
			return new HashSet<string>(after.Where(p => p.Key != null && (!old.TryGetValue(p.Key, out string text) || text != p.Text)).Select(p => p.Key));
		}

		/// <summary>Sets a slot of the module's sentence to one of its choices.</summary>
		public void Apply(SentenceSlot slot, SlotChoice choice)
		{
			Change(AbilitySentence.Apply(Draft, slot, choice));
			StudioEvents.Raise("ability.changed", ("part", slot.Field));
		}

		/// <summary>Sets a slot of the screen's own lines to one of its choices.</summary>
		public void Apply(ExtraSlot slot, SlotChoice choice)
		{
			ReadOnly();
			AbilityDraft copy = Draft.Clone();
			switch (slot.Field)
			{
				case ExtraField.Cooldown:
					copy.Cooldown = Convert.ToInt32(choice.Value, CultureInfo.InvariantCulture);
					break;
				case ExtraField.Cost:
					copy.ApCost = Convert.ToInt32(choice.Value, CultureInfo.InvariantCulture);
					break;
				case ExtraField.Projectile:
				case ExtraField.CastEffect:
				case ExtraField.HitEffect:
					SetLook(slot.Field, choice.Value as string);
					return;
				default:
					copy.Animation = (string)choice.Value;
					break;
			}
			Change(copy);
			StudioEvents.Raise("ability.changed", ("part", slot.Field));
		}

		/// <summary>Whether another "then ..." can be added.</summary>
		public bool CanAddThen => AbilitySentence.CanAddThen(Draft);

		/// <summary>Adds a following effect of this kind.</summary>
		public void AddThen(EffectKind what)
		{
			Change(AbilitySentence.AddThen(Draft, what));
			StudioEvents.Raise("ability.changed", ("part", SlotField.Then));
		}

		/// <summary>The kinds a following effect can be (what the module's "then" slot offers, but taking it out).</summary>
		public static IReadOnlyList<EffectKind> ThenKinds => AbilitySentence.ThenKinds;

		/// <summary>Takes a following effect out (its clause: 1 to 3), through the module's own choice for it.</summary>
		public void RemoveThen(int clause)
		{
			AbilitySentence sentence = AbilitySentence.Of(Draft, Caster.Name, Caster.Damage);
			if (clause == AbilityDraft.EachTurnClause || clause == AbilityDraft.WhenHitClause)
			{
				SentenceSlot does = sentence.Slots.FirstOrDefault(s => (s.Field == SlotField.EachTurn || s.Field == SlotField.WhenHit) && s.Clause == clause);
				Apply(does ?? throw new InvalidOperationException("no always-on effect " + clause), does.Choices.First(c => c.Value == null));
				return;
			}
			if (clause > AbilityDraft.OtherwiseClause && Draft.EffectAt(clause - AbilityDraft.OtherwiseClause)?.If?.Kind == ConditionKind.Chance)
			{
				clause -= AbilityDraft.OtherwiseClause;
			}
			SentenceSlot slot = sentence.Slots.FirstOrDefault(s => s.Field == SlotField.Then && s.Clause == clause);
			SlotChoice remove = slot?.Choices.FirstOrDefault(c => c.Value == null);
			if (remove == null)
			{
				throw new InvalidOperationException("no following effect " + clause);
			}
			Apply(slot, remove);
		}

		/// <summary>Renames it (its text in the language in use; a new one's id follows the name until first saved).</summary>
		public void SetName(string name)
		{
			if ((name ?? "") == Name)
			{
				return;
			}
			RememberName();
			Name = name ?? "";
			Dirty = true;
			Changed?.Invoke();
		}

		/// <summary>The id typed for a new ability before its first save, or null while its id is made from its name.</summary>
		public string TypedId { get; private set; }

		/// <summary>Gives a new ability the id typed (null or blank: made from its name again), the id its first save gives when it can be one (IdProblem); a saved ability keeps its id.</summary>
		public void SetId(string typed)
		{
			string next = string.IsNullOrWhiteSpace(typed) ? null : typed.Trim();
			if (!IsNew || next == TypedId)
			{
				return;
			}
			TypedId = next;
			Dirty = true;
			Changed?.Invoke();
		}

		/// <summary>The form an ability's id has: a letter, then letters, digits and _ (a file name, a key of the game's files and of its texts on every computer).</summary>
		public static readonly System.Text.RegularExpressions.Regex IdForm = new System.Text.RegularExpressions.Regex("^[A-Za-z][A-Za-z0-9_]*$");

		/// <summary>Why an id can't be this new ability's, as a sentence: not of the form ids have (IdForm), or one of the mod's other abilities', another mod's of its folder (OtherMods: with both on, the later one's replaces the other) or the game's (any case: Windows' file names); null when it can.</summary>
		public string IdProblem(string id)
		{
			string typed = (id ?? "").Trim();
			if (!IdForm.IsMatch(typed))
			{
				return StudioText.Sentence(StudioText.Get("ability_screen.id.form", ("typed", typed)));
			}
			if (AbilityFiles.List(ModRoot).Any(f => string.Equals(f.id, typed, StringComparison.OrdinalIgnoreCase) && (IsNew || f.id != Draft.Id)))
			{
				return StudioText.Sentence(StudioText.Get("ability_screen.id.taken_mod", ("id", typed)));
			}
			if (IsNew)
			{
				StudioMod other = OtherMods.Of(ModRoot).FirstOrDefault(m => OtherMods.AbilityIdsIn(m.Root).Contains(typed));
				if (other != null)
				{
					return StudioText.Sentence(StudioText.Get("ability_screen.id.taken_other", ("id", typed), ("mod", other.Name)));
				}
			}
			return gameHas(typed) || gameHas(typed.ToLowerInvariant()) ? StudioText.Sentence(StudioText.Get("ability_screen.id.taken_game", ("id", typed))) : null;
		}

		/// <summary>Gives it an icon (the game's or a mod's name for it; null: none); an advanced one's Icon field set in its JSON.</summary>
		public void SetIcon(string icon)
		{
			if (Advanced)
			{
				OrderedJson json = string.IsNullOrEmpty(icon) ? Abilities.Advanced.AdvancedEdits.Remove(Draft.Original, Abilities.Advanced.JsonPath.Root.Key("Icon")) : Abilities.Advanced.AdvancedEdits.Set(Draft.Original, Abilities.Advanced.JsonPath.Root.Key("Icon"), OrderedJson.String(icon));
				Replace(AbilityJson.Read(Draft.Id, json));
				return;
			}
			AbilityDraft copy = Draft.Clone();
			copy.Icon = string.IsNullOrEmpty(icon) ? null : icon;
			Change(copy);
		}

		/// <summary>Uses a fixed draft (a problem's fix).</summary>
		public void Fix(ScreenProblem problem)
		{
			if (problem?.Fixed != null)
			{
				Change(problem.Fixed(Draft));
			}
		}

		private void ReadOnly()
		{
			if (Advanced)
			{
				throw new InvalidOperationException("an advanced ability is read-only");
			}
		}

		private void Change(AbilityDraft draft)
		{
			Remember();
			Draft = Following(draft);
			Dirty = true;
			Changed?.Invoke();
		}

		/// <summary>Uses another draft of the same ability (the advanced view's change, an undo); change says whether it changes what the game reads (else it isn't counted as a change to save, nor kept for Undo); its description kept across a change to advanced and back (AbilityEditorWords.CarryWords).</summary>
		public void Replace(AbilityDraft draft, bool change = true)
		{
			if (draft == null)
			{
				throw new ArgumentNullException(nameof(draft));
			}
			if (change)
			{
				Remember();
			}
			CarryWords(Draft, draft);
			Draft = draft;
			Dirty = change ? !AtSaved : Dirty;
			Changed?.Invoke();
		}

		private readonly Dictionary<string, string> texts = new Dictionary<string, string>();

		/// <summary>Sets one of its texts in the language in use by key (an advanced one's description, a modifier's name), written when it is saved; its own parts (name, description, the tooltip's) go through the Words panel's texts in the program's language (SetText by part), so the two never disagree.</summary>
		public void SetText(string key, string text)
		{
			Lokr.Studio.Texts.AbilityTextPart? part = OwnPart(key);
			if (part.HasValue)
			{
				SetText(part.Value, ProgramLanguage, text ?? "");
				return;
			}
			if (TextOf(key) == (text ?? ""))
			{
				return;
			}
			texts[key] = text ?? "";
			Dirty = true;
			otherChanges = true;
			Changed?.Invoke();
		}

		/// <summary>One of its texts in the language in use: as set here, else as its mod has it (else in English), else null; its own parts as the Words panel has them in the program's language (else English).</summary>
		public string TextOf(string key)
		{
			Lokr.Studio.Texts.AbilityTextPart? part = OwnPart(key);
			if (part.HasValue)
			{
				return TextOf(part.Value, ProgramLanguage) ?? TextOf(part.Value, Lokr.Studio.Texts.TextLanguages.English);
			}
			return texts.TryGetValue(key, out string text) ? text : AbilityFiles.Text(ModRoot, key, StudioText.Current.Code) ?? AbilityFiles.Text(ModRoot, key, StudioText.English);
		}

		/// <summary>The part of its own text a key is (its name, description or a tooltip paragraph), or null for another key.</summary>
		private Lokr.Studio.Texts.AbilityTextPart? OwnPart(string key)
		{
			foreach (Lokr.Studio.Texts.AbilityTextPart part in (Lokr.Studio.Texts.AbilityTextPart[])Enum.GetValues(typeof(Lokr.Studio.Texts.AbilityTextPart)))
			{
				if (Lokr.Studio.Texts.TooltipText.Key(Draft, part) == key)
				{
					return part;
				}
			}
			return null;
		}

		/// <summary>What the player reads on its skill card: its description with the caster's numbers and its own status cards by their typed names (null for an advanced one: its saved description, if any).</summary>
		public string Description => Advanced || OwnWords ? OwnDescription : OwnStatusNames(StudioText.Sentence(AbilityDescription.Of(Draft, CardCaster, Caster.Damage)));

		/// <summary>The caster as the skill card and the description saved for the game name it: its name, or null ("its user") when it has none of its own but its unit id (the stage's Gerald when no caster is given).</summary>
		private string CardCaster => string.IsNullOrEmpty(Caster.Name) || Caster.Name == Caster.UnitId ? null : Caster.Name;

		/// <summary>The cost as the card says it.</summary>
		public string CostText => CostWords(Draft.ApCost);

		/// <summary>The cooldown as the card says it ("Cooldown: 3 turns", "No cooldown").</summary>
		public string CooldownText => StudioText.Plural("ability_screen.card.cooldown", Math.Max(0, Draft.Cooldown));

		/// <summary>Its problems, worst first: the module's checks (with the caster's body and Damage) with their fixes, its cost over the caster's action points, and what an aim (an aim-only record) says of the target (out of reach, too close, not one it can be aimed at).</summary>
		public List<ScreenProblem> Problems(CastRecord aim = null, string targetName = null)
		{
			List<ScreenProblem> problems = new List<ScreenProblem>();
			foreach (AbilityProblem problem in AbilityChecks.Of(Draft, Caster.Animations, Caster.Damage, Stats))
			{
				problems.Add(Worded(problem));
			}
			problems.AddRange(ScriptProblems());
			if (!Advanced && Draft.ApCost > Caster.ActionPoints)
			{
				int most = Caster.ActionPoints;
				problems.Add(new ScreenProblem
				{
					Text = StudioText.Sentence(StudioText.Get("ability_screen.problem.cost_over", ("cost", CostWords(Draft.ApCost)), ("caster", Caster.Name), ("points", most))),
					Fix = StudioText.Get("ability_screen.fix.cost", ("cost", CostWords(most))),
					Fixed = d => With(d, c => c.ApCost = most),
					Error = true
				});
			}
			if (!Advanced && LookExists != null)
			{
				problems.AddRange(LookProblems());
			}
			problems.AddRange(BodyProblems());
			problems.AddRange(SoundWordsProblems());
			problems.AddRange(KindProblems());
			problems.AddRange(GameProblems());
			if (aim != null)
			{
				ScreenProblem aimed = AimProblem(aim, targetName ?? StudioText.Get("ability_screen.word.that_hex"));
				if (aimed != null)
				{
					problems.Add(aimed);
				}
			}
			return problems.OrderBy(p => p.Error ? 0 : 1).ToList();
		}

		/// <summary>Its looks the game and the mods haven't (a projectile or effect taken out, or misspelt in its file), each with its fix: the simple arrow for a projectile, none for an effect.</summary>
		private IEnumerable<ScreenProblem> LookProblems()
		{
			foreach ((ExtraField field, string name, LookKind kind) in new[] { (ExtraField.Projectile, Draft.Kind == AbilityKind.Shoot ? Draft.Projectile : null, LookKind.Projectile), (ExtraField.CastEffect, Draft.CastEffect, LookKind.Effect), (ExtraField.HitEffect, ShowsHitEffect(Draft) ? Draft.HitEffect : null, LookKind.Effect) })
			{
				if (string.IsNullOrEmpty(name) || LookExists(kind, name))
				{
					continue;
				}
				ExtraField fixing = field;
				string instead = field == ExtraField.Projectile ? LookDraft.DefaultTemplate : null;
				yield return new ScreenProblem
				{
					Text = StudioText.Sentence((field == ExtraField.Projectile ? StudioText.Get("ability_screen.problem.no_projectile", ("name", name)) : StudioText.Get("ability_screen.problem.no_effect", ("name", name)))),
					Fix = field == ExtraField.Projectile ? StudioText.Get("ability_screen.fix.projectile", ("projectile", LookNames.Words(instead))) : StudioText.Get("ability_screen.fix.no_effect"),
					Fixed = d => With(d, c =>
					{
						if (fixing == ExtraField.Projectile)
						{
							c.Projectile = instead;
						}
						else if (fixing == ExtraField.CastEffect)
						{
							c.CastEffect = null;
						}
						else
						{
							c.HitEffect = null;
						}
					}),
					Error = true
				};
			}
		}

		/// <summary>A module problem in words with its fix.</summary>
		private ScreenProblem Worded(AbilityProblem problem)
		{
			ScreenProblem worded = new ScreenProblem { Text = StudioText.Sentence(problem.Text(ArtWords.Animation)), Error = problem.Level == ProblemLevel.Error };
			if (problem.Code == AbilityChecks.UnknownStat && problem.Fixed != null && Advanced)
			{
				Func<OrderedJson, OrderedJson> fix = problem.Fixed;
				worded.Fix = StudioText.Get("ability_advanced.fix.stat", ("value", problem.Value("fix")));
				worded.Fixed = d => d.IsAdvanced ? AbilityJson.Read(d.Id, fix(d.Original)) : d;
			}
			if (Advanced)
			{
				return worded;
			}
			switch (problem.Code)
			{
				case AbilityChecks.ZeroDamageHit:
					int clause = problem.Clause;
					AbilityAmount plain = AbilityAmount.Attack();
					worded.Fix = StudioText.Get("ability_screen.fix.zero_damage", ("amount", Caster.Damage.HasValue ? AbilityWords.Known(plain, Caster.Damage.Value) : AbilityWords.Formula(plain)));
					worded.Fixed = d => With(d, c =>
					{
						AbilityEffect effect = c.Effects.ElementAtOrDefault(c.Main != null ? clause : clause - 1);
						if (effect != null)
						{
							effect.Amount = plain;
						}
					});
					break;
				case AbilityChecks.OutOfReach:
					AbilityReach reach = Draft.Form == AbilityForm.One && Draft.Kind == AbilityKind.Strike ? new AbilityReach(ReachKind.Adjacent) : new AbilityReach(ReachKind.Hexes, Math.Max(1, Draft.MinReach));
					worded.Fix = StudioText.Get("ability_screen.fix.reach", ("reach", AbilityWords.Reach(reach)));
					worded.Fixed = d => With(d, c => c.Reach = reach);
					break;
				case AbilityChecks.AnimationMissing:
					string instead = string.IsNullOrEmpty(problem.Value("fallback")) ? "Attack" : problem.Value("fallback");
					worded.Fix = StudioText.Get("ability_screen.fix.animation", ("animation", ArtWords.Animation(instead)));
					worded.Fixed = d => With(d, c => c.Animation = instead);
					break;
				case AbilityChecks.NoCooldown:
					worded.Fix = StudioText.Plural("ability_screen.fix.cooldown", 2);
					worded.Fixed = d => With(d, c => c.Cooldown = 2);
					break;
				case AbilityChecks.NoIcon:
					worded.Fix = StudioText.Get("ability_screen.fix.icon");
					worded.PicksIcon = true;
					break;
			}
			return worded;
		}

		/// <summary>What an aim says of its target in words, with a fix where one change makes it work (reach that far, let it be used that close), or null when the aim is fine.</summary>
		private ScreenProblem AimProblem(CastRecord aim, string target)
		{
			switch (aim.answer)
			{
				case CastAnswers.OutOfRange:
					string blocked = CastWords.Blocked(aim, target);
					if (blocked != null)
					{
						return new ScreenProblem { Text = StudioText.Sentence(blocked) };
					}
					int distance = Math.Max(0, aim.distance);
					if (distance < aim.minReach)
					{
						return new ScreenProblem
						{
							Text = StudioText.Sentence(StudioText.Get("ability_screen.problem.aim_too_close", ("target", target), ("caster", Caster.Name))),
							Fix = Advanced ? null : StudioText.Get("ability_screen.fix.up_close"),
							Fixed = Advanced ? null : (Func<AbilityDraft, AbilityDraft>)(d => With(d, c => c.MinReach = 0))
						};
					}
					AbilityReach far = new AbilityReach(ReachKind.Hexes, distance);
					bool reachable = !Advanced && (Draft.Form == AbilityForm.One || Draft.Form == AbilityForm.Area || Draft.Form == AbilityForm.Hex);
					return new ScreenProblem
					{
						Text = StudioText.Sentence(StudioText.Plural("ability_screen.problem.aim_out_of_reach", distance, ("target", target), ("caster", Caster.Name))),
						Fix = reachable ? StudioText.Get("ability_screen.fix.reach", ("reach", AbilityWords.Reach(far))) : null,
						Fixed = reachable ? (Func<AbilityDraft, AbilityDraft>)(d => With(d, c => c.Reach = far)) : null
					};
				case CastAnswers.InvalidTarget:
					return new ScreenProblem { Text = StudioText.Sentence(StudioText.Get("ability_screen.problem.aim_wrong", ("target", target))) };
				default:
					return null;
			}
		}

		private static AbilityDraft With(AbilityDraft draft, Action<AbilityDraft> change)
		{
			AbilityDraft copy = draft.Clone();
			change(copy);
			copy.Fix();
			return copy;
		}

		/// <summary>Saves it into its mod in the language in use (StudioText.Current), returning its id: a new one's id the one typed (SetId) or made from its name first (not one of the mod's or the game's), the ability's JSON (an advanced one's left as it was) and its name and description texts (an advanced one's name only).</summary>
		public string Save()
		{
			return Save(ProgramLanguage);
		}

		/// <summary>The files its last Save wrote or would have written had they changed (full paths): its ability file and the text tables changed.</summary>
		public IReadOnlyList<string> Written { get; private set; } = new string[0];

		/// <summary>Saves it into its mod with its texts in a language (en, de, ...), returning its id; when the computer won't let one of the files it writes be written, nothing is changed and ModChangeBlocked says which; the names looked up are forgotten, so the names of its statuses show as now (GameNames.Forget).</summary>
		public string Save(string language)
		{
			Dictionary<string, string> unsaved = Unsaved(language);
			List<string> blocked = ModChange.Blocked(unsaved.Keys.Concat(new[] { AbilityFiles.FileOf(ModRoot, IsNew ? SavedId() : Draft.Id) + ".writing" }).Concat(new[] { NotesChanging(IsNew ? SavedId() : Draft.Id) }.Where(path => path != null)), null);
			if (blocked.Count > 0)
			{
				throw new ModChangeBlocked(blocked, ModRoot);
			}
			List<string> moved = new List<string>();
			if (IsNew)
			{
				string was = Draft.Id;
				AbilityDraft named = Draft.Clone();
				named.Id = SavedId();
				moved = OwnSoundsFollow(named);
				Dictionary<string, string> statuses = StatusesFollowing(named);
				RenameStatuses(named, statuses);
				Dictionary<string, string> textsNow = TextsMoved(statuses);
				texts.Clear();
				foreach (KeyValuePair<string, string> text in textsNow)
				{
					texts[text.Key] = text.Value;
				}
				named = AiAbility.Renamed(Draft, named);
				if (startingAi != null && AiAbility.Of(Draft)?.SameAs(startingAi) == true)
				{
					startingAi = AiAbility.Of(named);
				}
				Draft = named;
				Renamed(was, named.Id, statuses);
				statusStems.Clear();
			}
			string file = AbilityFiles.Save(ModRoot, Draft);
			List<string> written = SaveTexts(language, Texts());
			written.Insert(0, Path.GetFullPath(file));
			written.AddRange(moved);
			Written = written;
			IsNew = false;
			Dirty = false;
			GameNames.Forget();
			MarkSaved();
			Changed?.Invoke();
			StudioEvents.Raise("ability.saved", ("id", Draft.Id));
			return Draft.Id;
		}

		/// <summary>The files saving it now in the language in use would write, by full path with their whole text, without writing them or changing it: its ability file and the text tables its name and description change.</summary>
		public Dictionary<string, string> Unsaved()
		{
			return Unsaved(ProgramLanguage);
		}

		/// <summary>The files saving it now in a language would write, without writing them.</summary>
		public Dictionary<string, string> Unsaved(string language)
		{
			AbilityDraft draft = Draft;
			Dictionary<string, string> statuses = null;
			if (IsNew)
			{
				draft = Draft.Clone();
				draft.Id = SavedId();
				statuses = StatusesFollowing(draft);
				RenameStatuses(draft, statuses);
				draft = AiAbility.Renamed(Draft, draft);
			}
			(string file, string text) = AbilityFiles.Saved(ModRoot, draft);
			Dictionary<string, string> files = TextFiles(draft, language, Texts(draft, statuses));
			files[Path.GetFullPath(file)] = text;
			return files;
		}

		/// <summary>The id the game knows it by: its own, or for a new one the id saving it (or sending it live, Unsaved) gives.</summary>
		public string GameId => SavedId();

		/// <summary>The id saving it gives: its own, or for a new one the id typed (SetId) when it can be one, else an id made from its name, not one of the mod's or the game's.</summary>
		private string SavedId()
		{
			if (!IsNew)
			{
				return Draft.Id;
			}
			if (TypedId != null && IdProblem(TypedId) == null)
			{
				return TypedId;
			}
			HashSet<string> mods = new HashSet<string>(AbilityFiles.List(ModRoot).Select(f => f.id).Concat(OtherMods.AbilityIds(ModRoot)));
			return AbilityFiles.IdFrom(string.IsNullOrWhiteSpace(Name) ? Draft.Id : Name, id => mods.Contains(id) || gameHas(id));
		}

		/// <summary>The texts saving it writes: those set (SetText), under their statuses' new keys when they are renamed (old id to new), its name (when it has one) and, unless advanced, its description for the game.</summary>
		private Dictionary<string, string> Texts(AbilityDraft draft = null, IReadOnlyDictionary<string, string> statuses = null)
		{
			draft = draft ?? Draft;
			Dictionary<string, string> texts = TextsMoved(statuses);
			if (!string.IsNullOrWhiteSpace(Name))
			{
				texts[draft.NameKey] = Name.Trim();
			}
			if (!Advanced && !OwnWords)
			{
				texts[draft.DescriptionKey] = OwnStatusNames(StudioText.Sentence(AbilityDescription.ForGame(draft, CardCaster)));
			}
			if (!Advanced)
			{
				foreach (KeyValuePair<string, string> status in StatusTexts.Defaults(draft, AbilityJson.Write(draft), key => texts.TryGetValue(key, out string set) && !string.IsNullOrWhiteSpace(set) ? set : TextOf(key) ?? ContentCharacterSource.Game.Text(key, StudioText.English), Name))
				{
					texts[status.Key] = status.Value;
				}
			}
			return GameAbilityPatches.Texts(draft, texts, key => ContentCharacterSource.Game.Text(key, StudioText.English));
		}
	}
}
