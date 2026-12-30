using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Abilities;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The ability sentence screen (milestone 3, design B): the ability as one large sentence whose parts are chips (a click opens a popover of choices or a stepper; picking rewrites the sentence through the Abilities module and the changed chips pulse), "+ and then..." and each extra effect's take-out, its cooldown, cost and look lines (the look's chips pick the projectile and the effects from the game's and the mod's, or open the effects screen to make one from art, as particles or as a variant of the game's, and come back with it); under it the live stage (set up like a fight's start: the caster and three of the game's orcs to start, units moved, added and taken off on it, AbilitySentenceScreen.Stage; its reach tinted and its area from the Rules module's aim, a click on a hex or a unit aims there) with Play it (and Play after every change) casting it for real and playing it back with its look (its projectile flying, its effects at their points), Try in game under it (ShowInGameButton: aimed in a fight on the player's turn, else a quick test fight), then "What happened" in words; beside it (a column that scrolls when it doesn't fit) the mod's abilities by name over their kinds with New, and the skill card players read with the name, the icon, Rename, Change icon and Delete (asked first: its files go, and its place in the mod's characters' slots) and the checks with one-click fixes; Undo and Redo (Ctrl+Z, Ctrl+Shift+Z or Ctrl+Y) over the sentence view's changes; "How much" takes a number of one's own; the caster is the workbench character it was opened from (its unsaved unit read with the content), else the one last picked for the ability, else Gerald, and Tried by picks another (AbilitySentenceScreen.TriedBy); a healing ability's side starts hurt so the healing shows. An ability the sentence can't say shows its file read-only and is saved untouched. Save writes the ability and its texts into the mod and stays on it; leaving hands the id last saved to whoever opened the screen. While a game is connected each change goes to it at once (LiveChanges) and a note under the side list says what the game refreshed (LiveNote). Copying a game ability (its library, Changed from with Reset) is its ways-in part (AbilitySentenceScreen.WaysIn).</summary>
	public sealed partial class AbilitySentenceScreen : StudioPage, IModPage
	{
		/// <summary>How far the screen reaches past the page's usual margins on each side, in canvas units (it needs the room).</summary>
		public const float Wider = 110f;

		/// <summary>The side column's width.</summary>
		public const float ListWidth = 232f;

		/// <summary>The card column's width.</summary>
		public const float CardWidth = 316f;

		/// <summary>The height "What happened" keeps in the right column (its lines scroll past it, set a size smaller first), enough for a cast on one unit and the others untouched.</summary>
		public const float ReadoutHeight = 204f;

		private readonly string modRoot;

		private readonly string startId;

		private readonly string casterId;

		private string asked;

		private WorkbenchSession openedFrom;

		private WorkbenchSession loadedFor;

		private readonly Action<string> onSaved;

		private StudioApp app;

		private AbilityEditor editor;

		private AbilityLiveStage live;

		private HashSet<string> gameAbilities = new HashSet<string>();

		private CastRecord aim;

		private List<ReadoutLine> readout;

		private bool readoutPlaying;

		private bool replay = true;

		private bool askKind;

		private bool loading;

		private string loadProblem;

		private AbilityDraft drawn;

		private AbilityForm drawnForm;

		private List<LinePart> shownLines;

		private Popover popover;

		private int relayouts;


		private bool mayGrow = true;

		private ScrollRect readoutScroll;

		private float readoutSize = ReadoutSize;

		private bool readoutStale;

		/// <summary>A stepper popover's width (Ready again, Costs, a number), wide enough for its longest values in words between − and +, in canvas units.</summary>
		public const float StepperWidth = 470f;

		/// <summary>The text size of "What happened", when it has the room.</summary>
		public const float ReadoutSize = 18f;

		/// <summary>The smallest text "What happened" is set in to fit its box.</summary>
		public const float LeastReadoutSize = 15f;

		private string popoverKey;

		private ThemedButton saveButton;

		private RectTransform stageCard;

		private ScrollRect sentenceScroll;

		private float sentenceSize = SentenceView.TextSize;


		/// <summary>The least height the stage's card keeps, in canvas units.</summary>
		public const float StageLeast = 360f;

		/// <summary>The smallest text the sentence is set in to fit its room in long translations.</summary>
		public const float LeastSentenceSize = 16f;

		private RectTransform root;

		private RectTransform popLayer;

		private RectTransform sentenceBox;

		private RectTransform cardBox;

		private RectTransform checksBox;

		private RectTransform readoutBox;

		private RectTransform listBox;

		private TextMeshProUGUI cardName;

		private ThemedButton playButton;

		private RawImage picture;

		private readonly AbilityLiveSource liveSource;

		private ShowInGameButton tryInGame;

		private LiveNote liveNote;

		private bool advancedView;

		private AdvancedSession advanced;

		private AdvancedView advancedPanel;

		private bool flowView;

		private FlowView flowPanel;

		private readonly FlowState flow = new FlowState();

		private TextMeshProUGUI sentenceHeading;

		private TextMeshProUGUI openEntryName;

		private TextMeshProUGUI openEntryNote;

		private ThemedButton undoChip;

		private ThemedButton redoChip;

		private RectTransform legendBox;

		private bool legendHelps;

		private string lastSaved;

		private AbilityEditor opened;

		private string openedId;

		private string openedSaved;

		private bool sendingNew;

		private bool inQuickFight;

		/// <summary>Whether the screen was left for its quick fight (Quick fight), which plays the ability as it is now (its unsaved changes laid over the mod, a new one never saved too) until it comes back or goes elsewhere.</summary>
		public bool InQuickFight => inQuickFight;

		private ScrollRect sideScroll;

		private readonly KeptScrolls scrolls = new KeptScrolls();

		private AbilityEditor rightOf;

		private int sideBarRoom;

		/// <summary>The name the side list (the mod's abilities, then the side's other parts) is kept by while the screen is laid out again (KeptScrolls).</summary>
		public const string SideScroll = "side";

		/// <summary>The name the right column (readout, checks, card) is kept by while the screen is laid out again for the same ability.</summary>
		public const string RightScroll = "right";

		private RectTransform rightColumn;

		private RectTransform replayRow;

		private RectTransform entryToShow;

		private WorkbenchSession character;

		/// <summary>The mod's folder.</summary>
		public string ModRoot => modRoot;

		/// <summary>The id of the ability last saved on the screen this time (any of the mod's), or null.</summary>
		public string LastSaved => lastSaved;

		/// <summary>The id the ability the screen was opened for (the one asked for, or the new one it started) was saved as this time, handed back when the screen is left; null while it isn't saved. Other abilities saved, made or copied on the screen are never handed back, so a workbench slot keeps its ability.</summary>
		public string OpenedSaved => openedSaved;

		/// <summary>The workbench character the ability is tried by (the caster is its stand-in unit), or null.</summary>
		public WorkbenchSession Character => character;

		/// <summary>The height of the stage's card while the advanced view is shown (the rest of the column goes to the advanced view's tree and part).</summary>
		public const float AdvancedStageLeast = 350f;

		/// <summary>The height of the stage's card while the flow view is shown (lower than Advanced's, so its canvas of blocks has room while the stage plays), and the least the advanced view's gives way to when its heading needs the room (three views' chips in a long translation beside a docked card).</summary>
		public const float FlowStageLeast = 250f;

		/// <summary>The stage card's height in the advanced or flow view.</summary>
		private float BesideStage => flowView ? FlowStageLeast : AdvancedStageLeast;

		/// <summary>Whether the advanced view folds the stage away, so its tree and parts take the column's whole height (Taller parts; kept while the program runs).</summary>
		public static bool StageFolded { get; set; }

		/// <summary>Whether the screen opens in the advanced view whatever the ability (set before it is shown; an ability beyond the sentence opens there anyway).</summary>
		public bool StartsAdvanced { get; set; }

		/// <summary>Whether the advanced view is shown (else the sentence).</summary>
		public bool AdvancedShown => advancedView;

		/// <summary>The advanced view's state (null until the content is read).</summary>
		public AdvancedSession Advanced => advanced;

		/// <summary>The advanced view on the screen now, or null.</summary>
		public AdvancedView AdvancedPanel => advancedView ? advancedPanel : null;

		/// <summary>Whether the flow view (the ability as blocks, a mode of the advanced view) is shown.</summary>
		public bool FlowShown => advancedView && flowView;

		/// <summary>The flow view on the screen now, or null.</summary>
		public FlowView FlowPanel => FlowShown ? flowPanel : null;

		/// <summary>The flow view's state, kept across its layouts (its pan, zoom and last traced cast).</summary>
		public FlowState Flow => flow;

		/// <summary>The note on its live changes in the running game (shown while one is connected), or null before the screen is laid out.</summary>
		public LiveNote LiveInGame => liveNote;

		/// <summary>The screen for an ability of a mod (null: a new one), tried by a caster (null: Gerald); onSaved is given, when the screen is left, the id the ability it was opened for was saved as (OpenedSaved), or null when it wasn't.</summary>
		public AbilitySentenceScreen(string modFolder, string abilityId, string casterUnitId, Action<string> onSaved)
		{
			modRoot = modFolder;
			startId = abilityId;
			casterId = casterUnitId;
			asked = casterUnitId;
			this.onSaved = onSaved;
			askKind = abilityId == null;
			replay = PlayAfterChanges;
			liveSource = new AbilityLiveSource(this);
		}

		/// <summary>Whether Play after every change is ticked: the modder's choice, kept while the program runs, so the screen opened again plays (or doesn't) as it was left.</summary>
		public static bool PlayAfterChanges { get; set; } = true;

		/// <summary>Opens the screen in place of the page shown: an ability of a mod (null: a new one, started from a kind), tried by a caster (a unit id of the game or the mod, or a workbench character's stand-in unit; null or unknown: Gerald); onSaved is given, when the screen is left, the id the ability it was opened for was saved as, or null when it wasn't (whoever opened it shows itself again there).</summary>
		public static AbilitySentenceScreen Open(StudioApp app, string modFolder, string abilityId, string casterUnitId, Action<string> onSaved)
		{
			AbilitySentenceScreen screen = new AbilitySentenceScreen(modFolder, abilityId, casterUnitId, onSaved);
			app.Show(screen);
			return screen;
		}

		/// <summary>What the bar says: the ability's name.</summary>
		public override string Title => StudioText.Get("ability_screen.title", ("name", editor != null && !string.IsNullOrWhiteSpace(editor.Name) ? editor.Name : StudioText.Get("ability_screen.new.name")));

		/// <summary>The ability's state (null until the content is read).</summary>
		public AbilityEditor Editor => editor;

		/// <summary>The live stage (null until the content is read).</summary>
		public AbilityLiveStage Live => live;

		/// <summary>The last aim's record.</summary>
		public CastRecord Aimed => aim;

		/// <summary>What the readout says now.</summary>
		public IReadOnlyList<ReadoutLine> Readout => readout;

		/// <summary>Whether a change plays the ability again.</summary>
		public bool Replay
		{
			get => replay;
			set => replay = value;
		}

		/// <summary>Whether a cast is playing on the stage now.</summary>
		public bool Playing => readoutPlaying;

		/// <summary>The popover open now, or null.</summary>
		public Popover OpenPopover => popover != null && popover.Open ? popover : null;

		/// <summary>Lays the screen out: while the content is read, a line saying so (read on the next frame in Play mode, at once outside it); then the head, the side list, the sentence and stage in the middle and the card and checks on the right.</summary>
		public override void Build(RectTransform page, StudioApp app)
		{
			this.app = app;
			root = Ui.Stretch(Ui.Node("Ability sentence", page), -Wider, 0f, -Wider, 0f);
			AbilityScreenDriver driver = root.gameObject.AddComponent<AbilityScreenDriver>();
			driver.Gone = Gone;
			driver.Ticked = Tick;
			if (editor != null && live != null && live.Stage == null && Application.isPlaying)
			{
				Revive();
			}
			if (editor == null)
			{
				VerticalLayoutGroup wait = Ui.Column(root, 12f);
				Ui.Stretch((RectTransform)wait.transform);
				Ui.Text(wait.transform, loadProblem ?? StudioText.Get("ability_screen.stage.loading"), 28f, true, loadProblem != null ? "error" : "onBackground");
				if (loadProblem != null)
				{
					Ui.Button(wait.transform, StudioText.Get("ability_screen.back"), () => onSaved?.Invoke(null), ButtonKind.Plain);
					return;
				}
				if (!Application.isPlaying)
				{
					Setup();
					Clear(root);
				}
				else
				{
					if (!loading)
					{
						loading = true;
						driver.StartCoroutine(LoadThenShow());
					}
					return;
				}
			}
			Lay();
			if (askKind && Application.isPlaying)
			{
				askKind = false;
				app.ShowDialog(KindDialog());
			}
		}

		private IEnumerator LoadThenShow()
		{
			yield return null;
			try
			{
				Setup();
			}
			catch (Exception exception)
			{
				Debug.LogError("STUDIO_ABILITY_SCREEN the content couldn't be read: " + exception);
				loadProblem = StudioText.Get("ability_screen.stage.broken", ("why", exception.Message));
			}
			loading = false;
			if (app != null && app.Page == this)
			{
				app.Show(this);
			}
		}

		/// <summary>Reads the content (the mod's folder over the game's), the caster, the ability (or a new strike) and sets the fight up, drawn on the stage in Play mode; with Play after every change on, the ability opened is played as another one opened is (at once without a stage, else once its stage is shown and framed on its units: FirstPlay), but not a new one waiting for its kind.</summary>
		public void Setup()
		{
			System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
			openedFrom = CharacterOf(modRoot, casterId);
			character = openedFrom;
			string unit = casterId;
			TriedByChoice kept = casterId == null && startId != null ? TriedBy.Remembered(modRoot, startId) ?? TriedBy.Having(modRoot, startId) : null;
			if (kept != null)
			{
				character = kept.Session;
				unit = kept.Unit;
			}
			loadedFor = character;
			live = AbilityLiveStage.Load(modRoot, null, character?.Edits());
			live.StatusNamed = OwnStatusName;
			gameAbilities = new HashSet<string>(live.Content.Catalogue.Abilities.Where(a => a.mod == null).Select(a => a.id));
			AbilityCaster caster = live.CasterFor(unit ?? AbilityCaster.Gerald);
			if (character != null && caster.UnitId == unit)
			{
				caster.Name = WorkbenchPage.NameOf(character);
			}
			AbilityEditor made = startId != null ? AbilityEditor.Open(modRoot, startId, caster, gameAbilities.Contains) : null;
			editor = made ?? AbilityEditor.New(modRoot, AbilityKind.Strike, StudioText.Get("ability_screen.new.name"), caster, gameAbilities.Contains);
			opened = editor;
			openedId = made != null ? made.Draft.Id : null;
			editor.Changed += Edited;
			WatchGameChecks();
			editor.LookExists = LookExists;
			WireKinds();
			WireBody();
			editor.Stats = StatNames();
			string remembered = startId != null && !askKind ? StudioSettings.AbilityView : null;
			advancedView = editor.Advanced || StartsAdvanced || remembered == StudioSettings.ViewAdvanced || remembered == StudioSettings.ViewFlow;
			flowView = remembered == StudioSettings.ViewFlow && !StartsAdvanced;
			advanced = new AdvancedSession(editor, OtherAbility, AdvancedSession.ModifiersOf(modRoot)) { Content = () => live?.Content, MakeLook = MakeLook, ScriptsChanged = files => live?.Changed(files) };
			LiveSources.Add(liveSource);
			live.MakeBoard(caster);
			live.EncounterFramed = true;
			live.BarsAtRest = true;
			UseKeptSetup();
			live.Show(caster);
			bool playNow = replay && !askKind;
			Recast(playNow && live.Stage == null);
			firstPlay = playNow && live.Stage != null;
			firstPlayFrom = -1;
			app?.LinkBar?.Say("", false);
			Debug.Log("STUDIO_ABILITY_SCREEN ready in " + watch.Elapsed.TotalMilliseconds.ToString("F0") + " ms: " + editor.Draft.Id + " by " + caster.UnitId + (live.Stage != null ? ", on the stage" : "") + "; content " + live.Content.Times);
		}

		/// <summary>Uses another ability (picked in the list, or made new): the fight aimed for it, the screen laid out again; with Play after every change on, played as the first one opened is (FirstPlay: once its units, made again, stand drawn on the stage, so neither its effects nor its numbers show over empty hexes).</summary>
		public void UseEditor(AbilityEditor next)
		{
			if (next == null)
			{
				return;
			}
			if (editor != null)
			{
				editor.Changed -= Edited;
				editor.GameChecked -= GameChecked;
				editor.StopGameChecks();
			}
			editor = next;
			sendingNew = false;
			editor.Changed += Edited;
			WatchGameChecks();
			editor.LookExists = LookExists;
			WireKinds();
			WireBody();
			editor.Stats = StatNames();
			advancedView |= editor.Advanced;
			advanced?.Use(editor);
			LiveSources.Change(liveSource);
			shownLines = null;
			sentenceSize = SentenceView.TextSize;
			app?.LinkBar?.Say("", false);
			ClosePopover();
			UseRemembered();
			UseKeptSetup();
			live.Sync();
			live.KnowAnimations(editor.Caster);
			live.Frame(false);
			drawn = null;
			bool wait = replay && live.Stage != null;
			Recast(replay && !wait);
			firstPlay = wait;
			firstPlayFrom = -1;
			if (app != null)
			{
				app.Show(this);
			}
		}

		/// <summary>The stat names a unit can have for the checks: the game's and its content's units' (GameStats.Of), and those the mod's abilities set; null (the game's own) when that can't be read.</summary>
		private IReadOnlyCollection<string> StatNames()
		{
			try
			{
				HashSet<string> names = new HashSet<string>(Lokr.Studio.Abilities.Advanced.GameStats.Of(live?.Content), StringComparer.Ordinal);
				names.UnionWith(Lokr.Studio.Abilities.Advanced.GameStats.SetIn(modRoot));
				return names;
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogWarning("STUDIO_ABILITY_SCREEN the stat names couldn't be read: " + exception.Message);
				return null;
			}
		}

		/// <summary>Back on the screen after another page (the effects screen, for a look made from art): the stage drawn again, the content read again for looks made meanwhile, the ability followed again, aimed where it was; a cast cut short by leaving (its stage taken away) no longer counts as playing, so "What happened" and the aim's tints come back.</summary>
		private void Revive()
		{
			editor.Changed -= Edited;
			editor.Changed += Edited;
			WatchGameChecks();
			LiveSources.Add(liveSource);
			inQuickFight = false;
			readoutPlaying = false;
			firstPlay = false;
			live.Show(editor.Caster);
			Recast(false);
		}

		/// <summary>The caster's unsaved unit file when it is a workbench character's stand-in (so the effects screen's stage draws that character), else null.</summary>
		private IReadOnlyDictionary<string, string> CasterFiles()
		{
			string unit = editor?.Caster?.UnitId;
			WorkbenchSession of = character != null && character.CastUnit == unit ? character : CharacterOf(modRoot, unit);
			if (of == null)
			{
				return null;
			}
			string unitFile = WorkbenchPreview.FilePath(of.ModRoot);
			return of.Edits().Where(e => e.Key == unitFile).ToDictionary(e => e.Key, e => e.Value);
		}

		/// <summary>The workbench character of a mod whose stand-in unit (WorkbenchPreview) a caster id is, open this session, or null (another unit, or none open).</summary>
		public static WorkbenchSession CharacterOf(string modRoot, string casterUnit)
		{
			if (!WorkbenchPreview.IsPreview(casterUnit))
			{
				return null;
			}
			return LiveSources.Of(modRoot).OfType<WorkbenchSession>().FirstOrDefault(s => s.CastUnit == casterUnit);
		}

		/// <summary>Whether the game or a mod (in the screen's content) has a look of a kind and name: an effect the game lists or a mod's sprite effect, particle effect or variant; a projectile the game has or a mod's.</summary>
		private bool LookExists(Lokr.Studio.Effects.LookKind kind, string name)
		{
			if (live == null)
			{
				return true;
			}
			try
			{
				bool game = kind == Lokr.Studio.Effects.LookKind.Projectile ? Lokr.Studio.Effects.GameLooks.IsGameProjectile(name) : Lokr.Studio.Effects.GameLooks.Effects().Contains(name, StringComparer.OrdinalIgnoreCase);
				if (game)
				{
					return true;
				}
				using (live.Content.Use())
				{
					return Lokr.Studio.Effects.GameLooks.ModLooks().Concat(Lokr.Studio.Effects.GameLooks.BundleLooks()).Any(l => l.Kind == kind && string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase));
				}
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogWarning("STUDIO_ABILITY_SCREEN the looks couldn't be listed: " + exception.Message);
				return true;
			}
		}

		/// <summary>Opens the look picker under a look chip (the projectile, the cast effect, the hit effect): the mods' and the game's of that kind, None for an effect, and ways to make a new one (from art, a particle effect, a variant of the game's) or to change the mod's one picked, each opening the effects screen and coming back here with it.</summary>
		private void PickLook(LinePart part, RectTransform chip)
		{
			ExtraField field = part.Extra.Field;
			Lokr.Studio.Effects.LookKind kind = field == ExtraField.Projectile ? Lokr.Studio.Effects.LookKind.Projectile : Lokr.Studio.Effects.LookKind.Effect;
			string current = part.Extra.Value as string;
			List<(string, Action)> extras = new List<(string, Action)>
			{
				((kind == Lokr.Studio.Effects.LookKind.Projectile ? StudioText.Get("effects.picker.new_projectile") : StudioText.Get("effects.picker.new_effect")), () => ToEffects(field, null, kind, Lokr.Studio.Effects.LookForm.Sprite))
			};
			if (kind == Lokr.Studio.Effects.LookKind.Effect)
			{
				extras.Add((StudioText.Get("effects.picker.new_particles"), () => ToEffects(field, null, kind, Lokr.Studio.Effects.LookForm.Particles)));
			}
			extras.Add(((kind == Lokr.Studio.Effects.LookKind.Projectile ? StudioText.Get("effects.picker.new_variant_projectile") : StudioText.Get("effects.picker.new_variant_effect")), () => ToEffects(field, null, kind, Lokr.Studio.Effects.LookForm.Variant)));
			if (!string.IsNullOrEmpty(current) && Lokr.Studio.Effects.LookFiles.Has(modRoot, current) || !string.IsNullOrEmpty(current) && (Lokr.Studio.Effects.ParticleFiles.LoadParticles(modRoot, current) != null || Lokr.Studio.Effects.ParticleFiles.LoadVariant(modRoot, current) != null))
			{
				extras.Insert(0, (StudioText.Get("effects.picker.change", ("name", Lokr.Studio.Effects.LookFiles.Shown(modRoot, current))), () => ToEffects(field, current, kind, Lokr.Studio.Effects.LookForm.Sprite)));
			}
			popover = LookPicker.Show(popLayer, chip, Ask(part), kind, current, live?.Content, false, kind == Lokr.Studio.Effects.LookKind.Effect, false, picked => editor.SetLook(field, picked), extras);
		}

		/// <summary>Goes to the effects screen for a look (one of the mod's by name, or a new one made from art, as a particle effect or as a variant) and comes back here with what was used, the content read again for its files.</summary>
		public void ToEffects(ExtraField field, string name, Lokr.Studio.Effects.LookKind kind, Lokr.Studio.Effects.LookForm form)
		{
			ClosePopover();
			if (app == null)
			{
				return;
			}
			EffectsScreen.Open(app, modRoot, name, editor.Caster.UnitId, used =>
			{
				try
				{
					live.Content.Reload(new[] { System.IO.Path.Combine(modRoot, "assets", "scenario") });
					Lokr.Studio.Effects.GameLooks.Forget(live.Content);
				}
				catch (Exception exception) when (!(exception is OutOfMemoryException))
				{
					Debug.LogWarning("STUDIO_ABILITY_SCREEN the content couldn't be read again: " + exception.Message);
				}
				app.Show(this);
				if (used != null && !editor.Advanced)
				{
					editor.SetLook(field, used);
				}
			}, name == null ? kind : (Lokr.Studio.Effects.LookKind?)null, NameOrNew(), form, CasterFiles(), editor.Caster.Name);
		}

		/// <summary>Goes to the effects screen for the advanced view's look picker (a new look of a kind made from art, as a particle effect or as a variant, or the mod's look of a name to change) and comes back here with the name used given to used, the content read again for its files.</summary>
		private void MakeLook(Lokr.Studio.Effects.LookKind kind, Lokr.Studio.Effects.LookForm form, string name, Action<string> used)
		{
			ClosePopover();
			if (app == null)
			{
				return;
			}
			EffectsScreen.Open(app, modRoot, name, editor.Caster.UnitId, made =>
			{
				try
				{
					live.Content.Reload(new[] { System.IO.Path.Combine(modRoot, "assets", "scenario") });
					Lokr.Studio.Effects.GameLooks.Forget(live.Content);
				}
				catch (Exception exception) when (!(exception is OutOfMemoryException))
				{
					Debug.LogWarning("STUDIO_ABILITY_SCREEN the content couldn't be read again: " + exception.Message);
				}
				app.Show(this);
				if (made != null)
				{
					used?.Invoke(made);
				}
			}, name == null ? kind : (Lokr.Studio.Effects.LookKind?)null, NameOrNew(), form, CasterFiles(), editor.Caster.Name);
		}

		/// <summary>The layout itself.</summary>
		private void Lay()
		{
			popLayer = Ui.Stretch(Ui.Node("Popovers", root));
			HorizontalLayoutGroup body = Ui.Row(root, 14f);
			Ui.Stretch((RectTransform)body.transform);
			body.childAlignment = TextAnchor.UpperLeft;
			body.childForceExpandHeight = true;
			VerticalLayoutGroup side = Ui.Column(body.transform, 10f, null, "Side");
			Ui.Size(side, ListWidth, flexibleWidth: 0f).minWidth = ListWidth;
			sidePanel = (RectTransform)side.transform;
			sideStrip = null;
			sideFolded = false;
			side.childForceExpandHeight = false;
			UiAnchors.Register("page.back", Ui.Button(side.transform, StudioText.Get("ability_screen.back"), Back, ButtonKind.Plain));
			sideScroll = Ui.List(side.transform, out RectTransform sideColumn, 10f);
			sideScroll.name = "Side list";
			sideScroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
			sideColumn.GetComponent<VerticalLayoutGroup>().padding.right = sideBarRoom;
			Ui.Size(sideScroll, flexibleHeight: 1f);
			listBox = (RectTransform)Ui.Card(sideColumn, Ui.Pad(14, 14, 14, 14), 8f).transform;
			FillList();
			CopiedFromBar(sideColumn);
			UiAnchors.Register("ability.sounds", Ui.Button(sideColumn, StudioText.Get("sounds.open"), () => OpenSounds(), ButtonKind.Plain)).name = "Sounds";
			UiAnchors.Register("ability.words", Ui.Button(sideColumn, StudioText.Get("words.open"), () => OpenWords(null), ButtonKind.Plain)).name = "Words";
			WritingSwitch.Build(sideColumn, app, modRoot, 44f, ListWidth - 28f);
			Ui.Text(sideColumn, CasterNote(), 18f, false, "onBackground");
			triedByButton = UiAnchors.Register("ability.tried_by", SentenceView.WrapChip(sideColumn, StudioText.Get("ability_screen.tried_by.button"), "text", PickCaster, 19f, true));
			triedByButton.name = "Tried by";
			liveNote = LiveNote.Build(sideColumn, app, modRoot, id => WorkbenchPage.LiveName(modRoot, live?.Content, id), id => WorkbenchSession.Having(modRoot, id)?.RosterNews() ?? LiveRosterNews.Updated, () => editor == null ? null : NameOrNew(), true);
			AiAbilityCard.Build(sideColumn, app, this);
			VerticalLayoutGroup middle = Ui.Column(body.transform, 12f, null, "Middle");
			Ui.Size(middle, flexibleWidth: 1f);
			middlePanel = (RectTransform)middle.transform;
			sentenceBox = UiAnchors.Register("ability.sentence", (RectTransform)Ui.Card(middle.transform, Ui.Pad(22, 22, 16, 16), 8f).transform);
			FillSentence(null);
			LayStage(middle.transform);
			stageCard.gameObject.SetActive(!(advancedView && StageFolded));
			VerticalLayoutGroup right = Ui.Column(body.transform, 12f, null, "Right");
			Ui.Size(right, CardWidth, flexibleWidth: 0f).minWidth = CardWidth;
			right.childForceExpandHeight = false;
			rightColumn = (RectTransform)right.transform;
			rightStrip = null;
			rightFolded = false;
			saveButton = UiAnchors.Register("ability.save", Ui.WhyDisabled(Ui.Button(right.transform, StudioText.Get("ability_screen.save"), Save, ButtonKind.Primary), () => StudioText.Get("common.nothing_to_save")));
			LayPlay(right.transform);
			ScrollRect scroll = Ui.List(right.transform, out RectTransform column, 12f);
			Ui.Size(scroll, flexibleHeight: 1f);
			scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
			column.GetComponent<VerticalLayoutGroup>().padding = Ui.Pad(0, SideBarRoom, 0, 6);
			readoutBox = UiAnchors.Register("ability.readout", (RectTransform)Ui.Card(column, Ui.Pad(16, 14, 12, 12), 4f, "input").transform);
			LayoutElement readoutRoom = Ui.Size(readoutBox);
			readoutRoom.minHeight = readoutRoom.preferredHeight = ReadoutHeight;
			readoutBox.gameObject.AddComponent<RectMask2D>();
			FillReadout();
			tryInGame = ShowInGameButton.ForAbility(column, app, () => ShowInGame.Of(editor, live?.Content, character, live?.LastAim), ReadyForTheGame);
			checksBox = (RectTransform)Ui.Card(column, Ui.Pad(18, 18, 14, 18), 8f).transform;
			FillChecks();
			cardBox = UiAnchors.Register("ability.card", (RectTransform)Ui.Card(column, Ui.Pad(18, 18, 14, 18), 8f).transform);
			FillCard();
			popLayer.SetAsLastSibling();
			FoldSide();
			Refresh();
			Relayout();
			FitSentence(true);
			scrolls.Keep(SideScroll, sideScroll);
			if (rightOf != editor)
			{
				scrolls.Forget(RightScroll);
				rightOf = editor;
			}
			scrolls.Keep(RightScroll, scroll);
		}

		/// <summary>Lays the screen out again now and over the next frames (a text's height can come out wrong the frame it is made, as the font's letters are added).</summary>
		private void Relayout()
		{
			if (root == null)
			{
				return;
			}
			LayoutRebuilder.ForceRebuildLayoutImmediate(root);
			relayouts = 3;
		}

		/// <summary>Each frame: Ctrl+Z (Undo) and Ctrl+Shift+Z or Ctrl+Y (Redo) in the sentence view, the layout marked for building again while Relayout asks.</summary>
		private void Tick()
		{
			Keys();
			FitSentence();
			FitStageTexture();
			live?.RestBars();
			FirstPlay();
			NoteTick();
			RoomForSideBar();
			ReleaseChecks();
			PollScripts();
			if (entryToShow != null && relayouts == 0 && scrolls.Show(SideScroll, entryToShow))
			{
				entryToShow = null;
			}
			if (readoutStale && relayouts == 0)
			{
				readoutStale = false;
				FitReadout();
			}
			if (relayouts > 0 && root != null)
			{
				relayouts--;
				LayoutRebuilder.MarkLayoutForRebuild(root);
				foreach (LayoutGroup group in root.GetComponentsInChildren<LayoutGroup>())
				{
					LayoutRebuilder.MarkLayoutForRebuild((RectTransform)group.transform);
				}
				if (relayouts == 0)
				{
					FoldSideLaidOut();
				}
			}
		}

		/// <summary>Ctrl+Z undoes the last change of the ability and Ctrl+Shift+Z or Ctrl+Y does it again (one history, AbilityEditor's: the sentence's changes, the advanced view's, the flow view's and the checks' fixes), in every view; in the advanced view Ctrl+C copies the action picked and Ctrl+V pastes after it (or last in the list picked), in the flow view the block or stack picked (FlowView.CopyPicked, PastePicked), and Delete deletes the flow's block picked; while nothing is typed into, no popover or dialog is open and the file picker doesn't hold the keys.</summary>
		private void Keys()
		{
			if (!Application.isPlaying || editor == null || app == null || app.Page != this || app.Dialog != null || FilePicker.HoldsKeys)
			{
				return;
			}
			GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
			TMP_InputField typing = selected != null ? selected.GetComponent<TMP_InputField>() : null;
			if (typing != null && typing.isFocused)
			{
				return;
			}
			bool control = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) || Input.GetKey(KeyCode.LeftCommand) || Input.GetKey(KeyCode.RightCommand);
			if (!control)
			{
				if (FlowShown && flowPanel != null && OpenPopover == null && Input.GetKeyDown(KeyCode.Delete))
				{
					flowPanel.DeletePicked();
				}
				return;
			}
			bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
			if (Input.GetKeyDown(KeyCode.Z))
			{
				if (shift)
				{
					Redo();
				}
				else
				{
					Undo();
				}
			}
			else if (Input.GetKeyDown(KeyCode.Y))
			{
				Redo();
			}
			else if (advancedView && advancedPanel != null && Input.GetKeyDown(KeyCode.C))
			{
				advancedPanel.CopyPicked();
			}
			else if (advancedView && advancedPanel != null && Input.GetKeyDown(KeyCode.V))
			{
				advancedPanel.PastePicked();
			}
			else if (FlowShown && flowPanel != null && Input.GetKeyDown(KeyCode.C))
			{
				flowPanel.CopyPicked();
			}
			else if (FlowShown && flowPanel != null && Input.GetKeyDown(KeyCode.V))
			{
				flowPanel.PastePicked();
			}
		}

		/// <summary>Goes back one change of the ability from the advanced view (its Undo, also the read-only sentence's of an ability beyond the sentence): the editor's history, as the sentence view's Undo; an open Sounds or Words panel shows the ability as it is then.</summary>
		public void AdvancedUndo()
		{
			ClosePopover();
			advanced?.Undo();
			RefillPanels();
		}

		/// <summary>Goes back one change of the ability (the sentence view's Undo); an open Sounds or Words panel shows the ability as it is then.</summary>
		public void Undo()
		{
			ClosePopover();
			editor?.Undo();
			RefillPanels();
		}

		/// <summary>Does the last change undone again (the sentence view's Redo); an open Sounds or Words panel shows the ability as it is then.</summary>
		public void Redo()
		{
			ClosePopover();
			editor?.Redo();
			RefillPanels();
		}

		/// <summary>Lays the panels docked over the screen (Sounds, Words) out again from the ability as it is now, keeping where each was scrolled to (after Undo or Redo, which change it from outside them).</summary>
		private void RefillPanels()
		{
			if (root == null)
			{
				return;
			}
			foreach (DockedPanel open in root.GetComponentsInChildren<DockedPanel>())
			{
				open.Refill();
			}
		}

		/// <summary>Sets the sentence a size smaller when its lines don't fit their room (long translations), and a size larger when the stage has room to give, so no line is cut off and nothing needs scrolling while it can be helped.</summary>
		private void FitSentence(bool now = false)
		{
			for (int step = 0; step < 4; step++)
			{
				if (sentenceScroll == null || sentenceScroll.content == null || sentenceScroll.viewport == null || stageCard == null || relayouts > 0 && !now)
				{
					return;
				}
				float wanted = sentenceScroll.content.rect.height;
				float room = sentenceScroll.viewport.rect.height;
				float spare = stageCard.rect.height - StageLeast;
				if (wanted > room + 1f && sentenceSize > LeastSentenceSize)
				{
					sentenceSize -= 2f;
					mayGrow = false;
				}
				else if (mayGrow && sentenceSize < SentenceView.TextSize && wanted * 3f / sentenceSize + 24f < spare)
				{
					sentenceSize += 2f;
				}
				else
				{
					return;
				}
				FillSentence(null);
				LayoutRebuilder.ForceRebuildLayoutImmediate(root);
			}
			Relayout();
		}

		/// <summary>Sets "What happened" a size smaller (down to LeastReadoutSize) while its lines don't fit its box, on the lines there are (so its list keeps its place and scrollbar), worked out at once; past that it scrolls.</summary>
		private void FitReadout()
		{
			for (int step = 0; step < 4; step++)
			{
				if (readoutScroll == null || readoutScroll.content == null || readoutScroll.viewport == null || readoutSize <= LeastReadoutSize)
				{
					return;
				}
				LayoutRebuilder.ForceRebuildLayoutImmediate(readoutBox);
				if (readoutScroll.content.rect.height <= readoutScroll.viewport.rect.height - 2f)
				{
					return;
				}
				readoutSize -= 1f;
				foreach (TextMeshProUGUI text in readoutScroll.content.GetComponentsInChildren<TextMeshProUGUI>())
				{
					text.fontSize = readoutSize;
				}
			}
		}

		/// <summary>Who tries the ability, as the side says it (and that Gerald stands in for a caster the content hasn't).</summary>
		private string CasterNote()
		{
			string note = StudioText.Get("ability_screen.caster_note", ("caster", editor.Caster.Name));
			if (asked != null && editor.Caster.UnitId != asked)
			{
				note = StudioText.Get("ability_screen.caster_missing", ("caster", editor.Caster.Name));
			}
			return note;
		}

		/// <summary>The stage's card in the middle column: the board across the column's whole width (framed to fill it) with its legend under it; Play it, Quick fight, Play after every change, What happened and Try in game are in the right column (LayPlay), so the board gets the column's width.</summary>
		private void LayStage(Transform parent)
		{
			VerticalLayoutGroup card = Ui.Card(parent, Ui.Pad(12, 12, 10, 10), 6f);
			stageCard = UiAnchors.Register("ability.stage", (RectTransform)card.transform);
			LayoutElement cardSize = Ui.Size(card, flexibleHeight: advancedView ? 0f : 1f);
			cardSize.minHeight = advancedView ? FlowStageLeast : StageLeast;
			cardSize.preferredHeight = advancedView ? BesideStage : -1f;
			VerticalLayoutGroup left = Ui.Column(card.transform, 6f, null, "Stage side");
			Ui.Size(left, flexibleWidth: 1f, flexibleHeight: 1f);
			RectTransform frame = Ui.Node("Stage frame", left.transform);
			Ui.Size(frame, flexibleWidth: 1f, flexibleHeight: 1f);
			Image backdrop = frame.gameObject.AddComponent<Image>();
			backdrop.color = StudioStage.Background;
			frame.gameObject.AddComponent<RectMask2D>();
			picture = Ui.Node("Stage", frame).gameObject.AddComponent<RawImage>();
			Ui.Stretch(picture.rectTransform);
			picture.texture = live.Stage != null ? live.Stage.Texture : null;
			picture.color = live.Stage != null ? Color.white : StudioStage.Background;
			BuildEncounter(picture);
			if (live.Stage == null)
			{
				TextMeshProUGUI none = Ui.Text(frame, StudioText.Get("ability_screen.stage.none"), 20f, false, "onBackgroundMuted", TextAlignmentOptions.Center);
				Ui.Stretch(none.rectTransform, 20f, 20f, 20f, 20f);
			}
			FlowLayout legend = SentenceView.Flow(left.transform, "Legend");
			legend.wordGap = 12f;
			legend.lineGap = 2f;
			legendBox = (RectTransform)legend.transform;
			FillLegend();
		}

		/// <summary>Play it and Quick fight, then Play after every change, under Save in the right column, kept in sight over a Words or Sounds panel (which opens under them: PanelTop).</summary>
		private void LayPlay(Transform parent)
		{
			FlowLayout plays = SentenceView.Flow(parent, "Play row");
			plays.wordGap = 10f;
			plays.lineGap = 10f;
			playButton = UiAnchors.Register("ability.play", Ui.Button(plays.transform, StudioText.Get("ability_screen.stage.play_again"), Play, ButtonKind.Go));
			LayoutElement playSize = playButton.GetComponent<LayoutElement>();
			playSize.minWidth = playSize.preferredWidth = Mathf.Min(CardWidth, Mathf.Max(playButton.label.preferredWidth, playButton.label.GetPreferredValues(StudioText.Get("ability_screen.stage.play")).x) + 40f);
			playSize.minHeight = playSize.preferredHeight = ShowInGameButton.ButtonLeast;
			UiAnchors.Register("ability.quick_fight", WorkbenchUi.Small(plays.transform, StudioText.Get("quick_fight.open"), QuickFight, ButtonKind.Plain, 0f, ShowInGameButton.TryHeight)).name = "Quick fight";
			replayRow = Toggle(parent, StudioText.Get("ability_screen.stage.replay"), replay, on =>
			{
				replay = on;
				PlayAfterChanges = on;
			});
		}

		/// <summary>How far below the screen's top a Words or Sounds panel starts: under Play after every change, so Play it and Quick fight stay in reach while it is open.</summary>
		public float PanelTop()
		{
			if (root == null || replayRow == null || replayRow.rect.height <= 0f)
			{
				return DockedPanel.AbilityPanelTop;
			}
			Vector3[] corners = new Vector3[4];
			replayRow.GetWorldCorners(corners);
			float bottom = root.InverseTransformPoint(corners[0]).y;
			return Mathf.Max(DockedPanel.AbilityPanelTop, root.rect.yMax - bottom + 12f);
		}

		/// <summary>The stage's legend under it: the caster's reach, then what an ability hitting hits and is aimed at, or what one helping helps (green, as the stage tints it), out of reach, and the aim's hint (or what the stage said last: ShowStageNote); laid again when the aim turns from hitting to helping. Play it and Play after every change are in the right column.</summary>
		private void FillLegend()
		{
			if (legendBox == null)
			{
				return;
			}
			Clear(legendBox);
			legendHelps = aim != null && aim.positive;
			Legend(legendBox, "reach", StudioText.Get("ability_screen.stage.legend_reach", ("caster", editor.Caster.Name)));
			if (legendHelps)
			{
				Legend(legendBox, "ok", StudioText.Get("ability_screen.stage.legend_helps"));
			}
			else
			{
				Legend(legendBox, "area", StudioText.Get("ability_screen.stage.legend_area"));
				Legend(legendBox, "target", StudioText.Get("ability_screen.stage.legend_target"));
			}
			Legend(legendBox, "error", StudioText.Get("ability_screen.stage.legend_unreachable"));
			legendHint = Legend(legendBox, null, StudioText.Get("ability_screen.stage.aim_hint"));
			ShowStageNote();
		}

		/// <summary>The legend laid again when the aim turned from hitting to helping or back.</summary>
		private void RefreshLegend()
		{
			if (legendBox != null && legendHelps != (aim != null && aim.positive))
			{
				FillLegend();
			}
		}

		/// <summary>One entry of the stage's legend: a swatch of a theme colour (none: a hint alone) and its words.</summary>
		private static TextMeshProUGUI Legend(Transform parent, string color, string words)
		{
			HorizontalLayoutGroup entry = Ui.Row(parent, 6f);
			entry.childForceExpandWidth = false;
			if (color != null)
			{
				Image swatch = Ui.Fill(entry.transform, color, 1f, "Swatch");
				Ui.Size(swatch, 16f, 16f);
			}
			TextMeshProUGUI text = Ui.Text(entry.transform, words, 16f, false, "muted", TextAlignmentOptions.MidlineLeft);
			text.enableWordWrapping = false;
			return text;
		}

		/// <summary>A checkbox of the theme's pictures with a label (wrapping beside it in long translations), calling changed when clicked; returns its row.</summary>
		private static RectTransform Toggle(Transform parent, string label, bool on, Action<bool> changed)
		{
			HorizontalLayoutGroup row = Ui.Row(parent, 8f);
			row.childAlignment = TextAnchor.MiddleLeft;
			row.childForceExpandWidth = false;
			Image box = Ui.Image(row.transform, on ? "check_on" : "check_off", null, "Check");
			LayoutElement boxSize = Ui.Size(box, 26f, 26f);
			boxSize.minWidth = boxSize.minHeight = 26f;
			TextMeshProUGUI text = Ui.Text(row.transform, label, 16f, false, "text", TextAlignmentOptions.MidlineLeft);
			Ui.Size(text, flexibleWidth: 1f);
			bool state = on;
			Button button = row.gameObject.AddComponent<Button>();
			button.transition = Selectable.Transition.None;
			Image catcher = row.gameObject.AddComponent<Image>();
			catcher.color = Color.clear;
			button.targetGraphic = catcher;
			button.onClick.AddListener(() =>
			{
				state = !state;
				box.sprite = StudioTheme.Current.SpriteOf(state ? "check_on" : "check_off");
				StudioSound.Play("switch");
				changed(state);
			});
			return (RectTransform)row.transform;
		}

		/// <summary>The whole of the ability's lines, in order: the sentence, the cooldown and cost, the look.</summary>
		private List<LinePart> AllLines()
		{
			return editor.Advanced ? new List<LinePart>() : editor.Sentence().Concat(editor.Timing()).Concat(editor.Look()).ToList();
		}

		/// <summary>The sentence block: its heading (the hint under the ability's name, Undo, Redo and the views beside them while the hint fits on one line there, else under them at the right, so a long translation isn't squeezed into a narrow column), then the sentence, "+ and then...", the cooldown and cost line and the look line as flowing lines of chips (the changed ones pulsing); for an advanced ability its description, the note that it is edited as a file and the file read-only.</summary>
		private void FillSentence(ICollection<string> pulse)
		{
			advancedPanel?.KeepScroll();
			Clear(sentenceBox);
			if (advancedView && !editor.Advanced)
			{
				UiAnchors.Forget("ability.sentence");
			}
			else
			{
				UiAnchors.Register("ability.sentence", sentenceBox);
			}
			Ui.Size(sentenceBox.GetComponent<Image>(), flexibleHeight: advancedView ? 2f : -1f).minHeight = -1f;
			if (stageCard != null)
			{
				LayoutElement stageSize = stageCard.GetComponent<LayoutElement>();
				stageSize.minHeight = advancedView ? FlowStageLeast : StageLeast;
				stageSize.preferredHeight = advancedView ? BesideStage : -1f;
				stageSize.flexibleHeight = advancedView ? 0f : 1f;
				stageCard.gameObject.SetActive(!(advancedView && StageFolded));
			}
			bool hinted = !advancedView && !editor.Advanced;
			Transform headParent;
			SideOrUnder headSide = null;
			if (hinted)
			{
				headSide = SideOrUnder.Make(sentenceBox, 10f, 6f, "Heading row");
				headSide.underRight = true;
				headParent = headSide.transform;
			}
			else
			{
				HorizontalLayoutGroup headRow = Ui.Row(sentenceBox, 10f, null, "Heading row");
				headRow.childAlignment = TextAnchor.UpperLeft;
				NoSqueeze.On(headRow);
				headParent = headRow.transform;
			}
			VerticalLayoutGroup head = Ui.Column(headParent, 3f, null, "Heading");
			Ui.Size(head, flexibleWidth: 1f);
			sentenceHeading = Ui.Text(head.transform, Heading(), 22f, true, "text");
			TextLines.Name(sentenceHeading, 2);
			undoChip = null;
			redoChip = null;
			VerticalLayoutGroup views = Ui.Column(headParent, 6f, null, "Views and history");
			views.childForceExpandWidth = false;
			views.childAlignment = TextAnchor.UpperRight;
			FlowLayout tabsRow = SentenceView.Flow(views.transform, "History and views");
			tabsRow.wordGap = 12f;
			tabsRow.lineGap = 6f;
			tabsRow.OneLine = true;
			tabsRow.childAlignment = TextAnchor.UpperRight;
			if (!advancedView && !editor.Advanced)
			{
				HorizontalLayoutGroup history = Ui.Row(tabsRow.transform, 8f, null, "History");
				history.childAlignment = TextAnchor.MiddleRight;
				undoChip = HistoryChip(history.transform, StudioText.Get("ability_screen.undo"), Undo, "Undo");
				redoChip = HistoryChip(history.transform, StudioText.Get("ability_screen.redo"), Redo, "Redo");
				Ui.WhyDisabled(undoChip, () => StudioText.Sentence(StudioText.Get("ability_screen.why.no_undo")));
				Ui.WhyDisabled(redoChip, () => StudioText.Sentence(StudioText.Get("ability_screen.why.no_redo")));
				RefreshHistory();
			}
			else
			{
				HorizontalLayoutGroup history = Ui.Row(tabsRow.transform, 8f, null, "History");
				history.childAlignment = TextAnchor.MiddleRight;
				ThemedButton advancedUndo = HistoryChip(history.transform, StudioText.Get("ability_advanced.undo"), AdvancedUndo, "Undo");
				advancedUndo.interactable = advanced != null && advanced.CanUndo;
				Ui.WhyDisabled(advancedUndo, () => StudioText.Sentence(StudioText.Get("ability_screen.why.no_undo")));
			}
			ViewTabs(tabsRow.transform);
			if (advancedView)
			{
				AdvancedFields.Small(views.transform, StageFolded ? StudioText.Get("ability_advanced.view.show_stage") : StudioText.Get("ability_advanced.view.fold_stage"), () => FoldStage(!StageFolded), "text", 15f).name = "Fold the stage";
			}
			if (advancedView && flowView)
			{
				sentenceScroll = null;
				advancedPanel = null;
				flowPanel = FlowView.Build(sentenceBox, this, flow, popLayer, head.transform);
				return;
			}
			flowPanel = null;
			if (advancedView)
			{
				sentenceScroll = null;
				advancedPanel = AdvancedView.Build(sentenceBox, advanced, popLayer, () => live?.Content.Errors.Where(e => e.Contains(editor.Draft.Id)), head.transform, true);
				return;
			}
			advancedPanel = null;
			if (editor.Advanced)
			{
				FillAdvanced();
				return;
			}
			TextMeshProUGUI hint = Ui.Text(head.transform, StudioText.Get("ability_screen.sentence.hint"), 17f, false, "muted");
			if (headSide != null)
			{
				headSide.measured = new[] { hint.rectTransform };
			}
			ScrollRect scroll = Ui.List(sentenceBox, out RectTransform lines, 4f);
			sentenceScroll = scroll;
			FitContent fit = scroll.gameObject.AddComponent<FitContent>();
			fit.content = lines;
			fit.least = 2f * SentenceView.HeightFor(sentenceSize) + 20f;
			List<LinePart> sentence = editor.Sentence();
			FlowLayout main = SentenceView.Flow(lines, "Sentence");
			Dictionary<string, RectTransform> chips = SentenceView.Fill(main, sentence, ChipClicked, pulse, editor.Draft.Then.Count > 0 || editor.Draft.Always?.Effects.Any() == true ? (Action<int>)RemoveThen : null, sentenceSize);
			if (editor.CanAddMore)
			{
				ThemedButton add = SentenceView.Chip(main.transform, editor.CanAddThen ? AbilitySentence.AddThenLabel : StudioText.Get("ability_screen.add.more"), "muted", null, sentenceSize - 2f);
				RectTransform anchor = UiAnchors.Register("ability.then", (RectTransform)add.transform);
				add.onClick.AddListener(() => AskThen(anchor));
				FlowItem item = add.gameObject.AddComponent<FlowItem>();
				item.space = true;
			}
			FlowLayout timing = SentenceView.Flow(lines, "Timing");
			foreach (KeyValuePair<string, RectTransform> chip in SentenceView.Fill(timing, editor.Timing(), ChipClicked, pulse, null, sentenceSize))
			{
				chips[chip.Key] = chip.Value;
			}
			FlowLayout look = SentenceView.Flow(lines, "Look");
			foreach (KeyValuePair<string, RectTransform> chip in SentenceView.Fill(look, editor.Look(), ChipClicked, pulse, null, sentenceSize))
			{
				chips[chip.Key] = chip.Value;
			}
			UiAnchors.RegisterChips(chips);
			if (OpenPopover != null && popoverKey != null && chips.TryGetValue(popoverKey, out RectTransform opened))
			{
				OpenPopover.Anchor = opened;
			}
		}

		/// <summary>The sentence card's heading: the ability's name, in words or in the advanced view.</summary>
		private string Heading()
		{
			return FlowShown ? StudioText.Get("ability_flow.heading", ("name", NameOrNew())) : advancedView ? StudioText.Get("ability_screen.advanced.heading", ("name", NameOrNew())) : StudioText.Get("ability_screen.sentence.heading", ("name", NameOrNew()));
		}

		/// <summary>Undo's or Redo's chip, never squeezed narrower than its label.</summary>
		private static ThemedButton HistoryChip(Transform parent, string label, Action click, string name)
		{
			ThemedButton chip = SentenceView.Chip(parent, label, "text", click, 17f);
			chip.name = name;
			LayoutElement size = chip.GetComponent<LayoutElement>();
			size.minWidth = size.preferredWidth;
			return chip;
		}

		/// <summary>Undo and Redo usable only while there is a change to go back or do again.</summary>
		private void RefreshHistory()
		{
			if (undoChip != null)
			{
				undoChip.interactable = editor.CanUndo;
			}
			if (redoChip != null)
			{
				redoChip.interactable = editor.CanRedo;
			}
		}

		/// <summary>The sentence view of an ability beyond the sentence: its description read-only (its values filled in bold, a stat no unit has named as written there and said after it: FormulaWords.UnknownNote), that it does more than a sentence can say with the way to the advanced view, and when the sentence can say it after all (written another way), the way to edit it as a sentence; the advanced view's Undo is beside its views.</summary>
		private void FillAdvanced()
		{
			sentenceScroll = null;
			sentenceBox.GetComponent<LayoutElement>().minHeight = BeyondLeast;
			List<string> unknown = new List<string>();
			string description = Lokr.Studio.Abilities.Advanced.FormulaWords.Fill(editor.Description, AbilityJson.Write(editor.Draft), advanced?.StatNames, unknown, BeyondValue);
			if (!string.IsNullOrEmpty(description))
			{
				Ui.Text(sentenceBox, description, SentenceView.TextSize, false, "text");
				string note = Lokr.Studio.Abilities.Advanced.FormulaWords.UnknownNote(unknown);
				if (note != null)
				{
					Ui.Text(sentenceBox, note, 18f, false, "slotStatus").name = "Unknown stats";
				}
			}
			Ui.Text(sentenceBox, StudioText.Sentence(AbilityWords.Advanced()), 19f, false, "text");
			Ui.Text(sentenceBox, StudioText.Get("ability_advanced.view.beyond", ("advanced", StudioText.Get("ability_advanced.view.advanced"))), 18f, false, "muted");
			if (string.IsNullOrEmpty(description))
			{
				Ui.Text(sentenceBox, StudioText.Get("ability_advanced.view.no_description", ("advanced", StudioText.Get("ability_advanced.view.advanced"))), 18f, false, "muted");
			}
			FlowLayout buttons = SentenceView.Flow(sentenceBox, "Beyond buttons");
			SentenceView.Chip(buttons.transform, StudioText.Get("ability_advanced.view.advanced"), "slotNumber", () => ShowAdvanced(true), 19f);
			AbilityDraft sayable = AdvancedSession.SentenceOf(editor.Draft);
			if (sayable != null)
			{
				SentenceView.Chip(buttons.transform, StudioText.Get("ability_advanced.view.use_sentence"), "text", () => editor.Replace(sayable, false), 19f);
			}
		}

		/// <summary>The least height of the sentence card for an ability beyond the sentence (about a sentence's, so the stage keeps its size).</summary>
		public const float BeyondLeast = 230f;

		/// <summary>A value filled into the read-only description of an ability beyond the sentence, set in bold so a value in words ("its user's Damage") reads as one inside the sentence.</summary>
		public static string BeyondValue(string value)
		{
			return "<b>" + value + "</b>";
		}

		/// <summary>The three chips switching between the sentence, the advanced view and the flow view, the one shown marked, the one picked remembered (PickView); in the advanced view of an ability the sentence can say, Sentence is the tutorials' way to the sentence (ability.view.sentence), while an ability beyond the sentence is changed right there (its advanced view is ability.sentence); Flow is ability.view.flow.</summary>
		private void ViewTabs(Transform parent)
		{
			HorizontalLayoutGroup tabs = AdvancedFields.ChipRow(parent, new (string, bool, Action)[]
			{
				(StudioText.Get("ability_advanced.view.sentence"), !advancedView, () => PickView(StudioSettings.ViewSentence)),
				(StudioText.Get("ability_advanced.view.advanced"), advancedView && !flowView, () => PickView(StudioSettings.ViewAdvanced)),
				(StudioText.Get("ability_flow.view"), FlowShown, () => PickView(StudioSettings.ViewFlow))
			}, 17f);
			if (advancedView && !editor.Advanced && tabs.transform.childCount > 0)
			{
				UiAnchors.Register("ability.view.sentence", (RectTransform)tabs.transform.GetChild(0));
			}
			else
			{
				UiAnchors.Forget("ability.view.sentence");
			}
			if (tabs.transform.childCount > 1)
			{
				UiAnchors.Register("ability.view.advanced", (RectTransform)tabs.transform.GetChild(1));
			}
			if (tabs.transform.childCount > 2)
			{
				UiAnchors.Register("ability.view.flow", (RectTransform)tabs.transform.GetChild(2));
			}
		}

		/// <summary>Shows a view picked by its chip and remembers it (StudioSettings.AbilityView): the screen opened again on one of the mod's abilities shows it; Flow or Advanced picked while shown (remembered) still tells the tutorials it is shown.</summary>
		public void PickView(string view)
		{
			StudioSettings.AbilityView = view;
			if (view == StudioSettings.ViewFlow)
			{
				if (FlowShown)
				{
					StudioEvents.Raise("ability.flow_shown");
				}
				ShowFlow();
				return;
			}
			if (view == StudioSettings.ViewAdvanced && AdvancedShown && !FlowShown)
			{
				StudioEvents.Raise("ability.advanced_shown");
			}
			ShowAdvanced(view == StudioSettings.ViewAdvanced);
		}

		/// <summary>In the advanced view, folds the stage away (its tree and parts then take the column's whole height) or shows it again.</summary>
		public void FoldStage(bool folded)
		{
			StageFolded = folded;
			if (sentenceBox == null || !advancedView)
			{
				return;
			}
			FillSentence(null);
			Relayout();
		}

		/// <summary>Shows the advanced view (or the sentence) of the ability.</summary>
		public void ShowAdvanced(bool on)
		{
			if (advancedView == on && !flowView || editor == null)
			{
				return;
			}
			advancedView = on;
			flowView = false;
			ShowView();
		}

		/// <summary>Shows the flow view of the ability (the ability as blocks: FlowView).</summary>
		public void ShowFlow()
		{
			if (FlowShown || editor == null)
			{
				return;
			}
			advancedView = true;
			flowView = true;
			ShowView();
			StudioEvents.Raise("ability.flow_shown");
		}

		/// <summary>Lays the sentence card out again in the view chosen.</summary>
		private void ShowView()
		{
			ClosePopover();
			if (sentenceBox == null)
			{
				return;
			}
			shownLines = null;
			FillSentence(null);
			Relayout();
			FitSentence(true);
			FoldSide();
			if (AdvancedShown && !FlowShown)
			{
				StudioEvents.Raise("ability.advanced_shown");
			}
		}

		/// <summary>Another ability's JSON by id in the mod (for a parent the ability inherits), or null.</summary>
		private OrderedJson OtherAbility(string id)
		{
			AbilityDraft other = id == editor?.Draft.Id ? null : AbilityFiles.Load(modRoot, id);
			return other == null ? null : AbilityJson.Write(other);
		}

		/// <summary>The skill card players read (its icon, name, cost, cooldown and description with the caster's numbers), the name field and Change icon, and its id under it.</summary>
		private void FillCard()
		{
			Clear(cardBox);
			Ui.Text(cardBox, StudioText.Get("ability_screen.card.title"), 22f, true, "text");
			Ui.Text(cardBox, StudioText.Get("ability_screen.card.text"), 17f, false, "muted");
			FlowLayout buttons = SentenceView.Flow(cardBox, "Card buttons");
			ThemedButton rename = SentenceView.Chip(buttons.transform, StudioText.Get("ability_screen.card.rename"), "text", null, 20f);
			RectTransform renameAnchor = (RectTransform)rename.transform;
			rename.onClick.AddListener(() => Rename(renameAnchor));
			ThemedButton change = SentenceView.Chip(buttons.transform, StudioText.Get("ability_screen.card.change_icon"), "text", PickIcon, 20f);
			change.interactable = true;
			ThemedButton delete = SentenceView.Chip(buttons.transform, StudioText.Get("ability_screen.delete"), "error", AskDelete, 20f);
			delete.name = "Delete";
			VerticalLayoutGroup skill = Ui.Card(cardBox, Ui.Pad(16, 16, 14, 16), 8f, StudioTheme.Current.HasSprite("swatch") ? "swatch" : "card");
			skill.GetComponent<Image>().color = StudioTheme.Current.ColorOf("shade");
			HorizontalLayoutGroup top = Ui.Row(skill.transform, 12f);
			top.childAlignment = TextAnchor.MiddleLeft;
			top.childForceExpandWidth = false;
			RectTransform iconFrame = Ui.Node("Icon", top.transform);
			LayoutElement iconSize = Ui.Size(iconFrame, 64f, 64f);
			iconSize.minWidth = iconSize.minHeight = 64f;
			iconSize.flexibleWidth = 0f;
			Image iconBack = iconFrame.gameObject.AddComponent<Image>();
			iconBack.color = StudioTheme.Current.ColorOf("card");
			Sprite sprite = AbilityIconDialog.Load(editor.Draft.Icon, modRoot);
			if (sprite != null)
			{
				iconBack.sprite = sprite;
				iconBack.color = Color.white;
				iconBack.preserveAspect = true;
			}
			else
			{
				TextMeshProUGUI none = Ui.Text(iconFrame, StudioText.Get("ability_screen.card.no_icon"), 13f, true, "muted", TextAlignmentOptions.Center);
				Ui.Stretch(none.rectTransform, 4f, 4f, 4f, 4f);
			}
			cardName = Ui.Text(top.transform, NameOrNew(), 24f, true, "onBackground", TextAlignmentOptions.MidlineLeft);
			TextLines.Name(cardName, 2);
			Ui.Size(cardName, flexibleWidth: 1f).minWidth = 0f;
			Ui.Text(skill.transform, editor.CostText + StudioText.Get("common.list_separator") + editor.CooldownText, 16f, false, "onBackgroundMuted");
			string description = editor.Description;
			if (!string.IsNullOrEmpty(description))
			{
				Ui.Text(skill.transform, description, 18f, false, "onBackground");
			}
			cardId = Ui.Text(cardBox, IdLine(), 15f, false, "muted");
			cardId.name = "Ability id line";
		}

		private TextMeshProUGUI cardId;

		/// <summary>The line under the skill card naming its id: a saved one's, or the id a new one's save gives.</summary>
		private string IdLine()
		{
			return editor == null ? "" : editor.IsNew ? StudioText.Get("ability_screen.card.id_new", ("id", editor.GameId)) : StudioText.Get("ability_screen.card.id", ("id", editor.Draft.Id));
		}

		/// <summary>Opens the name's popover under a chip: what the name is, the field (each letter typed shown on the card), its id (a new one's typed in a field of its own, made from the name until then, checked as it is typed and the id saving gives said under it; a saved one's said, kept) and Done.</summary>
		public void Rename(RectTransform chip)
		{
			ClosePopover();
			if (popLayer == null)
			{
				return;
			}
			popover = Popover.Show(popLayer, chip, StudioText.Get("ability_screen.card.name"), (pop, panel) =>
			{
				Ui.Text(panel, StudioText.Get("ability_screen.card.name_text"), 18f, false, "muted");
				TMPro.TMP_InputField idField = null;
				TextMeshProUGUI idSaid = null;
				TMPro.TMP_InputField field = Ui.TextField(panel, StudioText.Get("ability_screen.new.name"), editor.Name, text =>
				{
					editor.SetName(text);
					if (idField != null && editor.TypedId == null)
					{
						idField.SetTextWithoutNotify(editor.GameId);
					}
					SayId(idSaid);
				});
				field.onSubmit.AddListener(text => ClosePopover());
				field.name = "Ability name";
				Ui.Text(panel, StudioText.Get("ability_screen.card.id_heading"), 18f, true, "text");
				if (editor.IsNew)
				{
					Ui.Text(panel, StudioText.Get("ability_screen.card.id_text"), 16f, false, "muted");
					idField = Ui.TextField(panel, StudioText.Get("ability_screen.card.id_hint"), editor.TypedId ?? editor.GameId, text =>
					{
						editor.SetId(text);
						SayId(idSaid);
					});
					idField.name = "Ability id";
					idField.onSubmit.AddListener(text => ClosePopover());
				}
				idSaid = Ui.Text(panel, "", 16f, false, "muted");
				idSaid.name = "Ability id said";
				SayId(idSaid);
				HorizontalLayoutGroup row = Ui.Row(panel, 0f);
				Ui.Space(row.transform);
				SentenceView.Chip(row.transform, StudioText.Get("ability_screen.card.done"), "slotNumber", ClosePopover, 19f);
				if (Application.isPlaying)
				{
					field.ActivateInputField();
				}
			}, CardWidth + 40f);
		}

		/// <summary>Says the ability's id under the name's popover: a saved one's kept; a new one's the id its save gives, or why the id typed can't be one (in the error colour) and what saving gives instead.</summary>
		private void SayId(TextMeshProUGUI said)
		{
			if (said == null || editor == null)
			{
				return;
			}
			string why = editor.IsNew && editor.TypedId != null ? editor.IdProblem(editor.TypedId) : null;
			said.text = !editor.IsNew ? StudioText.Get("ability_screen.card.id_kept", ("id", editor.Draft.Id)) : why != null ? StudioText.Get("common.two_sentences", ("first", why), ("second", StudioText.Get("ability_screen.card.id_saved_as", ("id", editor.GameId)))) : StudioText.Get("ability_screen.card.id_saved_as", ("id", editor.GameId));
			said.color = StudioTheme.Current.ColorOf(why != null ? "error" : "muted");
		}

		/// <summary>The checks: each problem worded with its one-click fix, or a line saying all is well; the box doesn't shrink while the pointer is over the right column (it keeps the height it was laid out at, ReleaseChecks lets it go after), so a fix never moves Rename, Change icon and Delete up under the pointer.</summary>
		private void FillChecks()
		{
			if (checksBox != null)
			{
				LayoutElement size = checksBox.GetComponent<LayoutElement>() ?? checksBox.gameObject.AddComponent<LayoutElement>();
				if (checksFor != editor)
				{
					checksFor = editor;
					checksTallest = 0f;
				}
				else if (checksBox.rect.width > 1f)
				{
					checksTallest = Mathf.Max(checksTallest, checksBox.rect.height);
				}
				size.minHeight = checksTallest > 0f ? checksTallest : -1f;
			}
			FillChecksNow();
		}

		/// <summary>Lets the checks' box shrink back to what it shows once the pointer has left the right column (it kept its height while the pointer was there, so a fix doesn't move Rename, Change icon and Delete under it), so no empty band stays under "All good".</summary>
		private void ReleaseChecks()
		{
			if (!Application.isPlaying || checksBox == null || checksTallest <= 0f || rightColumn == null || relayouts > 0)
			{
				return;
			}
			if (RectTransformUtility.RectangleContainsScreenPoint(rightColumn, Input.mousePosition, null))
			{
				return;
			}
			VerticalLayoutGroup group = checksBox.GetComponent<VerticalLayoutGroup>();
			if (group == null || group.preferredHeight >= checksTallest - 1f)
			{
				return;
			}
			checksTallest = 0f;
			LayoutElement size = checksBox.GetComponent<LayoutElement>();
			if (size != null)
			{
				size.minHeight = -1f;
			}
			Relayout();
		}

		private AbilityEditor checksFor;

		private float checksTallest;

		/// <summary>The most lines Checks' "all good" takes (a long ability name in it shortened with "…", whole on hover).</summary>
		public const int GoodLines = 3;

		/// <summary>Follows the game's own checks of the ability (they start, and run after each pause in editing): when one ends, the checks and Advanced show what it found.</summary>
		private void WatchGameChecks()
		{
			editor.GameChecked -= GameChecked;
			editor.GameChecked += GameChecked;
			editor.RecheckGame();
		}

		/// <summary>A run of the game's checks of the ability ended: the checks laid out again with its findings, and Advanced when the problems it marks on its lines changed (not otherwise, so a box being typed in keeps its place).</summary>
		private void GameChecked()
		{
			if (checksBox == null)
			{
				return;
			}
			FillChecks();
			string marked = string.Join("|", editor.GameAdvancedProblems(advanced?.Json).Select(p => p.Code + p.Path));
			if (advancedView && !flowView && marked != advancedMarked)
			{
				FillSentence(null);
			}
			advancedMarked = marked;
		}

		private string advancedMarked = "";

		/// <summary>Who has the ability, as the game's checks last found them: a line of names, the mod's characters as links opening them on the workbench (asking first to save the ability's changes); nothing before the checks ran.</summary>
		private void FillUsedBy(Transform parent)
		{
			List<(string unit, string character, string name)> users = editor.Users(id => GameNames.Unit(id, null));
			if (editor.UsedBy == null || users.Count == 0)
			{
				return;
			}
			FlowLayout row = SentenceView.Flow(parent, "Used by");
			Ui.Text(row.transform, StudioText.Get("ability_screen.checks.used_by"), 16f, false, "muted");
			foreach ((string unit, string character, string name) in users.Take(UsedByMost))
			{
				if (character != null)
				{
					string id = character;
					SentenceView.WrapChip(row.transform, name, "slotNumber", () => OpenCharacter(id), 16f);
				}
				else
				{
					Ui.Text(row.transform, name, 16f, false, "text");
				}
			}
			if (users.Count > UsedByMost)
			{
				Ui.Text(row.transform, StudioText.Plural("ability_screen.checks.used_by_more", users.Count - UsedByMost), 16f, false, "muted");
			}
		}

		/// <summary>The most units Used by names before "and N more".</summary>
		public const int UsedByMost = 6;

		/// <summary>Opens a character of the mod on the workbench, asking first to save the ability's changes (or a new one never saved).</summary>
		private void OpenCharacter(string characterId)
		{
			Action go = () =>
			{
				WorkbenchSession session = WorkbenchSession.Of(modRoot, characterId, ContentCharacterSource.Game);
				if (session != null)
				{
					app.Show(new WorkbenchPage(session));
				}
			};
			if (editor.Dirty || editor.IsNew)
			{
				app.ShowDialog(new AbilityLeaveDialog(NameOrNew(), TrySave, go, go, editor.IsNew));
				return;
			}
			go();
		}

		private void FillChecksNow()
		{
			Clear(checksBox);
			Ui.Text(checksBox, StudioText.Get("ability_screen.checks.title"), 22f, true, "text");
			FillUsedBy(checksBox);
			List<ScreenProblem> problems = editor.Problems(aim, live?.Board?.AimedName);
			if (problems.Count == 0)
			{
				HorizontalLayoutGroup good = Ui.Row(checksBox, 10f);
				good.childAlignment = TextAnchor.UpperLeft;
				Image mark = Ui.Image(good.transform, "icon_check", StudioTheme.Current.ColorOf("ok"));
				LayoutElement markSize = Ui.Size(mark, 22f, 22f);
				markSize.minWidth = markSize.minHeight = 22f;
				TextMeshProUGUI text = Ui.Text(good.transform, "", 18f, false, "text");
				Ui.Size(text, flexibleWidth: 1f);
				NameLines.On(text, GoodLines).Show(StudioText.Get("ability_screen.checks.good", ("caster", editor.Caster.Name), ("ability", NameOrNew())), NameOrNew());
				return;
			}
			Transform content = checksBox;
			foreach (ScreenProblem problem in problems)
			{
				HorizontalLayoutGroup row = Ui.Row(content, 10f);
				row.childAlignment = TextAnchor.UpperLeft;
				Image mark = Ui.Image(row.transform, "icon_cross", StudioTheme.Current.ColorOf(problem.Error ? "error" : "slotStatus"));
				LayoutElement markSize = Ui.Size(mark, 20f, 20f);
				markSize.minWidth = markSize.minHeight = 20f;
				VerticalLayoutGroup words = Ui.Column(row.transform, 6f);
				Ui.Size(words, flexibleWidth: 1f);
				Ui.Text(words.transform, problem.Text, 18f, false, "text");
				if (problem.Fix != null)
				{
					ScreenProblem fixing = problem;
					ThemedButton chip = null;
					chip = SentenceView.WrapChip(words.transform, problem.Fix, "slotNumber", () => FixProblem(fixing, chip != null ? (RectTransform)chip.transform : null));
					if (fixing.GivesTo)
					{
						chip.name = "Give it to";
					}
					foreach (ScreenProblem also in problem.Also.Where(a => a.Fix != null))
					{
						ScreenProblem other = also;
						SentenceView.WrapChip(words.transform, other.Fix, "slotNumber", () => FixProblem(other)).name = "Also fix";
					}
				}
				else if (editor.Advanced && !advancedView)
				{
					Ui.Text(words.transform, StudioText.Get("ability_screen.checks.in_file"), 16f, false, "muted");
				}
			}
		}

		/// <summary>Makes a problem's fix from its chip: Give it to… opens under the chip (GiveTo), any other as FixProblem.</summary>
		public void FixProblem(ScreenProblem problem, RectTransform chip)
		{
			if (problem != null && problem.GivesTo)
			{
				GiveTo(chip);
				return;
			}
			FixProblem(problem);
		}

		/// <summary>Makes a problem's fix (picking an icon opens the icons; one the screen does, such as on the caster's workbench, is run).</summary>
		public void FixProblem(ScreenProblem problem)
		{
			if (problem.Run != null)
			{
				problem.Run();
				return;
			}
			if (problem.Panel != null)
			{
				if (problem.Panel.Fix == PanelProblems.FixWrite)
				{
					OpenWords(problem.Panel.FixValue("language"));
				}
				else
				{
					OpenSounds();
				}
				return;
			}
			if (problem.PicksIcon)
			{
				PickIcon();
				return;
			}
			editor.Fix(problem);
		}

		/// <summary>"What happened": while it plays a line saying so; after a cast its lines; before any, the aim (who it is aimed at and how far) and how to try it; its heading on top and its lines in a list that scrolls when they don't fit (set a size smaller first, FitReadout), so no line is drawn over another.</summary>
		private void FillReadout()
		{
			if (readoutBox == null)
			{
				return;
			}
			Clear(readoutBox);
			readoutScroll = null;
			readoutSize = ReadoutSize;
			if (readoutPlaying)
			{
				Ui.Text(readoutBox, StudioText.Get("ability_screen.readout.playing"), 20f, true, "text");
				return;
			}
			Ui.Text(readoutBox, readout == null ? StudioText.Get("ability_screen.readout.ready") : StudioText.Get("ability_screen.readout.title"), 20f, true, "text");
			ScrollRect list = Ui.List(readoutBox, out RectTransform content, 6f);
			VerticalLayoutGroup lines = content.GetComponent<VerticalLayoutGroup>();
			if (lines != null)
			{
				lines.padding = Ui.Pad(0, 14, 0, 14);
			}
			readoutScroll = list;
			readoutStale = true;
			Ui.Size(list, flexibleHeight: 1f);
			if (readout == null)
			{
				string target = live?.Board?.AimedName ?? StudioText.Get("ability_screen.word.that_hex");
				int distance = aim != null ? Math.Max(0, aim.distance) : 0;
				Ui.Text(content, StudioText.Sentence(StudioText.Plural("ability_screen.readout.aimed", distance, ("target", target))), readoutSize, false, "text");
				Ui.Text(content, StudioText.Get("ability_screen.readout.try", ("play", StudioText.Get("ability_screen.stage.play"))), readoutSize, false, "muted");
				return;
			}
			foreach (ReadoutLine line in readout)
			{
				TextMeshProUGUI text = Ui.Text(content, line.Who == null ? line.What : StudioText.Get("ability_screen.readout.line", ("who", line.Who), ("what", line.What)), readoutSize, false, line.Bad ? "error" : line.Note ? "muted" : "text");
				text.richText = true;
			}
		}

		/// <summary>The side list: the mod's abilities, each by its name with its kind under it (the one open marked, with "not saved" while it has changes; one not saved yet among them), New and Copy under it; the side column scrolls when they don't all fit, the open one scrolled into sight.</summary>
		private void FillList()
		{
			Clear(listBox);
			openEntryName = null;
			openEntryNote = null;
			Ui.Text(listBox, NameLines.LastWords(StudioText.Get("ability_screen.list.title")), 19f, true, "text");
			List<(string id, string file)> abilities = AbilityFiles.List(modRoot).Concat(GameAbilityPatches.In(modRoot)).ToList();
			bool openListed = false;
			RectTransform openEntry = null;
			foreach ((string id, string file) in abilities)
			{
				bool open = id == editor.Draft.Id && !editor.IsNew;
				openListed |= open;
				AbilityDraft read = open ? editor.Draft : AbilityFiles.Load(modRoot, id);
				string name = open ? NameOrNew() : AbilityFiles.Text(modRoot, read?.NameKey ?? "", StudioText.Current.Code) ?? AbilityFiles.Text(modRoot, read?.NameKey ?? "", StudioText.English) ?? (read?.GameFile != null ? ContentCharacterSource.Game.Text(read.NameKey, StudioText.English) : null) ?? id;
				string opened = id;
				RectTransform entry = ListItem(listBox, name, open ? OpenNote() : read?.GameFile != null ? StudioText.Get("game_changes.ability_list_note") : KindOf(read), open, () => Switch(() => AbilityEditor.Open(modRoot, opened, editor.Caster, gameAbilities.Contains)));
				openEntry = open ? entry : openEntry;
			}
			if (!openListed)
			{
				openEntry = ListItem(listBox, NameOrNew(), OpenNote(), true, null);
			}
			UiAnchors.Register("ability.new", SentenceView.WrapChip(listBox, StudioText.Get("ability_screen.list.new"), "text", NewAbility, 20f, true));
			CopyChip();
			entryToShow = openEntry;
		}

		/// <summary>An ability's kind as the list says it under its name ("Strike"; "Advanced" for one beyond the sentence).</summary>
		private static string KindOf(AbilityDraft read)
		{
			return read == null || read.IsAdvanced ? StudioText.Get("ability_screen.list.advanced") : AbilityWords.KindLabel(read.Kind);
		}

		/// <summary>What the list says under the open ability's name: not saved yet, changed and not saved, else its kind.</summary>
		private string OpenNote()
		{
			if (editor.IsNew)
			{
				return StudioText.Get("ability_screen.list.unsaved");
			}
			return editor.Dirty ? StudioText.Get("ability_screen.list.changed") : KindOf(editor.Draft);
		}

		/// <summary>The side column's room for its scroll bar: its pieces kept clear of the bar while it shows (the column doesn't fit), full width while it doesn't; laid out again, the column starts with the room it had (so its lines don't wrap otherwise for a frame, the list kept where it was).</summary>
		private void RoomForSideBar()
		{
			if (sideScroll == null || sideScroll.content == null || sideScroll.verticalScrollbar == null)
			{
				return;
			}
			VerticalLayoutGroup column = sideScroll.content.GetComponent<VerticalLayoutGroup>();
			int wanted = sideScroll.verticalScrollbar.gameObject.activeSelf ? SideBarRoom : 0;
			sideBarRoom = wanted;
			if (column != null && column.padding.right != wanted)
			{
				column.padding.right = wanted;
				LayoutRebuilder.MarkLayoutForRebuild(sideScroll.content);
			}
		}

		/// <summary>How far the side column's pieces keep from its right edge while its scroll bar shows, in canvas units.</summary>
		public const int SideBarRoom = 22;

		/// <summary>One entry of the list: the ability's name (on one line, shortened with "…") over its note, the open one marked (its name and note kept to be renamed in place); a click opens it.</summary>
		private RectTransform ListItem(RectTransform parent, string name, string note, bool open, Action click)
		{
			Image face = Ui.Image(parent, open ? "button_primary" : "button", null, "Ability");
			ThemedButton button = face.gameObject.AddComponent<ThemedButton>();
			button.targetGraphic = face;
			button.normalSprite = face.sprite;
			button.pressedSprite = StudioTheme.Current.SpriteOf(open ? "button_primary_pressed" : "button_pressed");
			button.navigation = new Navigation { mode = Navigation.Mode.None };
			VerticalLayoutGroup words = face.gameObject.AddComponent<VerticalLayoutGroup>();
			words.padding = Ui.Pad(12, 12, 7, 12);
			words.childControlWidth = true;
			words.childControlHeight = true;
			words.childForceExpandWidth = true;
			words.childForceExpandHeight = false;
			TextMeshProUGUI title = Ui.Text(face.transform, name, 19f, true, open ? "onBackground" : "text");
			TextLines.Name(title, 2);
			Ui.Size(title).minHeight = title.GetPreferredValues("Ag").y;
			TextMeshProUGUI said = Ui.Text(face.transform, note, 15f, false, open ? "onBackground" : "muted");
			if (open)
			{
				openEntryName = title;
				openEntryNote = said;
			}
			if (click != null && !open)
			{
				button.onClick.AddListener(() =>
				{
					StudioSound.Play("click");
					click();
				});
			}
			return face.rectTransform;
		}

		/// <summary>Play's label (Play again once it has played), Save, Undo and Redo usable or not.</summary>
		private void Refresh()
		{
			RefreshHistory();
			if (saveButton != null)
			{
				saveButton.interactable = editor.Dirty || editor.IsNew;
			}
			if (playButton != null && playButton.label != null)
			{
				playButton.label.text = readout != null ? StudioText.Get("ability_screen.stage.play_again") : StudioText.Get("ability_screen.stage.play");
			}
		}

		private string NameOrNew()
		{
			return string.IsNullOrWhiteSpace(editor.Name) ? StudioText.Get("ability_screen.new.name") : editor.Name;
		}

		/// <summary>The ability changed: a change of the draft rewrites the lines (the changed chips pulse), reads it again, aims it and, with Play after every change, plays it; a rename only renames.</summary>
		private void Edited()
		{
			LiveSources.Change(liveSource);
			if (tryInGame != null)
			{
				tryInGame.Refresh();
			}
			bool draftChanged = !ReferenceEquals(drawn, editor.Draft);
			if (!draftChanged)
			{
				Renamed();
				Refresh();
				return;
			}
			Recast(replay);
			if (sentenceBox == null)
			{
				return;
			}
			mayGrow = true;
			List<LinePart> lines = AllLines();
			HashSet<string> pulse = shownLines != null ? AbilityEditor.ChangedKeys(shownLines, lines) : null;
			shownLines = lines;
			FillSentence(pulse);
			FillCard();
			FillChecks();
			FillList();
			FillReadout();
			RefreshLegend();
			Refresh();
			app?.RefreshTitle();
			OpenPopover?.Refresh?.Invoke();
			Relayout();
			FitSentence(true);
		}

		/// <summary>A change of the name or of whether it is saved, shown everywhere it is named without laying the screen out again: the bar's title, the sentence's heading, the skill card and its entry in the list.</summary>
		private void Renamed()
		{
			if (cardName != null)
			{
				cardName.text = NameOrNew();
			}
			if (cardId != null)
			{
				cardId.text = IdLine();
			}
			if (sentenceHeading != null)
			{
				sentenceHeading.text = Heading();
			}
			if (openEntryName != null)
			{
				openEntryName.text = NameOrNew();
			}
			if (openEntryNote != null)
			{
				openEntryNote.text = OpenNote();
			}
			FillChecks();
			app?.RefreshTitle();
		}

		/// <summary>Reads the draft again into the content (unless it is advanced: its file is on disk), a cast still playing cut short first with its numbers (AbilityLiveStage.CutShort), fits the fight to it (the ally for an allies' ability, the aim when its form changed), aims it, and plays it when asked.</summary>
		private void Recast(bool play)
		{
			if (live == null)
			{
				return;
			}
			AbilityDraft draft = editor.Draft;
			live.CutShort();
			readoutPlaying = false;
			live.Update(AbilityFiles.Saved(modRoot, draft));
			if (live.Board.Fit(draft))
			{
				live.Sync();
				live.Frame();
				encounter?.Refresh();
			}
			live.RestBars();
			AbilityForm aimForm = AbilityBoard.AimForm(draft);
			if (drawn == null || drawnForm != aimForm || drawn.Target != draft.Target)
			{
				live.Board.AimDefault(draft);
			}
			drawn = draft;
			drawnForm = aimForm;
			aim = live.Aim(draft.Id);
			readout = null;
			encounter?.RefreshBadges();
			RefreshLegend();
			if (play)
			{
				Play();
			}
		}

		private bool firstPlay;

		private int firstPlayFrom = -1;

		/// <summary>The most frames the first play waits for the units to be seen standing and the stage framed on them before it plays anyway (a body that never stands).</summary>
		public const int FirstPlayWait = 60;

		/// <summary>Whether the ability opened (the first, or another one opened since) is still to be played once its stage is ready (FirstPlay).</summary>
		public bool FirstPlayWaiting => firstPlay;

		/// <summary>Plays the ability opened, the first or another one (with Play after every change on), once its stage is shown and fitted to its picture, every unit has drawn standing (so it is framed on them and their bars sit as on a switch, when the units the stage kept are made again: StageActor.KnowStanding) and it was framed again on them (AbilityLiveStage.FramePending), or after FirstPlayWait frames; nothing once something else played it.</summary>
		private void FirstPlay()
		{
			if (!firstPlay || live?.Stage == null || picture == null || !picture.gameObject.activeInHierarchy || live.FramedHex <= 0f)
			{
				return;
			}
			if (!replay || readoutPlaying)
			{
				firstPlay = false;
				return;
			}
			if (firstPlayFrom < 0)
			{
				firstPlayFrom = Time.frameCount;
			}
			bool ready = !live.FramePending && live.Stage.Actors.All(a => a.HasDrawn && a.KnowsStanding);
			if (!ready && Time.frameCount - firstPlayFrom < FirstPlayWait)
			{
				return;
			}
			Play();
			Refresh();
		}

		/// <summary>Casts the ability as aimed and plays it on the stage, "What happened" filled when it is over (at once when it couldn't be cast, or without a stage); a cast still playing is cut short first, so its end never writes over "What happened" with what it did before the change.</summary>
		public void Play()
		{
			Play(false);
		}

		/// <summary>Plays the ability as Play does; stepping (the flow view's Step), its first block shown (FlowState.StepAt 0) and the stage's cast held at that block's frame (FlowState.HoldFrame), with no sounds.</summary>
		public void Play(bool stepping)
		{
			firstPlay = false;
			if (live == null)
			{
				return;
			}
			CastRecord record = FlowShown ? flow.Cast(live, editor.Draft, () => live.Cast(editor.Draft.Id)) : live.Cast(editor.Draft.Id);
			stepping &= FlowShown;
			if (stepping)
			{
				flow.StepAt = flow.All.Count > 0 ? 0 : -1;
				flow.HoldFrame = flow.HoldFor(flow.StepAt);
			}
			StudioEvents.Raise("ability.played", ("ability", editor.Draft.Id));
			List<ReadoutLine> lines = CastWords.Lines(record, live.Board.NameOf, editor.Caster.Name, Status, editor.Advanced ? CastShove.None : editor.Draft.Effects.Any(e => e.What == EffectKind.Push) ? CastShove.Push : editor.Draft.Effects.Any(e => e.What == EffectKind.Pull) ? CastShove.Pull : CastShove.None, live.Board.SideHurt);
			if (live.Playing != null)
			{
				live.StopPlaying();
			}
			if (record.answer != CastAnswers.Done || live.Stage == null)
			{
				live.Rest();
				Show(lines);
				return;
			}
			readoutPlaying = true;
			readout = null;
			FillReadout();
			live.Stage.StopAllCoroutines();
			live.Stage.StartCoroutine(live.Play(record, () => Show(lines), stepping ? StepSeconds(flow.HoldFrame) : -1f));
			if (!stepping)
			{
				live.Stage.StartCoroutine(AbilitySoundsPanel.WithCast(modRoot, editor.Draft, record, live.Stage.CastSpeed));
			}
		}

		/// <summary>The time a frame the stage's cast is held at stands for (seconds after the ability was used), or -1 (not held) for none.</summary>
		public static float StepSeconds(int frame)
		{
			return frame < 0 ? -1f : frame / StageCast.FramesPerSecond;
		}

		/// <summary>Holds the stage's cast playing now at a frame (it plays up to there and waits; -1 lets it play to its end), as the flow view's Step moves on; whether a cast of the flow's last trace was playing to hold.</summary>
		public bool HoldAt(int frame)
		{
			StageCast playing = live?.Playing;
			if (playing == null || !ReferenceEquals(playing.Record, flow.Record))
			{
				return false;
			}
			playing.Until = StepSeconds(frame);
			return true;
		}

		private void Show(List<ReadoutLine> lines)
		{
			readoutPlaying = false;
			readout = lines;
			readoutSize = ReadoutSize;
			FillReadout();
			Refresh();
			Relayout();
		}

		/// <summary>A modifier's words, the ability's own statuses with their sizes, a status card of the ability by its typed name (saved or not: OwnStatusName).</summary>
		private string Status(string modifier)
		{
			string own = OwnStatusName(modifier);
			if (own != null)
			{
				return own;
			}
			AbilityDraft draft = editor.Draft;
			int place = 0;
			foreach (AbilityEffect effect in draft.Effects)
			{
				if (effect.What == EffectKind.Status && AbilityJson.ModifierOf(draft.Id, effect, place) == modifier)
				{
					return AbilityWords.Status(effect);
				}
				place++;
			}
			return CastWords.StatusWords(modifier);
		}

		/// <summary>The typed name of one of the ability's own status cards (its text, saved or not), or null for another modifier or one not named yet.</summary>
		private string OwnStatusName(string modifier)
		{
			if (editor == null || string.IsNullOrEmpty(modifier) || !editor.Draft.Statuses.Any(c => c.Id == modifier))
			{
				return null;
			}
			string name = editor.TextOf(StatusCard.NameKeyOf(modifier));
			return string.IsNullOrWhiteSpace(name) ? null : name.Trim();
		}

		/// <summary>Aims at a hex of the fight (the unit on it, for an ability used on one), then checks and plays as after a change.</summary>
		public void AimAt(BoardHex hex)
		{
			if (!live.Board.AimAtHex(hex, editor.Draft))
			{
				return;
			}
			aim = live.Aim(editor.Draft.Id);
			readout = null;
			readoutSize = ReadoutSize;
			encounter?.RefreshBadges();
			FillChecks();
			FillReadout();
			if (replay)
			{
				Play();
			}
			Refresh();
			Relayout();
		}

		/// <summary>A chip was clicked: its popover opens under it (a stepper for turns, distances, cooldown and cost; else its choices).</summary>
		private void ChipClicked(LinePart part, RectTransform chip)
		{
			OpenSlot(part, chip);
		}

		/// <summary>Opens a slot's popover under a chip (by its key, so the tests can open one): a stepper for numbers, else a list of choices with notes for kinds.</summary>
		public void OpenSlot(LinePart part, RectTransform chip)
		{
			ClosePopover();
			if (popLayer == null || part == null || !part.Editable)
			{
				return;
			}
			string key = part.Key;
			popoverKey = key;
			if (part.Extra != null && part.Extra.Field == ExtraField.Sounds)
			{
				popoverKey = null;
				OpenSounds();
				return;
			}
			if (part.Extra != null && AbilityEditor.IsLook(part.Extra.Field))
			{
				PickLook(part, chip);
				return;
			}
			if (part.Slot != null && OpenKindSlot(part))
			{
				popoverKey = null;
				return;
			}
			if (Stepped(part))
			{
				popover = Popover.Show(popLayer, chip, Ask(part), (pop, panel) =>
				{
					Popover.Stepper(pop, panel, () => Current(key)?.Text ?? "", () => Meaning(Current(key)), step => Step(key, step), step => CanStep(key, step));
					TypedFor(pop, panel, part);
				}, StepperWidth);
				return;
			}
			IReadOnlyList<SlotChoice> choices = part.Slot != null ? part.Slot.Choices : part.Extra.Choices;
			List<(string, string, bool, Action)> rows = choices.Select(c => (c.Label, Note(part, c), c.Current, (Action)(() => Pick(part, c)))).ToList();
			if (part.Slot != null && part.Slot.Field == SlotField.Amount)
			{
				popover = Popover.Show(popLayer, chip, Ask(part), (pop, panel) =>
				{
					OwnAmount(pop, panel, part);
					OwnFormula(panel, part);
					Popover.Choices(pop, panel, rows, 300f);
				}, AmountWidth);
				return;
			}
			popover = Popover.Show(popLayer, chip, Ask(part), (pop, panel) =>
			{
				Popover.Choices(pop, panel, rows);
				TypedFor(pop, panel, part);
			}, HasTyped(part) ? TypedWidth : Popover.Width);
		}

		/// <summary>The width of a slot's popover with its choices and typed boxes, room for the boxes' words in long translations.</summary>
		public const float TypedWidth = 470f;

		/// <summary>The width of "How much"'s popover, room for an amount of one's own in long translations.</summary>
		public const float AmountWidth = 520f;

		/// <summary>The most a typed amount can be.</summary>
		public const int MostAmount = 999;

		/// <summary>An amount of one's own above the amount's choices: a field for a whole number, and as it is typed the two ways to use it, as it is ("10") or added to the caster's Damage ("14 (Damage + 10)"; a negative number taken from it).</summary>
		private void OwnAmount(Popover pop, RectTransform panel, LinePart part)
		{
			Ui.Text(panel, StudioText.Get("ability_screen.amount.own"), 17f, false, "muted");
			AbilityAmount now = part.Slot.Value is AbilityAmount current ? current : AbilityAmount.Flat(1);
			TMP_InputField field = Ui.TextField(panel, StudioText.Get("ability_screen.amount.own_hint"), !now.FromAttack ? (now.IsRange ? now.Least + " " + StudioText.Get("typed.range_word") + " " + now.Most : now.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)) : "", null);
			field.name = "Own amount";
			field.characterLimit = 20;
			TextMeshProUGUI why = Ui.Text(panel, "", 16f, false, "error");
			why.name = "Own amount problem";
			FlowLayout uses = SentenceView.Flow(panel, "Own amount uses");
			uses.wordGap = 8f;
			uses.lineGap = 6f;
			TextMeshProUGUI none = Ui.Text(panel, StudioText.Get("ability_screen.amount.own_none", ("most", MostAmount)), 16f, false, "muted");
			none.name = "Own amount none";
			Action fill = () =>
			{
				Clear((RectTransform)uses.transform);
				why.text = "";
				why.gameObject.SetActive(false);
				(int least, int most)? typed = OwnRange(field.text, out string problem);
				none.gameObject.SetActive(!typed.HasValue);
				uses.gameObject.SetActive(typed.HasValue);
				if (!typed.HasValue)
				{
					if (!string.IsNullOrWhiteSpace(field.text) && problem != null)
					{
						why.text = problem;
						why.gameObject.SetActive(true);
					}
					return;
				}
				if (typed.Value.least >= 0)
				{
					AbilityAmount flat = AbilityAmount.Between(false, typed.Value.least, typed.Value.most);
					SentenceView.Chip(uses.transform, AmountWords(part, flat), "slotNumber", () => PickAmount(part, flat), 19f).name = "Use as it is";
				}
				AbilityAmount added = AbilityAmount.Between(true, typed.Value.least, typed.Value.most);
				SentenceView.Chip(uses.transform, AmountWords(part, added), "slotNumber", () => PickAmount(part, added), 19f).name = "Use with Damage";
			};
			field.onValueChanged.AddListener(text =>
			{
				fill();
				LayoutRebuilder.ForceRebuildLayoutImmediate(panel);
			});
			field.onSubmit.AddListener(text =>
			{
				(int least, int most)? typed = OwnRange(text, out _);
				if (typed.HasValue && typed.Value.least >= 0)
				{
					PickAmount(part, AbilityAmount.Between(false, typed.Value.least, typed.Value.most));
				}
			});
			fill();
		}

		/// <summary>A typed whole number, or a range of two ("3 to 5"), each from -MostAmount to MostAmount, the lower first; or null with why not.</summary>
		public static (int least, int most)? OwnRange(string text, out string problem)
		{
			(double least, double most)? range = TypedNumber.ReadRange(text, NumberRule.Wholes(-MostAmount, MostAmount), out problem);
			return range.HasValue ? ((int)range.Value.least, (int)range.Value.most) : ((int, int)?)null;
		}

		/// <summary>A typed whole number from -MostAmount to MostAmount, or null.</summary>
		public static int? OwnNumber(string text)
		{
			if (!int.TryParse((text ?? "").Trim(), System.Globalization.NumberStyles.AllowLeadingSign, System.Globalization.CultureInfo.InvariantCulture, out int value) || Math.Abs(value) > MostAmount)
			{
				return null;
			}
			return value;
		}

		/// <summary>An amount as the sentence says it for the caster in an amount slot (its number with its formula when it comes from Damage; of health for a heal).</summary>
		private string AmountWords(LinePart part, AbilityAmount amount)
		{
			int clause = part?.Slot?.Clause ?? 0;
			AbilityEffect effect = clause == 0 ? editor.Draft.Main : editor.Draft.Then.ElementAtOrDefault(clause - 1);
			bool health = effect != null && effect.What == EffectKind.Heal;
			return editor.Caster.Damage.HasValue ? AbilityWords.Known(amount, editor.Caster.Damage.Value, health) : AbilityWords.Health(AbilityWords.Formula(amount), health);
		}

		/// <summary>Sets an amount slot to an amount of one's own, closing its popover.</summary>
		public void PickAmount(LinePart part, AbilityAmount amount)
		{
			ClosePopover();
			if (part?.Slot == null || part.Slot.Field != SlotField.Amount)
			{
				return;
			}
			editor.Apply(part.Slot, new SlotChoice(amount, AmountWords(part, amount), false));
		}

		/// <summary>Opens "+ and then..."'s popover: the kinds a following effect can be.</summary>
		private void AskThen(RectTransform chip)
		{
			ClosePopover();
			List<(string, string, bool, Action)> rows = editor.CanAddThen ? AbilityEditor.ThenKinds.Select(k => (AbilityWords.ThenLabel(k), (string)null, false, (Action)(() => editor.AddThen(k)))).ToList() : new List<(string, string, bool, Action)>();
			rows.AddRange(MoreRows());
			popover = Popover.Show(popLayer, chip, editor.Draft.Kind == AbilityKind.Passive ? StudioText.Get("ability_screen.ask.add_more") : StudioText.Get("ability_screen.ask.add_then"), (pop, panel) => Popover.Choices(pop, panel, rows));
		}

		private void RemoveThen(int clause)
		{
			ClosePopover();
			editor.RemoveThen(clause);
		}

		/// <summary>Picks one of a slot's choices.</summary>
		public void Pick(LinePart part, SlotChoice choice)
		{
			if (part.Slot != null)
			{
				editor.Apply(part.Slot, choice);
			}
			else
			{
				editor.Apply(part.Extra, choice);
			}
		}

		private void ClosePopover()
		{
			popover?.Close();
			popover = null;
			popoverKey = null;
		}

		/// <summary>The part of the lines with this key now.</summary>
		public LinePart Current(string key)
		{
			return AllLines().FirstOrDefault(p => p.Key == key);
		}

		/// <summary>Whether a slot is set with a stepper: turns, push and pull distances, cooldown, cost.</summary>
		public static bool Stepped(LinePart part)
		{
			if (part.Extra != null)
			{
				return part.Extra.Field == ExtraField.Cooldown || part.Extra.Field == ExtraField.Cost;
			}
			return part.Slot != null && (part.Slot.Field == SlotField.Turns || part.Slot.Field == SlotField.Distance || part.Slot.Field == SlotField.Times || part.Slot.Field == SlotField.ConditionValue);
		}

		/// <summary>Moves a stepped slot one choice down or up; whether it moved.</summary>
		public bool Step(string key, int step)
		{
			LinePart part = Current(key);
			if (!CanStep(key, step))
			{
				return false;
			}
			IReadOnlyList<SlotChoice> choices = Choices(part);
			int at = IndexOfCurrent(choices);
			Pick(part, choices[at + step]);
			return true;
		}

		/// <summary>Whether a stepped slot can move one choice down or up.</summary>
		public bool CanStep(string key, int step)
		{
			LinePart part = Current(key);
			if (part == null)
			{
				return false;
			}
			IReadOnlyList<SlotChoice> choices = Choices(part);
			int at = IndexOfCurrent(choices);
			return at >= 0 && at + step >= 0 && at + step < choices.Count;
		}

		private static IReadOnlyList<SlotChoice> Choices(LinePart part)
		{
			return part.Slot != null ? part.Slot.Choices : part.Extra.Choices;
		}

		private static int IndexOfCurrent(IReadOnlyList<SlotChoice> choices)
		{
			for (int i = 0; i < choices.Count; i++)
			{
				if (choices[i].Current)
				{
					return i;
				}
			}
			return -1;
		}

		/// <summary>What a stepped number means, in a line under it.</summary>
		private string Meaning(LinePart part)
		{
			if (part == null)
			{
				return "";
			}
			int value = Convert.ToInt32(part.Extra != null ? part.Extra.Value : part.Slot.Value, System.Globalization.CultureInfo.InvariantCulture);
			if (part.Extra != null)
			{
				if (part.Extra.Field == ExtraField.Cooldown)
				{
					return StudioText.Plural("ability_screen.meaning.cooldown", value);
				}
				return value == AbilityDraft.UsersOwn ? StudioText.Get("ability_screen.meaning.cost_attack", ("caster", editor.Caster.Name)) : StudioText.Plural("ability_screen.meaning.cost", value, ("caster", editor.Caster.Name), ("points", editor.Caster.ActionPoints));
			}
			string kindMeaning = KindMeaning(part, value);
			if (kindMeaning != null)
			{
				return kindMeaning;
			}
			if (part.Slot.Field == SlotField.Turns)
			{
				if (value < 0)
				{
					return StudioText.Get("ability_screen.meaning.turns_for_good");
				}
				return StudioText.Plural("ability_screen.meaning.turns", value);
			}
			return StudioText.Plural("ability_screen.meaning.distance", value);
		}

		/// <summary>A popover's title: what the slot asks.</summary>
		private static string Ask(LinePart part)
		{
			if (part.Extra != null)
			{
				switch (part.Extra.Field)
				{
					case ExtraField.Cooldown:
						return StudioText.Get("ability_screen.ask.cooldown");
					case ExtraField.Cost:
						return StudioText.Get("ability_screen.ask.cost");
					case ExtraField.Projectile:
						return StudioText.Get("ability_screen.ask.projectile");
					case ExtraField.CastEffect:
						return StudioText.Get("ability_screen.ask.cast_effect");
					case ExtraField.HitEffect:
						return StudioText.Get("ability_screen.ask.hit_effect");
					default:
						return StudioText.Get("ability_screen.ask.animation");
				}
			}
			switch (part.Slot.Field)
			{
				case SlotField.Kind:
					return StudioText.Get("ability_screen.ask.kind");
				case SlotField.Target:
					return StudioText.Get("ability_screen.ask.target");
				case SlotField.Reach:
					return StudioText.Get("ability_screen.ask.reach");
				case SlotField.Area:
					return StudioText.Get("ability_screen.ask.area");
				case SlotField.Amount:
					return StudioText.Get("ability_screen.ask.amount");
				case SlotField.Type:
					return StudioText.Get("ability_screen.ask.type");
				case SlotField.Status:
					return StudioText.Get("ability_screen.ask.status");
				case SlotField.Turns:
					return StudioText.Get("ability_screen.ask.turns");
				case SlotField.Distance:
					return StudioText.Get("ability_screen.ask.distance");
				case SlotField.Then:
					return StudioText.Get("ability_screen.ask.then");
				case SlotField.Who:
					return StudioText.Get("ability_screen.ask.who");
				default:
					return KindAsk(part.Slot.Field) ?? StudioText.Get("ability_screen.ask.who");
			}
		}

		/// <summary>A short line under a choice: what a kind does; what armor damage does.</summary>
		private static string Note(LinePart part, SlotChoice choice)
		{
			if (part.Slot != null && part.Slot.Field == SlotField.Type && choice.Value is DamageKind type && type == DamageKind.Armor)
			{
				return StudioText.Get("ability_screen.type_note.armor");
			}
			return part.Slot != null && part.Slot.Field == SlotField.Kind ? AbilityKindDialog.KindText((AbilityKind)choice.Value) : null;
		}

		/// <summary>Opens the icons of the game's skills to pick one.</summary>
		public void PickIcon()
		{
			if (app == null)
			{
				return;
			}
			List<string> icons = live.Content.Catalogue.Abilities.Where(a => a.mod == null && !string.IsNullOrEmpty(a.icon)).Select(a => a.icon).Distinct().OrderBy(i => i, StringComparer.Ordinal).ToList();
			app.ShowDialog(new AbilityIconDialog(icons, editor.Draft.Icon, icon => editor.SetIcon(icon), modRoot, editor.IdWhenSaved));
		}

		/// <summary>Opens the Sounds panel over the right column, under Play it and Play after every change (AbilitySoundsPanel).</summary>
		public DockedPanel OpenSounds()
		{
			return root == null || editor == null ? null : AbilitySoundsPanel.Open(this, root, app, PanelTop());
		}

		/// <summary>Opens the Words panel over the right column, under Play it and Play after every change (AbilityWordsPanel), writing in a language (null: as last time).</summary>
		public DockedPanel OpenWords(string language)
		{
			return root == null || editor == null ? null : AbilityWordsPanel.Open(this, root, app, language, PanelTop());
		}

		/// <summary>New in the list: the kinds to start from (asked first to save changes).</summary>
		private void NewAbility()
		{
			Switch(null);
		}

		/// <summary>Goes to another ability (made by next; null: a new one, its kind asked), asking first to save changes, or a new one never saved (it would be thrown away).</summary>
		private void Switch(Func<AbilityEditor> next)
		{
			Action go = () =>
			{
				if (next != null)
				{
					UseEditor(next());
					return;
				}
				app.ShowDialog(KindDialog());
			};
			if (editor.Dirty || editor.IsNew)
			{
				app.ShowDialog(new AbilityLeaveDialog(NameOrNew(), TrySave, go, go, editor.IsNew));
				return;
			}
			go();
		}

		/// <summary>Saves the ability and its texts into the mod and stays on it (as the workbench saves in place): the bar says so, the list and the title follow; its id is handed back when the screen is left. One that couldn't be saved stays unsaved, a refusal dialog saying why whole, with the folders and Show the folder (A5-11: the bar's few seconds cut the reason and took it away), the bar only that it wasn't saved.</summary>
		public void Save()
		{
			ClosePopover();
			string id;
			try
			{
				id = SaveEditor();
			}
			catch (Exception exception) when (exception is System.IO.IOException || exception is UnauthorizedAccessException)
			{
				Debug.LogWarning("STUDIO_ABILITY_SCREEN couldn't save " + editor?.Draft.Id + ": " + exception.Message);
				string name = NameOrNew();
				app?.LinkBar?.Say(StudioText.Get("ability_screen.save_failed_short", ("ability", name)), true);
				app?.ShowDialog(DeleteDialogs.ChangeFailed(StudioText.Get("ability_screen.save_failed_title", ("name", NameLine.Marker)), name, StudioText.Get("ability_screen.save_failed_kept"), exception, modRoot));
				return;
			}
			Debug.Log("STUDIO_ABILITY_SCREEN saved " + id + " into " + modRoot);
			app?.LinkBar?.Say(StudioText.Get("ability_screen.saved_note", ("ability", NameOrNew()), ("mod", StudioMods.Read(modRoot).Name)), false);
			if (listBox != null)
			{
				FillList();
				Relayout();
			}
			Renamed();
			Refresh();
		}

		/// <summary>Saves the ability and its texts into the mod (a running game reading them again); when it is the one the screen was opened for, its id is noted to hand back (OpenedSaved); its id.</summary>
		private string SaveEditor()
		{
			bool isOpened = ReferenceEquals(editor, opened) || (openedId != null && editor.Draft.Id == openedId);
			string before = editor.Draft.Id;
			string id = editor.Save();
			KeepSetupUnder(before, id);
			RememberSaved(id);
			LiveSources.Save(liveSource, editor.Written);
			lastSaved = id;
			if (isOpened)
			{
				openedId = id;
				openedSaved = id;
			}
			return id;
		}

		/// <summary>Saves the ability for a dialog asking before leaving it: null when it was saved, else why it couldn't be (the mod's files can't be written: nothing saved, the screen stays on it).</summary>
		private string TrySave()
		{
			try
			{
				SaveEditor();
				return null;
			}
			catch (Exception exception) when (exception is System.IO.IOException || exception is UnauthorizedAccessException)
			{
				Debug.LogWarning("STUDIO_ABILITY_SCREEN couldn't save " + editor?.Draft.Id + " before leaving: " + exception.Message);
				return exception.Message;
			}
		}

		/// <summary>Before Try in game asks the game, makes it read the ability as it is now, then calls done with why it couldn't or null: while its changes go live (LiveChanges.IsLive), what is unsaved is sent at once as apply (nothing saved; a new ability not changed yet is sent too, as the game has never had it) and done waits for the game's answer; otherwise the ability is saved when it has changes or was never saved (the save sending the mod's reload), or the mod read again when it has none, done waiting for that answer.</summary>
		private void ReadyForTheGame(Action<string> done)
		{
			LiveChanges changes = app?.Live;
			GameLink link = app?.Link;
			if (editor == null || link == null || !link.Connected)
			{
				done(null);
				return;
			}
			Action<GameReply> answered = reply => done(reply == null || reply.Ok ? null : StudioText.Get("show_in_game.cant_send", ("why", reply.Why)));
			if (changes != null && changes.IsLive(modRoot) && editor.IsNew && !editor.Dirty && !sendingNew)
			{
				sendingNew = true;
				LiveSources.Change(liveSource);
			}
			if (changes != null && changes.SendNow(modRoot, answered))
			{
				Debug.Log("STUDIO_ABILITY_SCREEN sent " + editor.Draft.Id + " live for Try in game");
				return;
			}
			bool changed = editor.Dirty || editor.IsNew;
			string problem = SaveForTheGame();
			if (problem != null)
			{
				done(problem);
				return;
			}
			if (changed && changes != null)
			{
				changes.WhenSettled(modRoot, answered);
				return;
			}
			link.Reload(System.IO.Path.GetFileName(modRoot), null, reply => answered(reply));
		}

		/// <summary>The ability saved when it has changes or was never saved, so the game reads it as it is now (its id not handed back: the screen stays); why it couldn't be saved, or null.</summary>
		private string SaveForTheGame()
		{
			if (editor == null || (!editor.Dirty && !editor.IsNew))
			{
				return null;
			}
			try
			{
				string id = SaveEditor();
				Debug.Log("STUDIO_ABILITY_SCREEN saved " + id + " into " + modRoot + " for Try in game");
				Refresh();
				return null;
			}
			catch (Exception exception) when (exception is System.IO.IOException || exception is UnauthorizedAccessException)
			{
				return StudioText.Get("show_in_game.cant_save", ("why", exception.Message));
			}
		}

		/// <summary>Leaves for a quick fight with the ability as it is now, its caster trying it: a part of the screen, so nothing is asked and nothing saved; its unsaved changes (a new one never saved too) stay laid over the mod while the quick fight shows (the screen's live source kept, What happened saying so), so the fight never starts again without them; coming back shows this screen again as it was left (never a new one's kinds again), going elsewhere from the quick fight lets the changes go from the mods folder's content.</summary>
		public void QuickFight()
		{
			ClosePopover();
			StudioApp at = app;
			if (at == null)
			{
				return;
			}
			inQuickFight = true;
			string unsaved = editor != null && (editor.Dirty || editor.IsNew) ? NameOrNew() : null;
			QuickFightPage.OpenForAbility(at, modRoot, character != null ? character.CastUnit : editor?.Caster?.UnitId ?? casterId, editor?.Caster?.UnitId, editor?.Draft.Id, () => at.Show(this), live?.Board?.Setup, unsaved, QuickFightLeft);
		}

		/// <summary>The quick fight opened from the screen was left for another page than this one: the ability's unsaved changes no longer laid over the mod.</summary>
		private void QuickFightLeft()
		{
			inQuickFight = false;
			if (app == null || app.Page != this)
			{
				LiveSources.Remove(liveSource);
			}
		}

		/// <summary>Asks before deleting the ability open (Cancel, or Delete in the danger colour): what goes with it, and which of the mod's characters lose it from their slots; one never saved is only thrown away.</summary>
		public void AskDelete()
		{
			ClosePopover();
			if (editor == null || app == null)
			{
				return;
			}
			string name = NameOrNew();
			string title = StudioText.Get("ability_screen.delete.title", ("name", name));
			if (editor.IsNew)
			{
				app.ShowDialog(new ConfirmDialog(title, StudioText.Get("ability_screen.delete.text_new"), StudioText.Get("ability_screen.delete"), () => DeleteNow()));
				return;
			}
			List<string> users = Users(editor.Draft.Id);
			string text = users.Count == 0 ? StudioText.Get("ability_screen.delete.text") : StudioText.Get("ability_screen.delete.text_used", ("characters", StudioText.List(users)));
			app.ShowDialog(new ConfirmDialog(title, text, StudioText.Get("ability_screen.delete"), () => DeleteNow()));
		}

		/// <summary>Deletes the ability open without asking (AskDelete asks): its files (AbilityDelete, whole or not at all), and its place in each character's slots (the mod's unit files, and the characters open on the workbench), the bar saying which lost it; then the mod's first ability opens, or the screen is left when there is none. What was deleted (null for one never saved, or one that couldn't be deleted: a dialog says it was kept and why).</summary>
		public AbilityDeleted DeleteNow()
		{
			ClosePopover();
			if (editor == null)
			{
				return null;
			}
			string name = NameOrNew();
			AbilityDeleted deleted = null;
			string said = null;
			if (!editor.IsNew)
			{
				string id = editor.Draft.Id;
				List<string> users = Users(id);
				try
				{
					deleted = AbilityDelete.Delete(modRoot, id);
				}
				catch (Exception exception) when (exception is System.IO.IOException || exception is UnauthorizedAccessException)
				{
					Debug.LogWarning("STUDIO_ABILITY_SCREEN couldn't delete " + id + ": " + exception.Message);
					app?.ShowDialog(DeleteDialogs.AbilityFailed(name, exception));
					return null;
				}
				foreach (WorkbenchSession session in OpenUsing(id))
				{
					TakeOut(session, id);
				}
				LiveSources.Save(liveSource, deleted.Files);
				lastSaved = lastSaved == id ? null : lastSaved;
				openedSaved = openedSaved == id ? null : openedSaved;
				string mod = StudioMods.Read(modRoot).Name;
				said = users.Count == 0 ? StudioText.Get("ability_screen.deleted_note", ("ability", name), ("mod", mod)) : StudioText.Get("ability_screen.deleted_used_note", ("ability", name), ("mod", mod), ("characters", StudioText.List(users)));
				Debug.Log("STUDIO_ABILITY_SCREEN deleted " + id + " from " + modRoot + ": " + deleted.Files.Count + " files, units " + string.Join(", ", deleted.Units));
			}
			string next = AbilityFiles.List(modRoot).Select(a => a.id).FirstOrDefault();
			AbilityEditor opened = next != null ? AbilityEditor.Open(modRoot, next, editor.Caster, gameAbilities.Contains) : null;
			if (opened != null)
			{
				UseEditor(opened);
			}
			else
			{
				LiveSources.Remove(liveSource);
				onSaved?.Invoke(openedSaved);
			}
			if (said != null)
			{
				app?.LinkBar?.Say(said, false);
			}
			return deleted;
		}

		/// <summary>The names of the mod's characters that use an ability (in their unit files, or open on the workbench).</summary>
		private List<string> Users(string id)
		{
			List<string> names = new List<string>();
			foreach (string unit in AbilityDelete.UnitsUsing(modRoot, id))
			{
				WorkbenchSession open = WorkbenchSession.Having(modRoot, unit);
				string key = AbilityDelete.NameKeyOf(modRoot, unit);
				string own = key == null ? null : AbilityFiles.Text(modRoot, key, StudioText.Current.Code) ?? AbilityFiles.Text(modRoot, key, StudioText.English);
				string named = LiveNote.NameIn(live?.Content, unit);
				names.Add(open != null ? WorkbenchPage.NameOf(open) : own ?? (named != null && named != unit ? named : unit));
			}
			names.AddRange(OpenUsing(id).Select(WorkbenchPage.NameOf));
			return names.Where(n => !string.IsNullOrEmpty(n)).Distinct().ToList();
		}

		/// <summary>The characters open on the workbench this session in the mod whose slots hold an ability.</summary>
		private List<WorkbenchSession> OpenUsing(string id)
		{
			return LiveSources.Of(modRoot).OfType<WorkbenchSession>().Where(s => s.Draft.BasicAttack == id || s.Draft.Traits.Contains(id) || s.Draft.Picks.Any(p => p.Contains(id))).ToList();
		}

		/// <summary>Takes an ability out of an open character's slots (its basic attack then its parent's).</summary>
		private static void TakeOut(WorkbenchSession session, string id)
		{
			if (session.Draft.BasicAttack == id)
			{
				session.SetBasicAttack(null);
			}
			for (int level = 0; level < session.Draft.Picks.Count; level++)
			{
				for (int at = session.Draft.Picks[level].IndexOf(id); at >= 0; at = session.Draft.Picks[level].IndexOf(id))
				{
					session.SetPick(level, at, null);
				}
			}
			for (int at = session.Draft.Traits.IndexOf(id); at >= 0; at = session.Draft.Traits.IndexOf(id))
			{
				session.SetTrait(at, null);
			}
		}

		/// <summary>What a screen opened in this one's place (a copy made in the library) hands back: this one's (the ability it was opened for, as saved by then), never the copy, which stays out of the opener's slots.</summary>
		private Action<string> HandingBack()
		{
			string saved = openedSaved;
			Action<string> back = onSaved;
			return id => back?.Invoke(saved);
		}

		/// <summary>Leaves (asked first to save when it has changes, or is a new one never saved, as the workbench asks before leaving unsaved work), handing back the id the ability it was opened for was saved as (null when it wasn't).</summary>
		public void Back()
		{
			ClosePopover();
			if (editor != null && (editor.Dirty || editor.IsNew) && app != null)
			{
				app.ShowDialog(new AbilityLeaveDialog(NameOrNew(), TrySave, () => onSaved?.Invoke(openedSaved), () => onSaved?.Invoke(openedSaved), editor.IsNew));
				return;
			}
			onSaved?.Invoke(openedSaved);
		}

		/// <summary>The layout went: when the screen was left (another page shown), the stage goes too, and its unsaved changes stop being laid over the mod unless it was left for its quick fight (QuickFightLeft lets them go if that goes elsewhere).</summary>
		private void Gone()
		{
			if (app == null || app.Page != this)
			{
				if (!inQuickFight)
				{
					LiveSources.Remove(liveSource);
				}
				if (editor != null)
				{
					editor.GameChecked -= GameChecked;
					editor.StopGameChecks();
				}
				live?.Close();
				if (editor != null)
				{
					editor.Changed -= Edited;
				}
			}
		}

		/// <summary>The screen's ability as a live source: its unsaved files (AbilityEditor.Unsaved) while it has changes.</summary>
		private sealed class AbilityLiveSource : ILiveSource
		{
			private readonly AbilitySentenceScreen screen;

			/// <summary>The source of a screen's ability.</summary>
			public AbilityLiveSource(AbilitySentenceScreen screen)
			{
				this.screen = screen;
			}

			/// <summary>The mod's folder.</summary>
			public string ModRoot => screen.modRoot;

			/// <summary>The ability's unsaved files, or null when it has no changes (a new one not changed yet only once Try in game sends it, or while its quick fight shows).</summary>
			public LiveFiles Render()
			{
				AbilityEditor editing = screen.editor;
				return editing == null || !(editing.Dirty || (editing.IsNew && (screen.sendingNew || screen.inQuickFight))) ? null : LiveFiles.Of(screen.modRoot, editing.Unsaved(), null);
			}
		}

		private static void Clear(RectTransform rect)
		{
			if (rect == null)
			{
				return;
			}
			for (int i = rect.childCount - 1; i >= 0; i--)
			{
				GameObject child = rect.GetChild(i).gameObject;
				child.SetActive(false);
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(child);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(child);
				}
			}
		}
	}
}
