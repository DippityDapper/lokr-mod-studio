using System;
using System.Collections;
using System.IO;
using Lokr.Studio.Share;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>Share's Publish card: the server's address and the modder's invite key (masked), who mod.json says made it, a note to the reviewer, Send for review (once the checks allow the zip) and the mod's latest upload as the server tells it, asked again when the page opens and by Check status.</summary>
	public sealed partial class SharePage
	{
		private bool sending;

		private bool asking;

		private bool asked;

		private string note = "";

		private string publishProblem;

		private string statusProblem;

		/// <summary>Whether an upload or a status question is going.</summary>
		public bool Talking => sending || asking;

		/// <summary>The note sent with the next upload.</summary>
		public string Note
		{
			get => note;
			set => note = value ?? "";
		}

		/// <summary>Why the last Send for review failed, or null.</summary>
		public string PublishProblem => publishProblem;

		/// <summary>Why the last status question failed, or null.</summary>
		public string StatusProblem => statusProblem;

		/// <summary>Why the mod can't be sent now (a sentence), or null.</summary>
		public string PublishRefusal
		{
			get
			{
				if (sending)
				{
					return StudioText.Get("publish.why.sending");
				}
				PublishRecord last = PublishRecord.Read(mod.Root);
				if (last != null && last.State == "waiting" && last.Version == mod.Version && CanAsk(last))
				{
					return StudioText.Get("publish.why.waiting", ("version", mod.Version));
				}
				if (Refusal != null)
				{
					return Refusal;
				}
				if (PublishSettings.Key == null)
				{
					return StudioText.Get("publish.why.no_key");
				}
				ModManifestDraft manifest = ModManifestDraft.Read(mod.Root, out string _);
				string author = (manifest?.Author ?? "").Trim();
				if (author.Length == 0)
				{
					return StudioText.Get("publish.why.no_author");
				}
				string name = PublishSettings.KnownName;
				if (name != null && !string.Equals(name, author, StringComparison.OrdinalIgnoreCase))
				{
					return StudioText.Get("publish.why.author", ("author", author), ("name", name));
				}
				return null;
			}
		}

		private void PublishCard(RectTransform column)
		{
			VerticalLayoutGroup card = Ui.Card(column, Ui.Pad(24, 24, 18, 22), 10f);
			card.name = "Publish";
			UiAnchors.Register("share.publish", card);
			Ui.Text(card.transform, StudioText.Get("publish.title"), 26f, true, "text");
			Ui.Text(card.transform, StudioText.Get("publish.text"), Ui.BodySize - 4f, false, "muted");
			HorizontalLayoutGroup server = Field(card.transform, "Server row", StudioText.Get("publish.server"));
			TypedBox.Text(server.transform, "Publish server", null, PublishSettings.Server, typed => Typed(PublishSettings.SetServer(typed)), 420f, 20f);
			Ui.Space(server.transform);
			HorizontalLayoutGroup key = Field(card.transform, "Key row", StudioText.Get("publish.key"));
			TypedBox box = TypedBox.Text(key.transform, "Publish key", null, PublishSettings.Key ?? "", typed => Typed(PublishSettings.SetKey(typed)), 420f, 20f, StudioText.Get("publish.key_hint"));
			box.Field.contentType = TMP_InputField.ContentType.Password;
			box.Field.ForceLabelUpdate();
			Ui.Space(key.transform);
			Ui.Text(card.transform, StudioText.Get("publish.key_note"), Ui.BodySize - 4f, false, "muted");
			ModManifestDraft manifest = ModManifestDraft.Read(mod.Root, out string _);
			HorizontalLayoutGroup author = Field(card.transform, "Publish author row", StudioText.Get("publish.author"));
			TypedBox.Text(author.transform, "Publish author", null, manifest?.Author ?? "", typed => Write(d => d.SetAuthor(typed)), 300f, 20f, StudioText.Get("publish.author_hint"));
			Ui.Space(author.transform);
			HorizontalLayoutGroup noted = Field(card.transform, "Note row", StudioText.Get("publish.note"));
			TMP_InputField written = Ui.TextField(noted.transform, StudioText.Get("publish.note_hint"), note, typed => note = typed);
			written.name = "Publish note";
			written.characterLimit = 1000;
			written.pointSize = 20f;
			written.textComponent.fontSize = 20f;
			string why = PublishRefusal;
			ThemedButton send = Ui.Button(card.transform, sending ? StudioText.Get("publish.sending") : StudioText.Get("publish.send"), Publish, ButtonKind.Go);
			send.name = "Send for review";
			send.interactable = why == null;
			Ui.WhyDisabled(send, () => StudioText.Sentence(PublishRefusal ?? ""));
			if (why != null)
			{
				Ui.Text(card.transform, StudioText.Sentence(why), Ui.BodySize - 4f, false, "muted").name = "Publish why not";
			}
			if (publishProblem != null)
			{
				Said(card.transform, publishProblem, Ui.BodySize - 2f, "error", "Publish problem");
			}
			Latest(card.transform);
			if (Application.isPlaying && app != null && !asked && !Talking && CanAsk(PublishRecord.Read(mod.Root)))
			{
				app.StartCoroutine(Asking());
			}
		}

		private void Latest(Transform card)
		{
			PublishRecord record = PublishRecord.Read(mod.Root);
			if (record == null)
			{
				return;
			}
			Ui.Text(card, StudioText.Get("publish.latest"), 20f, true, "text");
			string color = record.State == "approved" ? "ok" : record.State == "waiting" ? "text" : "error";
			Said(card, StudioText.Get("publish.latest_line", ("version", record.Version), ("state", PublishWords.State(record.State))), 22f, color, "Upload state");
			if (!string.IsNullOrEmpty(record.Reason))
			{
				Said(card, StudioText.Get("publish.reason", ("reason", record.Reason)), Ui.BodySize - 2f, "text", "Upload reason");
			}
			Said(card, StudioText.Get("publish.sent", ("when", PublishWords.When(record.Received)), ("server", record.Server), ("id", record.Id)), Ui.BodySize - 4f, "muted", "Upload sent");
			if (statusProblem != null)
			{
				Said(card, statusProblem, Ui.BodySize - 4f, "error", "Status problem");
			}
			if (!CanAsk(record))
			{
				Said(card, StudioText.Get("publish.other_server", ("server", record.Server)), Ui.BodySize - 4f, "muted", "Status not asked");
				return;
			}
			HorizontalLayoutGroup row = Ui.Row(card, 12f, null, "Status row");
			ThemedButton check = WorkbenchUi.Small(row.transform, asking ? StudioText.Get("publish.checking") : StudioText.Get("publish.check"), CheckStatus, ButtonKind.Plain, 170f, 42f);
			check.name = "Check status";
			check.interactable = !Talking;
			Ui.Space(row.transform);
		}

		private static bool CanAsk(PublishRecord record)
		{
			return record != null && record.Server == PublishSettings.Server && PublishSettings.Key != null;
		}

		private static HorizontalLayoutGroup Field(Transform card, string name, string label)
		{
			HorizontalLayoutGroup row = Ui.Row(card, 12f, null, name);
			row.childAlignment = TextAnchor.UpperLeft;
			Label(row.transform, label);
			return row;
		}

		/// <summary>A line that may hold a server's own words, shown as typed (no rich text).</summary>
		private static void Said(Transform card, string words, float size, string color, string name)
		{
			TextMeshProUGUI text = Ui.Text(card, words, size, false, color);
			text.richText = false;
			text.name = name;
		}

		private string Typed(string why)
		{
			if (why != null)
			{
				return why;
			}
			publishProblem = null;
			statusProblem = null;
			asked = false;
			if (Application.isPlaying && app != null)
			{
				app.StartCoroutine(NextFrame());
			}
			else
			{
				Again();
			}
			return null;
		}

		/// <summary>Sends the mod for review, when nothing stops it.</summary>
		public void Publish()
		{
			if (PublishRefusal == null && app != null)
			{
				app.StartCoroutine(Publishing());
			}
		}

		/// <summary>Makes the zip as Share would, sends it with the note, and keeps what the server answered.</summary>
		public IEnumerator Publishing()
		{
			if (PublishRefusal != null)
			{
				yield break;
			}
			string server = PublishSettings.Server;
			string key = PublishSettings.Key;
			string author = ModManifestDraft.Read(mod.Root, out string _)?.Author;
			byte[] bytes = null;
			string name = null;
			publishProblem = null;
			string temporary = Path.Combine(Application.temporaryCachePath, "publish-" + Guid.NewGuid().ToString("N"));
			try
			{
				string made = ShareZip.Write(mod.Root, temporary);
				name = Path.GetFileName(made);
				bytes = File.ReadAllBytes(made);
			}
			catch (Exception exception) when (exception is ArgumentException || exception is IOException || exception is UnauthorizedAccessException)
			{
				publishProblem = StudioText.Sentence(StudioText.Get("share.zip.failed", ("why", exception.Message)));
			}
			finally
			{
				if (Directory.Exists(temporary))
				{
					Directory.Delete(temporary, true);
				}
			}
			if (bytes == null)
			{
				Again();
				yield break;
			}
			sending = true;
			Again();
			PublishClient.Answer answer = null;
			IEnumerator work = PublishClient.Upload(server, key, name, bytes, note.Trim(), a => answer = a);
			while (work.MoveNext())
			{
				yield return work.Current;
			}
			sending = false;
			if (answer.Record != null)
			{
				answer.Record.Save(mod.Root);
				PublishSettings.SetKnownName(author);
				ShareNotes.Shared(mod.Root, mod.Version, ShareNotes.LastZip(mod.Root));
				report?.Add(ShareChecks.Shared(mod.Version));
				report?.Sort();
				shareAnyway = false;
				asked = true;
				statusProblem = null;
				note = "";
				StudioSound.Play("click");
			}
			else
			{
				publishProblem = StudioText.Sentence(answer.Problem);
			}
			Again();
		}

		/// <summary>Asks the server how the latest upload is doing.</summary>
		public void CheckStatus()
		{
			if (!Talking && app != null)
			{
				app.StartCoroutine(Asking());
			}
		}

		/// <summary>Asks the server how the latest upload is doing and keeps its answer.</summary>
		public IEnumerator Asking()
		{
			PublishRecord record = PublishRecord.Read(mod.Root);
			if (Talking || !CanAsk(record))
			{
				yield break;
			}
			asking = true;
			asked = true;
			statusProblem = null;
			Again();
			PublishClient.Answer answer = null;
			IEnumerator work = PublishClient.Status(record.Server, PublishSettings.Key, record.Id, a => answer = a);
			while (work.MoveNext())
			{
				yield return work.Current;
			}
			asking = false;
			if (answer.Record != null)
			{
				answer.Record.Save(mod.Root);
			}
			else
			{
				statusProblem = StudioText.Sentence(answer.Problem);
			}
			Again();
		}
	}
}
