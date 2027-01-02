using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lokr.Studio.Abilities;
using Lokr.Studio.Ai;
using Lokr.Studio.Art;
using Lokr.Studio.Characters;
using Lokr.Studio.Effects;
using Lokr.Studio.Sounds;

namespace Lokr.Studio.Examples
{
	/// <summary>What an Example makes: a character (with its abilities), an ability, a look (an effect or a projectile), a sound, (ExampleAdventures) a map, an adventure or an atlas, (ExampleThings) a marker, a comic, an item, a loot table, an achievement or a spawnable piece, (ExampleQuests) a quest, or (ExampleFights) a place to fight or a fight.</summary>
	public enum ExampleKind
	{
		Character,
		Ability,
		Look,
		Sound,
		Map,
		Adventure,
		Atlas,
		Marker,
		Comic,
		Item,
		Loot,
		Achievement,
		Piece,
		Quest,
		Battlefield,
		Fight
	}

	/// <summary>One of the Examples: its key (its words are examples.&lt;key&gt;.*: title, what it is, what it makes, its usual name), what it makes and the art its card shows.</summary>
	public sealed class StudioExample
	{
		/// <summary>Its key.</summary>
		public string Key;

		/// <summary>What it makes.</summary>
		public ExampleKind Kind;

		/// <summary>The picture its card shows (a PNG of the art, a path inside it).</summary>
		public string Picture;

		/// <summary>Its title.</summary>
		public string Title => ExampleWords.Title(Key);

		/// <summary>What it is, a line.</summary>
		public string Text => ExampleWords.Text(Key);

		/// <summary>What it makes in the mod, a line each.</summary>
		public IEnumerable<string> Gets => ExampleWords.Gets(Key).Split('\n').Where(l => l.Trim().Length > 0);

		/// <summary>The name the thing it makes gets unless another is typed.</summary>
		public string DefaultName => ExampleWords.Name(Key);
	}

	/// <summary>An Example being made in a mod, a step at a time (Steps: a character waits for its art to be read before it is saved): what it made (a character's workbench session, an ability's id, a look's name, a sound's name), why it couldn't be made, and whether it is done.</summary>
	public sealed class ExampleMaking
	{
		/// <summary>The mod's folder.</summary>
		public string ModRoot;

		/// <summary>The Example.</summary>
		public StudioExample Example;

		/// <summary>The character made, on the workbench, saved once its art was read (null for another kind).</summary>
		public WorkbenchSession Session;

		/// <summary>The ability made (for a sound, the ability that plays it), or null.</summary>
		public string AbilityId;

		/// <summary>The look made, or null.</summary>
		public string Look;

		/// <summary>The sound made, or null.</summary>
		public string Sound;

		/// <summary>The map made (ExampleAdventures), or null.</summary>
		public string Map;

		/// <summary>The adventure made or used (ExampleAdventures), or null.</summary>
		public string Adventure;

		/// <summary>The atlas made (ExampleAdventures), or null.</summary>
		public string Atlas;

		/// <summary>The id or name of what a newer Example made (ExampleThings, ExampleQuests, ExampleFights: a marker, a comic, an item, a loot table, an achievement, a quest, a place to fight or a fight), or null.</summary>
		public string Made;

		/// <summary>Why it couldn't be made (a sentence), or null.</summary>
		public string Problem;

		/// <summary>Whether its steps have all run.</summary>
		public bool Done;

		/// <summary>Its steps (each yields while it waits on art being read).</summary>
		public IEnumerator Steps;

		/// <summary>Runs its steps to their end at once (tests), waiting a little between them so art is read meanwhile, for at most this many seconds.</summary>
		public void RunAll(double seconds = 60)
		{
			DateTime until = DateTime.UtcNow.AddSeconds(seconds);
			while (Steps.MoveNext())
			{
				if (DateTime.UtcNow > until)
				{
					Problem = Problem ?? StudioText.Get("examples.problem.art_slow");
					break;
				}
				System.Threading.Thread.Sleep(20);
			}
		}
	}

	/// <summary>The Examples (Start from an Example): small working things made with the art shipped with the program (ExampleArt: the Pixel Prototype Player's heroes, PVFX Foundry's effects, Kenney's chime), each copied into the mod's sources and made with the program's own ways (the workbench's own art, the ability screen's saving, the effects screen's look from art, the mod's sounds), so it opens on its screen with no problems and plays in the quick fight at once: three heroes, each drawn from another kind of art with four abilities of its own and their effects (Proto Blade from an Aseprite file, Proto Marksman from PNG frames, Proto Arcanist from a sprite sheet), a buff (Power Up), an area ability (Phoenix Flare), a shot (the arcane bolt), an effect (the arcane burst) and a sound (the chime, played by an ability). A hero uses the buff, area ability, shot, effect and looks Examples made before (ExampleRecords) rather than a second copy.</summary>
	public static class StudioExamples
	{
		/// <summary>The melee hero's key (Proto Blade).</summary>
		public const string MeleeHero = "melee_hero";

		/// <summary>The ranged hero's key (Proto Marksman).</summary>
		public const string RangedHero = "ranged_hero";

