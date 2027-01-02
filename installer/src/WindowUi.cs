using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

namespace Lokr.Installer
{
	/// <summary>The installer's window on Windows (double-clicked): the game it found, where the modded game goes, Steam's Play (in developer mode), then the work with its progress and lines, asking to close Steam when its Play button is set, and the end: press Play in Steam, open LoKR Mod Studio.</summary>
	internal sealed class WindowUi : Form, IUi
	{
		private readonly Plan plan;

		private readonly bool installed;

		private readonly Panel setupPage = new Panel { Dock = DockStyle.Fill };

		private readonly Panel workPage = new Panel { Dock = DockStyle.Fill, Visible = false };

		private readonly Label gameLabel = new Label { AutoSize = true, MaximumSize = new Size(580, 0), Margin = new Padding(0, 0, 0, 8) };

		private readonly TextBox folderBox = new TextBox { Width = 440 };

		private readonly CheckBox playBox = new CheckBox { Text = "Steam's Play button starts the modded game", AutoSize = true, Checked = true };

		private readonly CheckBox progressBox = new CheckBox { Text = "Copy my Steam saves into the modded game (your Steam saves aren't changed)", AutoSize = true, Checked = true, MaximumSize = new Size(580, 0) };

		private readonly CheckBox devBox = new CheckBox { Text = "in developer mode, so LoKR Mod Studio connects to it", AutoSize = true, Checked = true, Margin = new Padding(24, 0, 0, 6) };

		private readonly Label phaseLabel = new Label { AutoSize = true, Font = new Font(SystemFonts.MessageBoxFont.FontFamily, 11f, FontStyle.Bold), MaximumSize = new Size(580, 0) };

		private readonly ProgressBar progress = new ProgressBar { Width = 580, Height = 18, Maximum = 1000 };

		private readonly Label downloadLabel = new Label { AutoSize = true, MaximumSize = new Size(580, 0) };

		private readonly TextBox lines = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Width = 580, Height = 210, Font = new Font(FontFamily.GenericMonospace, 8.5f) };

		private readonly Panel steamPanel = new Panel { Width = 580, Height = 64, Visible = false, BackColor = Color.FromArgb(255, 244, 214) };

		private readonly Label steamLabel = new Label { AutoSize = true, MaximumSize = new Size(456, 0), Location = new Point(8, 8) };

		private readonly FlowLayoutPanel endButtons = new FlowLayoutPanel { AutoSize = true, Visible = false, FlowDirection = FlowDirection.LeftToRight };

		private Button installButton;

		private volatile bool skipWait;

		private volatile bool working;

