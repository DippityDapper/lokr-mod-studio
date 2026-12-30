using System.Linq;
using Lokr.Studio.Ai;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>"Why did it do that", the quick fight's reasoning panel (What happened's Why? on a line the game's AI played): the AI editor's Watch it think made from the decision the AI took in the fight, as it took it (the board then, with everyone's health, the aim ringed; what it picked and why; every option it weighed with its score as a bar and how it was made; what it didn't weigh and why), with Close.</summary>
	public sealed class AiWhyDialog : StudioPage
	{
		/// <summary>The dialog's width, in canvas units.</summary>
		public const float Width = 760f;

		/// <summary>The dialog's height, in canvas units.</summary>
		public const float Height = 860f;

		private readonly FightBeat beat;

		private readonly QuickFightNames names;

		private readonly string heading;

		private AiReasoningView view;

		/// <summary>The panel for a beat the AI chose (its why), naming units and abilities as the fight does, with what What happened said of it.</summary>
		public AiWhyDialog(FightBeat beat, QuickFightNames names, string heading)
		{
			this.beat = beat;
			this.names = names;
			this.heading = heading;
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("quick_fight.why.title", ("unit", UnitName(beat?.why?.unit)));

		/// <summary>The beat whose reasoning it shows.</summary>
		public FightBeat Beat => beat;

		/// <summary>Its reasoning view.</summary>
		public AiReasoningView View => view;

		/// <summary>Lays the dialog out.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			AiUi.Big(panel, Width, Height);
			HorizontalLayoutGroup head = Ui.Row(panel, 12f, null, "Head");
			TextMeshProUGUI title = Ui.Text(head.transform, Title, 28f, true, "text", TextAlignmentOptions.MidlineLeft);
			title.enableWordWrapping = false;
			title.overflowMode = TextOverflowModes.Ellipsis;
			LayoutElement titleSize = Ui.Size(title, flexibleWidth: 1f);
			titleSize.minWidth = 0f;
			titleSize.minHeight = title.GetPreferredValues("Ag").y;
			Ui.Button(head.transform, StudioText.Get("ai.ability.close"), app.CloseDialog, ButtonKind.Primary, 150f);
			if (!string.IsNullOrEmpty(heading))
			{
				WholeText.On(Ui.Text(panel, StudioText.Get("quick_fight.why.played", ("what", heading), ("round", beat?.round ?? 0)), 17f, false, "muted"));
			}
			VerticalLayoutGroup body = Ui.Column(panel, 8f, null, "Body");
			Ui.Size(body, flexibleHeight: 1f, flexibleWidth: 1f);
			AiThinking made = new AiThinking { thinker = beat?.why?.unit };
			if (beat?.why != null)
			{
				made.decisions.Add(beat.why);
				made.start = beat.why.board;
				made.end = beat.why.board;
			}
			view = AiReasoningView.Of(made, UnitName, AbilityName, StudioText.Get("quick_fight.why.intro"));
			view.Build(body.transform);
		}

		/// <summary>A unit's name in the fight by its label (its unit id, #2 for a second of the same), as What happened names it.</summary>
		private string UnitName(string label)
		{
			FightUnitState state = beat?.units?.FirstOrDefault(u => u.label == label);
			if (state != null && names != null)
			{
				return names.Unit(state.index, beat.units);
			}
			string id = (label ?? "").Split('#')[0];
			return names != null ? names.Plain(id) : id;
		}

		private string AbilityName(string id)
		{
			return names != null ? names.Ability(id) : id;
		}
	}
}