		/// <summary>The magic hero's key (Proto Arcanist).</summary>
		public const string MagicHero = "magic_hero";

		/// <summary>The buff's key.</summary>
		public const string Buff = "buff";

		/// <summary>The area ability's key.</summary>
		public const string Area = "area";

		/// <summary>The shot's key.</summary>
		public const string Shot = "shot";

		/// <summary>The effect's key.</summary>
		public const string Effect = "effect";

		/// <summary>The sound's key.</summary>
		public const string Sound = "sound";

		/// <summary>The most seconds a character waits for its art to be read before it is saved anyway.</summary>
		public const double ArtSeconds = 30;

		/// <summary>Every Example, in the order the gallery shows them.</summary>
		public static readonly IReadOnlyList<StudioExample> All = new[]
		{
			new StudioExample { Key = MeleeHero, Kind = ExampleKind.Character, Picture = "cards/proto-blade.png" },
			new StudioExample { Key = RangedHero, Kind = ExampleKind.Character, Picture = "cards/proto-marksman.png" },
			new StudioExample { Key = MagicHero, Kind = ExampleKind.Character, Picture = "cards/proto-arcanist.png" },
			new StudioExample { Key = Buff, Kind = ExampleKind.Ability, Picture = "icons/power-up.png" },
			new StudioExample { Key = Area, Kind = ExampleKind.Ability, Picture = "icons/phoenix-flare.png" },
			new StudioExample { Key = Shot, Kind = ExampleKind.Look, Picture = "effects/arcane-bolt/0.png" },
			new StudioExample { Key = Effect, Kind = ExampleKind.Look, Picture = "effects/arcane-burst/7.png" },
			new StudioExample { Key = Sound, Kind = ExampleKind.Sound, Picture = "icons/chime.png" }
		};

		/// <summary>A look an Example makes from a folder of the art's frames (PVFX Foundry's, scaled up by whole numbers so they stay sharp: tools/examples/make-example-art.py prints each one's box): what it is, its words, the Example key it is noted under (a look of its own is "look." and its folder's name), how big (a percentage of a hero's height: the box at the heroes' pixel size, times its scale), how fast its frames play, where on a unit it shows and and whether it plays to its end after its caster finishes.</summary>
		private sealed class LookPlan
		{
			/// <summary>Its frames' folder in the art.</summary>
			public string Frames;

			/// <summary>An effect or a projectile.</summary>
			public LookKind Kind = LookKind.Effect;

			/// <summary>Its name, in the language in use.</summary>
			public Func<string> Words;

			/// <summary>The Example key it is noted under.</summary>
			public string NotedAs;

			/// <summary>Its size, a percentage of a hero's height.</summary>
			public double Size;

			/// <summary>Frames a second.</summary>
			public double Fps;

			/// <summary>An effect's attach point.</summary>
			public string Attach = LookDraft.DefaultAttachPoint;

			/// <summary>Whether an effect shown on its caster plays its frames to their end after its caster finishes (made in stages: one stage that ends on its own time), not only while it acts.</summary>
			public bool OwnTime;
		}

		private static readonly LookPlan JadeSpark = new LookPlan { Frames = "effects/jade-spark", Words = () => StudioText.Get("examples.look.jade_spark"), NotedAs = "look.jade-spark", Size = 164, Fps = 12.5 };

		private static readonly LookPlan Cyclone = new LookPlan { Frames = "effects/cyclone", Words = () => StudioText.Get("examples.look.cyclone"), NotedAs = "look.cyclone", Size = 331, Fps = 16.667, OwnTime = true };

		private static readonly LookPlan GroundSlam = new LookPlan { Frames = "effects/ground-slam", Words = () => StudioText.Get("examples.look.ground_slam"), NotedAs = "look.ground-slam", Size = 410, Fps = 14.286, Attach = "Base" };

		private static readonly LookPlan PowerAura = new LookPlan { Frames = "effects/power-aura", Words = () => StudioText.Get("examples.look.power_aura"), NotedAs = "look.power-aura", Size = 256, Fps = 14.286, Attach = "Base", OwnTime = true };

		private static readonly LookPlan Tracer = new LookPlan { Frames = "effects/tracer", Kind = LookKind.Projectile, Words = () => StudioText.Get("examples.look.tracer"), NotedAs = "look.tracer", Size = 128, Fps = 16.667 };

		private static readonly LookPlan BulletHit = new LookPlan { Frames = "effects/bullet-hit", Words = () => StudioText.Get("examples.look.bullet_hit"), NotedAs = "look.bullet-hit", Size = 169, Fps = 16.667 };

		private static readonly LookPlan OrbitalBeam = new LookPlan { Frames = "effects/orbital-beam", Words = () => StudioText.Get("examples.look.orbital_beam"), NotedAs = "look.orbital-beam", Size = 523, Fps = 16.667, Attach = "Base" };

		private static readonly LookPlan ArcaneBolt = new LookPlan { Frames = "effects/arcane-bolt", Kind = LookKind.Projectile, Words = () => StudioText.Get("examples.shot.name"), NotedAs = Shot, Size = 141, Fps = 16.667 };