		private WindowUi(Plan plan)
		{
			this.plan = plan;
			installed = Setup.Installed(plan.Workspace);
			Text = "LoKR Moddable installer";
			FormBorderStyle = FormBorderStyle.FixedDialog;
			MaximizeBox = false;
			StartPosition = FormStartPosition.CenterScreen;
			AutoScaleMode = AutoScaleMode.Dpi;
			AutoScaleDimensions = new SizeF(96f, 96f);
			ClientSize = new Size(620, 470);
			Font = SystemFonts.MessageBoxFont;
			using (Stream icon = Assembly.GetExecutingAssembly().GetManifestResourceStream("icon.ico"))
			{
				if (icon != null)
				{
					Icon = new Icon(icon);
				}
			}
			BuildSetupPage();
			BuildWorkPage();
			FormClosing += (s, e) =>
			{
				if (!working)
				{
					return;
				}
				if (MessageBox.Show(this, "Stop the installer? Running it again goes on from where it stopped.", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
				{
					e.Cancel = true;
					return;
				}
				skipWait = true;
				Builder.StopRunning();
			};
			Controls.Add(workPage);
			Controls.Add(setupPage);
		}

		/// <summary>Shows the window until it is closed (uninstall: opening on its uninstall question, as Settings > Apps' Uninstall does); the exit code.</summary>
		internal static int Run(Plan plan, bool uninstall)
		{
			Application.EnableVisualStyles();
			Application.SetCompatibleTextRenderingDefault(false);
			WindowUi window = new WindowUi(plan);
			if (uninstall && window.installed)
			{
				window.Shown += (s, e) => window.Start(true);
			}
			Application.Run(window);
			return 0;
		}

		private static FlowLayoutPanel Column()
		{
			return new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(18, 14, 18, 10), AutoScroll = true };
		}

		private static Label Words(string text, float size = 0f, bool bold = false)
		{
			Label label = new Label { Text = text, AutoSize = true, MaximumSize = new Size(580, 0), Margin = new Padding(0, 0, 0, 8) };
			if (size > 0f || bold)
			{
				label.Font = new Font(SystemFonts.MessageBoxFont.FontFamily, size > 0f ? size : SystemFonts.MessageBoxFont.Size, bold ? FontStyle.Bold : FontStyle.Regular);
			}
			return label;
		}

		private static Button MakeButton(string text, EventHandler click)
		{
			Button button = new Button { Text = text, AutoSize = true, MinimumSize = new Size(96, 30), Padding = new Padding(6, 0, 6, 0) };
			button.Click += click;
			return button;
		}

		private void BuildSetupPage()
		{
			FlowLayoutPanel column = Column();
			column.Controls.Add(Words("LoKR Moddable", 16f, true));
			column.Controls.Add(Words("Legends of Kingdom Rush with mods, and LoKR Mod Studio to make them: a modded copy of your Steam game, built on this computer from your own copy. Your Steam game itself, its saves and Steam Cloud aren't changed."));
			column.Controls.Add(Words("Your game", 0f, true));
			ShowGame();
			column.Controls.Add(gameLabel);
			if (plan.Game == null)
			{
				column.Controls.Add(MakeButton("Find the game's folder...", (s, e) => FindGame()));
			}
			column.Controls.Add(Words("Put the modded game in", 0f, true));
			FlowLayoutPanel folderRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, 8) };
			folderBox.Text = plan.Workspace;
			folderRow.Controls.Add(folderBox);
			folderRow.Controls.Add(MakeButton("Browse...", (s, e) => Browse()));
			column.Controls.Add(folderRow);
			playBox.Checked = plan.Play;
			devBox.Checked = plan.Dev;
			devBox.Enabled = plan.Play;
			playBox.CheckedChanged += (s, e) => devBox.Enabled = playBox.Checked;
			column.Controls.Add(playBox);
			column.Controls.Add(devBox);
			progressBox.Checked = plan.SteamProgress;
			if (Setup.CopyHasNoSaves(plan.Game))
			{
				column.Controls.Add(progressBox);
			}
			column.Controls.Add(Words(installed
				? "It is installed there already: Update makes it again from what changed (your mods are kept), Uninstall takes it out."
				: "The first install takes about five minutes and about 6 GB of disk; it downloads Python and the .NET runtime (about 50 MB) and AssetRipper, each checked against its pinned file."));
			FlowLayoutPanel buttons = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 6, 0, 0) };
			installButton = MakeButton(installed ? "Update" : "Install", (s, e) => Start(false));
			installButton.Enabled = plan.Game != null;
			AcceptButton = installButton;
			buttons.Controls.Add(installButton);
			if (installed)
			{
				buttons.Controls.Add(MakeButton("Uninstall", (s, e) => Start(true)));
			}
			buttons.Controls.Add(MakeButton("Close", (s, e) => Close()));
			column.Controls.Add(buttons);
			setupPage.Controls.Add(column);
		}

		private void ShowGame()
		{
			gameLabel.Text = plan.Game != null ? plan.Game.Folder : "Not found in Steam's libraries: install Legends of Kingdom Rush from Steam, or find its folder.";
			gameLabel.ForeColor = plan.Game != null ? SystemColors.ControlText : Color.DarkRed;
		}

		private void BuildWorkPage()
		{
			FlowLayoutPanel column = Column();
			column.Controls.Add(phaseLabel);
			column.Controls.Add(progress);
			column.Controls.Add(downloadLabel);
			Button skip = MakeButton("Skip", (s, e) => skipWait = true);
			skip.Location = new Point(476, 16);
			steamPanel.Controls.Add(steamLabel);
			steamPanel.Controls.Add(skip);
			column.Controls.Add(steamPanel);
			column.Controls.Add(lines);
			column.Controls.Add(endButtons);
			workPage.Controls.Add(column);
		}

		private void FindGame()
		{
			using (FolderBrowserDialog dialog = new FolderBrowserDialog { Description = "The Legends of Kingdom Rush folder (the one holding legends.exe)" })
			{
				if (dialog.ShowDialog(this) == DialogResult.OK && SteamGame.IsGame(dialog.SelectedPath))
				{
					plan.Game = SteamGame.At(dialog.SelectedPath, plan.Game?.Steam);
					ShowGame();
					installButton.Enabled = true;
				}
			}
		}

		private void Browse()
		{
			using (FolderBrowserDialog dialog = new FolderBrowserDialog { Description = "Where the modded game goes (a \"LoKR Moddable\" folder is made in it)" })
			{
				if (dialog.ShowDialog(this) == DialogResult.OK)
				{
					folderBox.Text = Path.Combine(dialog.SelectedPath, "LoKR Moddable");
				}
			}
		}

		private void Start(bool uninstall)
		{
			if (uninstall && MessageBox.Show(this, "Uninstall LoKR Moddable from " + folderBox.Text + "?\n\nSteam's Play button starts your Steam game again; the modded game, its shortcuts and the installer's files are removed. Your mods in its Mods folder are kept.", Text, MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK)
			{
				return;
			}
			plan.Workspace = folderBox.Text.Trim();
			plan.Play = playBox.Checked;
			plan.Dev = playBox.Checked && devBox.Checked;
			plan.SteamProgress = progressBox.Checked && Setup.CopyHasNoSaves(plan.Game);
			setupPage.Visible = false;
			workPage.Visible = true;
			phaseLabel.Text = uninstall ? "Uninstalling" : "Installing";
			new Thread(() => Work(uninstall)) { IsBackground = true }.Start();
		}

		private void Work(bool uninstall)
		{
			Setup setup = new Setup(this, plan);
			working = true;
			try
			{
				if (uninstall)
				{
					setup.Uninstall();
					OnUi(() => Finish("Uninstalled.", false, null));
				}
				else
				{
					Outcome outcome = setup.Install();
					OnUi(() => Finish(outcome.Message, false, outcome));
				}
			}
			catch (SetupException error)
			{
				OnUi(() => Finish(error.Message, true, null));
			}
			catch (Exception error)
			{
				OnUi(() => Finish("The installer failed: " + error.Message, true, null));
			}
			finally
			{
				working = false;
			}
		}

		private void Finish(string message, bool failed, Outcome outcome)
		{
			phaseLabel.Text = message;
			phaseLabel.ForeColor = failed ? Color.DarkRed : Color.DarkGreen;
			downloadLabel.Text = outcome != null ? "LoKR Mod Studio: the \"LoKR Mod Studio\" shortcut on your desktop and in the Start menu. Your mods go in " + outcome.Mods + "." : "";
			if (!failed)
			{
				progress.Value = progress.Maximum;
			}
			if (outcome != null)
			{
				string studio = Path.Combine(outcome.Workspace, "game", "lokr-mod-studio.exe");
				endButtons.Controls.Add(MakeButton("Open LoKR Mod Studio", (s, e) => Platform.Start(studio, null, Path.GetDirectoryName(studio))));
				endButtons.Controls.Add(MakeButton("Open the Mods folder", (s, e) => Platform.Show(outcome.Mods)));
			}
			endButtons.Controls.Add(MakeButton("Close", (s, e) => Close()));
			endButtons.Visible = true;
		}

		private void OnUi(Action action)
		{
			if (IsDisposed)
			{
				return;
			}
			if (InvokeRequired)
			{
				BeginInvoke(action);
			}
			else
			{
				action();
			}
		}

		/// <summary>A line, added to the window's list.</summary>
		public void Say(string line)
		{
			OnUi(() => lines.AppendText(line + Environment.NewLine));
		}

		/// <summary>The overall progress.</summary>
		public void Progress(string title, int done, int total)
		{
			OnUi(() =>
			{
				phaseLabel.Text = title;
				progress.Value = total > 0 ? Math.Min(progress.Maximum, done * progress.Maximum / total) : 0;
				downloadLabel.Text = "";
			});
		}

		/// <summary>A download's progress.</summary>
		public void Download(string what, long done, long total)
		{
			OnUi(() => downloadLabel.Text = what + ": " + Fetcher.Megabytes(done) + " of " + Fetcher.Megabytes(total));
		}

		/// <summary>Asks a yes-or-no question in a message box over the window.</summary>
		public bool Confirm(string question, bool yes)
		{
			bool answer = yes;
			Invoke((Action)(() => answer = MessageBox.Show(this, question, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question, yes ? MessageBoxDefaultButton.Button1 : MessageBoxDefaultButton.Button2) == DialogResult.Yes));
			Say(question.Replace("\n", " ") + " " + (answer ? "Yes." : "No."));
			return answer;
		}

		/// <summary>Asks to close Steam (a note with Skip) and waits.</summary>
		public bool WaitForSteam(string why)
		{
			return Wait("Close Steam (in Steam: the Steam menu > Exit) " + why + ". The installer goes on by itself once Steam is closed.", SteamGame.Running);
		}

		/// <summary>Asks to close the modded game and Mod Studio and waits.</summary>
		public bool WaitForCopyClosed(Func<bool> stillOpen)
		{
			return Wait("Close the modded game and LoKR Mod Studio so the installer can go on. It goes on by itself once they are closed.", stillOpen);
		}

		private bool Wait(string text, Func<bool> running)
		{
			skipWait = false;
			OnUi(() =>
			{
				steamLabel.Text = text;
				steamPanel.Visible = true;
			});
			Say(text);
			while (running() && !skipWait)
			{
				Thread.Sleep(1000);
			}
			OnUi(() => steamPanel.Visible = false);
			return !skipWait;
		}
	}
}