		private static readonly LookPlan ArcaneBurst = new LookPlan { Frames = "effects/arcane-burst", Words = () => StudioText.Get("examples.effect.name"), NotedAs = Effect, Size = 170, Fps = 15.385 };

		private static readonly LookPlan FrostNova = new LookPlan { Frames = "effects/frost-nova", Words = () => StudioText.Get("examples.look.frost_nova"), NotedAs = "look.frost-nova", Size = 423, Fps = 12.5, Attach = "Base", OwnTime = true };

		private static readonly LookPlan FireBurst = new LookPlan { Frames = "effects/fire-burst", Words = () => StudioText.Get("examples.look.fire_burst"), NotedAs = "look.fire-burst", Size = 246, Fps = 14.286 };

		private static readonly LookPlan TimeStop = new LookPlan { Frames = "effects/time-stop", Words = () => StudioText.Get("examples.look.time_stop"), NotedAs = "look.time-stop", Size = 508, Fps = 16.667, OwnTime = true };

		/// <summary>A hero an Example makes: the art copied into the mod's sources (the first is what the workbench reads), its challenge skills, its line of story and its abilities (made, or the Examples' the mod has): its basic attack and its picks at levels 1, 2 and 3.</summary>
		private sealed class HeroPlan
		{
			/// <summary>Its art's files and folders, the one the workbench reads first.</summary>
			public string[] Art;

			/// <summary>Its challenge skills.</summary>
			public string[] Skills;

			/// <summary>Its line of story for a name.</summary>
			public Func<string, string> Lore;

			/// <summary>Makes its abilities in a mod (noting the looks and abilities made): its basic attack and its picks at levels 1 to 3.</summary>
			public Func<string, StudioContent, List<(ExampleKind, string)>, string[]> Abilities;
		}

		private static readonly Dictionary<string, HeroPlan> Heroes = new Dictionary<string, HeroPlan>(StringComparer.Ordinal)
		{
			{ MeleeHero, new HeroPlan { Art = new[] { "proto-blade.aseprite" }, Skills = new[] { "ct_might", "ct_athletics" }, Lore = name => StudioText.Get("examples.melee_hero.lore", ("name", name)), Abilities = BladeAbilities } },
			{ RangedHero, new HeroPlan { Art = new[] { "proto-marksman" }, Skills = new[] { "ct_ranged", "ct_perception", "ct_stealth" }, Lore = name => StudioText.Get("examples.ranged_hero.lore", ("name", name)), Abilities = MarksmanAbilities } },
			{ MagicHero, new HeroPlan { Art = new[] { "proto-arcanist.json", "proto-arcanist.png" }, Skills = new[] { "ct_magic", "ct_knowledge", "ct_wisdom" }, Lore = name => StudioText.Get("examples.magic_hero.lore", ("name", name)), Abilities = ArcanistAbilities } }
		};

		/// <summary>The Example of a key, or null.</summary>
		public static StudioExample Of(string key)
		{
			return All.FirstOrDefault(e => e.Key == key);
		}

		/// <summary>Starts making an Example in a mod, its thing named as typed (empty: its usual name); for a sound, the mod's ability that plays it (null: Power Up, made when the mod has none). Run its Steps (a frame at a time, or RunAll).</summary>
		public static ExampleMaking Make(StudioExample example, string modRoot, string name, string soundFor = null, StudioContent content = null)
		{
			ExampleMaking making = new ExampleMaking { ModRoot = Path.GetFullPath(modRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), Example = example };
			string named = string.IsNullOrWhiteSpace(name) ? example.DefaultName : name.Trim();
			making.Steps = Guarded(making, Steps(making, named, soundFor, content));
			return making;
		}

		/// <summary>Runs steps, a file problem on the way (or the art missing, or a file the game can't read) becoming the making's Problem; Done at the end either way.</summary>
		internal static IEnumerator Guarded(ExampleMaking making, IEnumerator steps)
		{
			while (true)
			{
				bool more;
				try
				{
					more = steps.MoveNext();
				}
				catch (Exception exception) when (exception is ArgumentException || exception is FormatException || ModChange.IsFileProblem(exception) || exception is ModChangeBlocked || exception is ModChangeFailed)
				{
					making.Problem = StudioText.Get("examples.problem.not_made", ("name", making.Example.Title), ("why", exception is ArgumentException || exception is FormatException ? exception.Message : ModChange.Said(exception, making.ModRoot)));
					UnityEngine.Debug.LogWarning("STUDIO_EXAMPLES " + making.Example.Key + " wasn't made: " + exception);
					break;
				}
				if (!more)
				{
					break;
				}
				yield return steps.Current;
			}
			making.Done = true;
		}

		private static IEnumerator Steps(ExampleMaking making, string name, string soundFor, StudioContent content)
		{
			string root = making.ModRoot;
			switch (making.Example.Key)
			{
				case MeleeHero:
				case RangedHero:
				case MagicHero:
					IEnumerator hero = Hero(making, name, content);
					while (hero.MoveNext())
					{
						yield return null;
					}
					break;
				case Buff:
					making.AbilityId = MakeBuff(root, name, content);
					break;
				case Area:
					making.AbilityId = MakeArea(root, name, content);
					break;
				case Shot:
					making.Look = MakeLook(root, ArcaneBolt, name);
					break;
				case Effect:
					making.Look = MakeLook(root, ArcaneBurst, name);
					break;
				case Sound:
					MakeSound(making, name, soundFor, content);
					break;
			}
		}

		/// <summary>A hero: its art copied into the mod's sources, its abilities made (or the Example ones the mod has), then the character on the workbench drawn from the art, its basic attack, its picks at levels 1 to 3, on the roster and unlocked, its challenge skills, its portraits drawn from its body and a line of story; once its art is read, its standing frames' feet lined up on the ground line and the art read again, then saved.</summary>
		private static IEnumerator Hero(ExampleMaking making, string name, StudioContent content)
		{
			string root = making.ModRoot;
			HeroPlan plan = Heroes[making.Example.Key];
			string folder = ExampleArt.Copy(root, Folder(name), plan.Art);
			string art = Path.Combine(folder, plan.Art[0]);
			List<(ExampleKind, string)> made = new List<(ExampleKind, string)>();
			string[] abilities = plan.Abilities(root, content, made);
			WorkbenchSession session = WorkbenchSession.New(root, name, CharacterKind.Hero, ContentCharacterSource.Game);
			making.Session = session;
			string why = session.UseArt(art);
			if (why != null)
			{
				making.Problem = StudioText.Get("examples.problem.not_made", ("name", making.Example.Title), ("why", StudioText.Sentence(why)));
				yield break;
			}
			CharacterDraft draft = session.Draft;
			draft.BasicAttack = abilities[0];
			draft.Traits.Clear();
			for (int level = 0; level < 3; level++)
			{
				draft.Picks[level].Clear();
				draft.Picks[level].Add(abilities[level + 1]);
			}
			draft.Roster.OnRoster = true;
			draft.Roster.Locked = false;
			foreach (string skill in plan.Skills)
			{
				CharacterRoles.SetSkill(draft, skill, true, session.Source);
			}
			draft.PortraitsFromPose = true;
			draft.Lore[CharacterText.English] = plan.Lore(name);
			session.Touch(WorkbenchChange.Abilities);
			DateTime until = DateTime.UtcNow.AddSeconds(ArtSeconds);
			while (session.ArtReport == null && DateTime.UtcNow < until)
			{
				session.Poll();
				yield return null;
			}
			session.SizeIfWanted();
			AnimationDetailsEditing editing = new AnimationDetailsEditing(session);
			if (session.ArtReport != null && editing.HasArtSource && editing.Choices()?.FeetOnGround == false)
			{
				ArtImportReport first = session.ArtReport;
				editing.SetFeetOnGround(true);
				editing.FlushNow();
				until = DateTime.UtcNow.AddSeconds(ArtSeconds);
				while ((session.ArtReport == first || session.Watcher?.Busy == true) && DateTime.UtcNow < until)
				{
					session.Poll();
					yield return null;
				}
			}
			string unsaved = session.Save();
			if (unsaved != null)
			{
				making.Problem = StudioText.Get("examples.problem.not_made", ("name", making.Example.Title), ("why", StudioText.Sentence(unsaved)));
				yield break;
			}
			made.Insert(0, (ExampleKind.Character, session.Draft.Id));
			ExampleRecords.Add(root, making.Example.Key, made.ToArray());
			StudioEvents.Raise("example.made", ("example", making.Example.Key));
		}

		/// <summary>Proto Blade's: Jade Edge (strikes one enemy, a jade spark on it), Cyclone Slash (spins, hitting every enemy next to it, a cyclone round it; ready again after 2), Power Up (the buff Example) and Earthshatter (slams the ground at a hex up to 3 away: every enemy within a hex of it hit and stunned for a turn, the ground breaking under each; ready again after 3).</summary>
		private static string[] BladeAbilities(string root, StudioContent content, List<(ExampleKind, string)> made)
		{
			string spark = KeptLook(root, JadeSpark, made);
			string cyclone = KeptLook(root, Cyclone, made);
			string slam = KeptLook(root, GroundSlam, made);
			string edge = NewAbility(root, AbilityKind.Strike, StudioText.Get("examples.melee_hero.attack"), d =>
			{
				d.Animation = AbilityAnimations.Attack;
				d.HitEffect = spark;
			}, "icons/jade-edge.png", content);
			string spin = NewAbility(root, AbilityKind.Blast, StudioText.Get("examples.melee_hero.special"), d =>
			{
				d.Target = AbilityTarget.EveryEnemy;
				d.Area = new AbilityArea(AreaShape.Around, 1);
				d.Main.Type = Abilities.DamageKind.Physical;
				d.Animation = "Spin";
				d.Cooldown = 2;
				d.CastEffect = cyclone;
				d.HitEffect = spark;
			}, "icons/cyclone-slash.png", content);
			string earth = NewAbility(root, AbilityKind.Blast, StudioText.Get("examples.melee_hero.ultimate"), d =>
			{
				d.Reach = new AbilityReach(ReachKind.Hexes, 3);
				d.Area = new AbilityArea(AreaShape.Circle, 1);
				d.Main.Type = Abilities.DamageKind.Physical;
				d.Main.Amount = AbilityAmount.Attack(1);
				d.Then.Add(Status(StatusKind.Stun, 1));
				d.Animation = "Slam";
				d.Cooldown = 3;
				d.HitEffect = slam;
			}, "icons/earthshatter.png", content);
			string buff = KeptBuff(root, content);
			made.Add((ExampleKind.Ability, edge));
			made.Add((ExampleKind.Ability, spin));
			made.Add((ExampleKind.Ability, earth));
			return new[] { edge, spin, buff, earth };
		}

		/// <summary>Proto Marksman's: Quickdraw (shoots one enemy up to 4 away, a tracer flying, a bullet's hit on it), Fan the Hammer (three quick shots at one enemy, each a little weaker; ready again after 2), Power Up (the buff Example) and Orbital Strike (calls a beam down on a hex up to 5 away, hitting every enemy within a hex of it hard; ready again after 3).</summary>
		private static string[] MarksmanAbilities(string root, StudioContent content, List<(ExampleKind, string)> made)
		{
			string tracer = KeptLook(root, Tracer, made);
			string hit = KeptLook(root, BulletHit, made);
			string beam = KeptLook(root, OrbitalBeam, made);
			string quickdraw = NewAbility(root, AbilityKind.Shoot, StudioText.Get("examples.ranged_hero.attack"), d =>
			{
				d.Animation = AbilityAnimations.Attack;
				d.Reach = new AbilityReach(ReachKind.Hexes, 4);
				d.Projectile = tracer;
				d.HitEffect = hit;
			}, "icons/quickdraw.png", content);
			string fan = NewAbility(root, AbilityKind.Shoot, StudioText.Get("examples.ranged_hero.special"), d =>
			{
				d.Animation = AbilityAnimations.Attack;
				d.Reach = new AbilityReach(ReachKind.Hexes, 4);
				d.Repeat = 3;
				d.Main.Amount = AbilityAmount.Attack(-1);
				d.Cooldown = 2;
				d.Projectile = tracer;
				d.HitEffect = hit;
			}, "icons/fan-the-hammer.png", content);
			string strike = NewAbility(root, AbilityKind.Blast, StudioText.Get("examples.ranged_hero.ultimate"), d =>
			{
				d.Reach = new AbilityReach(ReachKind.Hexes, 5);
				d.Area = new AbilityArea(AreaShape.Circle, 1);
				d.Main.Amount = AbilityAmount.Attack(2);
				d.Animation = "Signal";
				d.Cooldown = 3;
				d.HitEffect = beam;
			}, "icons/orbital-strike.png", content);
			string buff = KeptBuff(root, content);
			made.Add((ExampleKind.Ability, quickdraw));
			made.Add((ExampleKind.Ability, fan));
			made.Add((ExampleKind.Ability, strike));
			return new[] { quickdraw, fan, buff, strike };
		}

		/// <summary>Proto Arcanist's: Arcane Bolt (shoots one enemy up to 4 away with magic, the shot Example flying, the effect Example on it), Frost Nova (every enemy next to it hit with magic and frozen for a turn, the nova round it; ready again after 2), Phoenix Flare (the area Example) and Time Stop (every enemy within 3 hexes stunned for a turn, a clock shattering round it; ready again after 4).</summary>
		private static string[] ArcanistAbilities(string root, StudioContent content, List<(ExampleKind, string)> made)
		{
			string bolt = KeptLook(root, ArcaneBolt, made);
			string burst = KeptLook(root, ArcaneBurst, made);
			string nova = KeptLook(root, FrostNova, made);
			string clock = KeptLook(root, TimeStop, made);
			string attack = NewAbility(root, AbilityKind.Shoot, StudioText.Get("examples.magic_hero.attack"), d =>
			{
				d.Animation = AbilityAnimations.Attack;
				d.Reach = new AbilityReach(ReachKind.Hexes, 4);
				d.Main.Type = Abilities.DamageKind.Magic;
				d.Projectile = bolt;
				d.HitEffect = burst;
			}, "icons/arcane-bolt.png", content);
			string frost = NewAbility(root, AbilityKind.Blast, StudioText.Get("examples.magic_hero.special"), d =>
			{
				d.Target = AbilityTarget.EveryEnemy;
				d.Area = new AbilityArea(AreaShape.Around, 1);
				d.Then.Add(Status(StatusKind.Freeze, 1));
				d.Animation = "Nova";
				d.Cooldown = 2;
				d.CastEffect = nova;
			}, "icons/frost-nova.png", content);
			string stop = NewAbility(root, AbilityKind.Status, StudioText.Get("examples.magic_hero.ultimate"), d =>
			{
				d.Target = AbilityTarget.EveryEnemy;
				d.Area = new AbilityArea(AreaShape.Around, 3);
				d.Main.Status = StatusKind.Stun;
				d.Main.Turns = 1;
				d.Animation = "Pull";
				d.Cooldown = 4;
				d.CastEffect = clock;
			}, "icons/time-stop.png", content);
			string area = ExampleRecords.Kept(root, Area, ExampleKind.Ability) ?? MakeArea(root, StudioText.Get("examples.area.name"), content);
			made.Add((ExampleKind.Ability, attack));
			made.Add((ExampleKind.Ability, frost));
			made.Add((ExampleKind.Ability, stop));
			return new[] { attack, frost, area, stop };
		}

		/// <summary>A status for a turn or more, on the ability's targets.</summary>
		private static AbilityEffect Status(StatusKind status, int turns)
		{
			AbilityEffect effect = AbilityEffect.Of(EffectKind.Status);
			effect.Status = status;
			effect.Size = AbilityEffect.UsualSize(status);
			effect.Turns = turns;
			return effect;
		}

		/// <summary>The buff Example the mod has, else made.</summary>
		private static string KeptBuff(string root, StudioContent content)
		{
			return ExampleRecords.Kept(root, Buff, ExampleKind.Ability) ?? MakeBuff(root, StudioText.Get("examples.buff.name"), content);
		}

		/// <summary>Power Up: used on its user, more damage for two turns, ready again after three; a jade aura rising round it as it casts, the aura's icon; its status named after it with a line saying what it does (the game shows them on the status's icon).</summary>
		private static string MakeBuff(string root, string name, StudioContent content)
		{
			string aura = KeptLook(root, PowerAura, null);
			string id = NewAbility(root, AbilityKind.Status, name, d =>
			{
				d.Target = AbilityTarget.Itself;
				d.Reach = new AbilityReach(ReachKind.Itself);
				d.Main.Status = StatusKind.DamageUp;
				d.Main.Turns = 2;
				d.Main.Size = 1;
				d.Cooldown = 3;
				d.CastEffect = aura;
			}, "icons/power-up.png", content);
			AbilityEditor editor = AbilityEditor.Open(root, id, null, GameHas);
			string status = AiAbility.ModifierOf(editor?.Draft);
			if (status != null)
			{
				editor.SetText("COMBAT_MODIFIER_" + status + "_TITLE", name);
				editor.SetText("COMBAT_MODIFIER_" + status + "_DESCRIPTION", StudioText.Get("examples.buff.status_text"));
				editor.Save();
			}
			ExampleRecords.Add(root, Buff, (ExampleKind.Ability, id), (ExampleKind.Look, aura));
			return id;
		}

		/// <summary>Phoenix Flare: aimed at a hex up to 4 away, it hits every enemy within a hex of it with magic and sets them burning for 2 turns, a burst of fire on each; ready again after 3; its icon a phoenix of flame.</summary>
		private static string MakeArea(string root, string name, StudioContent content)
		{
			string fire = KeptLook(root, FireBurst, null);
			string id = NewAbility(root, AbilityKind.Blast, name, d =>
			{
				d.Reach = new AbilityReach(ReachKind.Hexes, 4);
				d.Area = new AbilityArea(AreaShape.Circle, 1);
				d.Then.Add(Status(StatusKind.Burn, 2));
				d.Cooldown = 3;
				d.HitEffect = fire;
			}, "icons/phoenix-flare.png", content);
			ExampleRecords.Add(root, Area, (ExampleKind.Ability, id), (ExampleKind.Look, fire));
			return id;
		}

		/// <summary>The look of a plan an Example made in the mod before (still there), else made; noted among what the Example making it made, when given.</summary>
		private static string KeptLook(string root, LookPlan plan, List<(ExampleKind, string)> made)
		{
			string look = ExampleRecords.Kept(root, plan.NotedAs, ExampleKind.Look) ?? MakeLook(root, plan, plan.Words());
			made?.Add((ExampleKind.Look, look));
			return look;
		}

		/// <summary>A look made from a plan's frames (their folder copied into the mod's sources first) as the effects screen makes one, then sized, timed and placed as the plan says, drawn with sharp pixels (the frames are pixel art at the size drawn) (one shown on its caster made in stages, its one stage ending on its own time, so it plays to its end after its caster finishes, as the effects screen's Make it in stages makes one and its stop set to its own end); its name. Throws ArgumentException with why when it can't be made.</summary>
		private static string MakeLook(string root, LookPlan plan, string name)
		{
			string folder = ExampleArt.Copy(root, Folder(name), plan.Frames);
			EffectsSession session = EffectsSession.Make(root, plan.Kind, name, Path.Combine(folder, Path.GetFileName(plan.Frames)), null, null, out string why);
			if (session == null)
			{
				throw new ArgumentException(why ?? StudioText.Get("examples.problem.no_art"));
			}
			bool modSharp = session.ModSharp;
			session.Change(d =>
			{
				d.SizePercent = plan.Size;
				d.Fps = plan.Fps;
				d.Sharp = SharpPixels.Own(true, modSharp);
				if (plan.Kind == LookKind.Effect)
				{
					d.AttachPoint = plan.Attach;
				}
			});
			if (plan.OwnTime)
			{
				session.MakeStaged(name);
				string first = session.Draft.Stages[0].Name;
				foreach (LookStage after in session.Draft.Stages.Skip(1).ToList())
				{
					session.RemoveStage(after.Name);
				}
				session.ChangeStage(first, st => st.Stop = "");
			}
			ExampleRecords.Add(root, plan.NotedAs, (ExampleKind.Look, session.Name));
			return session.Name;
		}

		/// <summary>The chime as one of the mod's sounds (its file copied into the mod's sources, then made a sound as the sounds panel's My own file makes one), played by an ability as it is used: the one asked for, else Power Up the mod has, else one made.</summary>
		private static void MakeSound(ExampleMaking making, string name, string soundFor, StudioContent content)
		{
			string root = making.ModRoot;
			string sound = SoundName(name, n => ModSoundGroups.Find(root, n) != null);
			string folder = ExampleArt.Copy(root, Folder(sound), "sounds/chime.wav");
			ModSoundGroups.Write(root, sound, new[] { Path.Combine(folder, "chime.wav") });
			string ability = !string.IsNullOrEmpty(soundFor) && AbilityFiles.List(root).Any(a => a.id == soundFor) ? soundFor : KeptBuff(root, content);
			AbilityEditor editor = AbilityEditor.Open(root, ability, null, GameHas);
			if (editor == null)
			{
				throw new ArgumentException(StudioText.Get("examples.problem.no_ability", ("id", ability)));
			}
			editor.SetSounds(sound, editor.Draft.HitSound);
			editor.Save();
			making.Sound = sound;
			making.AbilityId = ability;
			ExampleRecords.Add(root, Sound, (ExampleKind.Sound, sound));
		}

		/// <summary>The name an Example's thing gets in a mod unless another is typed: its usual name, numbered 2, 3, ... when the mod has a thing of its kind so named already (a character by its id or English name, an ability or a look by its name, a sound by its name), or another mod of its folder has one of that id (OtherMods: the Pixel Prototype's ProtoBlade makes an Example's Proto Blade "Proto Blade 2", ProtoBlade2).</summary>
		public static string FreeName(StudioExample example, string modRoot)
		{
			string usual = example.DefaultName;
			HashSet<string> taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			switch (example.Kind)
			{
				case ExampleKind.Character:
					foreach (string id in StudioMods.Read(modRoot)?.Characters ?? new string[0])
					{
						taken.Add(id);
						taken.Add(WorkbenchSession.Opened(modRoot, id)?.Draft.Name.InEnglish ?? id);
					}
					taken.UnionWith(OtherMods.CharacterIds(modRoot));
					break;
				case ExampleKind.Ability:
					taken.UnionWith(AbilityFiles.List(modRoot).Select(a => AbilityFiles.NameOf(modRoot, a.id, StudioText.Current.Code) ?? a.id));
					taken.UnionWith(OtherMods.AbilityIds(modRoot));
					break;
				case ExampleKind.Look:
					taken.UnionWith(LookFiles.List(modRoot).Select(l => LookFiles.Shown(modRoot, l.name)));
					taken.UnionWith(OtherMods.LookNames(modRoot));
					break;
				default:
					taken.UnionWith(ModSoundGroups.In(modRoot).Select(g => g.Name));
					break;
			}
			string free = usual;
			for (int n = 2; taken.Contains(free) || taken.Contains(free.Replace(" ", "")); n++)
			{
				free = usual + (example.Kind == ExampleKind.Sound ? "_" : " ") + n;
			}
			return free;
		}

		/// <summary>A sound's name from words: lower case, letters a to z, digits, _ and - only (others made _), numbered 2, 3, ... when taken; "chime" for none.</summary>
		public static string SoundName(string words, Func<string, bool> taken)
		{
			string name = new string((words ?? "").Trim().ToLowerInvariant().Select(c => c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == '-' ? c : '_').ToArray()).Trim('_');
			while (name.Contains("__"))
			{
				name = name.Replace("__", "_");
			}
			if (name.Length == 0 || ModSoundGroups.NameProblem(name) != null)
			{
				name = "chime";
			}
			string free = name;
			for (int n = 2; taken(free); n++)
			{
				free = name + "_" + n;
			}
			return free;
		}

		/// <summary>A new ability of the mod made from a kind's starting draft shaped as an Example wants, its AI the preset for what it does, its icon made from a picture of the art (copied into the mod's sources first), saved as the ability screen saves a new one (its name and the sentence's description in the language in use); its id.</summary>
		private static string NewAbility(string root, AbilityKind kind, string name, Action<AbilityDraft> shape, string icon, StudioContent content)
		{
			HashSet<string> mods = new HashSet<string>(AbilityFiles.List(root).Select(f => f.id).Concat(OtherMods.AbilityIds(root)));
			AbilityDraft draft = AbilityDraft.New(kind, AbilityFiles.IdFrom(name, id => mods.Contains(id) || GameHas(id)));
			shape(draft);
			draft.Fix();
			draft = AiAbility.With(draft, AiPresets.Make(AiPresets.For(draft), AiAbility.ModifierOf(draft)));
			string copied = ExampleArt.Copy(root, Folder(name), icon);
			string picture = Path.Combine(copied, Path.GetFileName(icon));
			ArtImage frame = ArtIcon.FirstFrame(picture, out string _);
			if (frame != null)
			{
				string iconName = IconPictureDialog.IconFor("example_" + draft.Id, content?.Catalogue.Abilities.Select(a => a.icon));
				ArtIcon.Write(root, iconName, ArtIcon.Square(frame));
				draft.Icon = iconName;
			}
			AbilityEditor editor = new AbilityEditor(root, draft, name, null, true, GameHas);
			return editor.Save();
		}

		/// <summary>Whether the game has an ability of an id.</summary>
		private static bool GameHas(string id)
		{
			return ContentCharacterSource.Game?.AbilityBehavior(id) != null;
		}

		/// <summary>A folder name for an Example's files in the mod's sources, from the name it was given.</summary>
		private static string Folder(string name)
		{
			string folder = new string((name ?? "").Trim().Select(c => char.IsLetterOrDigit(c) || c == '-' || c == '_' ? c : '-').ToArray()).Trim('-');
			return folder.Length == 0 ? "example" : folder;
		}
	}

	/// <summary>The Examples' words by key, each a key of its own (examples.&lt;key&gt;.title, .text, .gets, .name).</summary>
	public static class ExampleWords
	{
		/// <summary>An Example's title.</summary>
		public static string Title(string key)
		{
			switch (key)
			{
				case StudioExamples.MeleeHero: return StudioText.Get("examples.melee_hero.title");
				case StudioExamples.RangedHero: return StudioText.Get("examples.ranged_hero.title");
				case StudioExamples.MagicHero: return StudioText.Get("examples.magic_hero.title");
				case StudioExamples.Buff: return StudioText.Get("examples.buff.title");
				case StudioExamples.Area: return StudioText.Get("examples.area.title");
				case StudioExamples.Shot: return StudioText.Get("examples.shot.title");
				case StudioExamples.Effect: return StudioText.Get("examples.effect.title");
				case ExampleAdventures.MapKey: return StudioText.Get("examples.map.title");
				case ExampleAdventures.AdventureKey: return StudioText.Get("examples.adventure.title");
				case ExampleAdventures.AtlasKey: return StudioText.Get("examples.atlas.title");
				case ExampleThings.MarkerKey: return StudioText.Get("examples.marker.title");
				case ExampleThings.ComicKey: return StudioText.Get("examples.comic.title");
				case ExampleThings.ItemKey: return StudioText.Get("examples.item.title");
				case ExampleThings.LootKey: return StudioText.Get("examples.loot.title");
				case ExampleThings.AchievementKey: return StudioText.Get("examples.achievement.title");
				case ExampleQuests.QuestKey: return StudioText.Get("examples.quest.title");
				case ExampleFights.PlaceKey: return StudioText.Get("examples.place.title");
				case ExampleFights.WavesKey: return StudioText.Get("examples.fight_waves.title");
				case ExampleFights.CampKey: return StudioText.Get("examples.fight_camp.title");
				case ExampleFights.ParleyKey: return StudioText.Get("examples.fight_parley.title");
				case ExampleFights.RoomsKey: return StudioText.Get("examples.fight_rooms.title");
				default: return StudioText.Get("examples.sound.title");
			}
		}

		/// <summary>What an Example is, a line.</summary>
		public static string Text(string key)
		{
			switch (key)
			{
				case StudioExamples.MeleeHero: return StudioText.Get("examples.melee_hero.text");
				case StudioExamples.RangedHero: return StudioText.Get("examples.ranged_hero.text");
				case StudioExamples.MagicHero: return StudioText.Get("examples.magic_hero.text");
				case StudioExamples.Buff: return StudioText.Get("examples.buff.text");
				case StudioExamples.Area: return StudioText.Get("examples.area.text");
				case StudioExamples.Shot: return StudioText.Get("examples.shot.text");
				case StudioExamples.Effect: return StudioText.Get("examples.effect.text");
				default: return StudioText.Get("examples.sound.text");
			}
		}

		/// <summary>What an Example makes, its lines joined by line breaks.</summary>
		public static string Gets(string key)
		{
			switch (key)
			{
				case StudioExamples.MeleeHero: return StudioText.Get("examples.melee_hero.gets");
				case StudioExamples.RangedHero: return StudioText.Get("examples.ranged_hero.gets");
				case StudioExamples.MagicHero: return StudioText.Get("examples.magic_hero.gets");
				case StudioExamples.Buff: return StudioText.Get("examples.buff.gets");
				case StudioExamples.Area: return StudioText.Get("examples.area.gets");
				case StudioExamples.Shot: return StudioText.Get("examples.shot.gets");
				case StudioExamples.Effect: return StudioText.Get("examples.effect.gets");
				default: return StudioText.Get("examples.sound.gets");
			}
		}

		/// <summary>The name an Example's thing gets unless another is typed.</summary>
		public static string Name(string key)
		{
			switch (key)
			{
				case StudioExamples.MeleeHero: return StudioText.Get("examples.melee_hero.name");
				case StudioExamples.RangedHero: return StudioText.Get("examples.ranged_hero.name");
				case StudioExamples.MagicHero: return StudioText.Get("examples.magic_hero.name");
				case StudioExamples.Buff: return StudioText.Get("examples.buff.name");
				case StudioExamples.Area: return StudioText.Get("examples.area.name");
				case StudioExamples.Shot: return StudioText.Get("examples.shot.name");
				case StudioExamples.Effect: return StudioText.Get("examples.effect.name");
				default: return StudioText.Get("examples.sound.name");
			}
		}
	}
}
