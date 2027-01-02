using System;
using System.Collections;
using System.Text;
using Ironhide.IronJSON;
using Ironhide.Legends.Services.ModServers;
using Ironhide.Legends.Services.UserReports;
using UnityEngine;
using UnityEngine.Networking;

namespace Lokr.Studio.Share
{
	/// <summary>The two requests to a mod server's upload intake: sending a zip with a note, and asking how an upload is doing. Only https, or http to this computer (a test run only this computer), the key as a Bearer token and never followed to another address; polled once a frame, so tests can step it.</summary>
	public static class PublishClient
	{
		/// <summary>What a request got: the upload's record, or why not in words.</summary>
		public sealed class Answer
		{
			/// <summary>The upload as the server told it, or null.</summary>
			public PublishRecord Record;

			/// <summary>Why not, or null.</summary>
			public string Problem;

			/// <summary>The HTTP status (0 when none came).</summary>
			public long Status;
		}

		/// <summary>How many seconds an upload may take.</summary>
		public const int UploadSeconds = 900;

		/// <summary>How many seconds a status may take.</summary>
		public const int StatusSeconds = 30;

		/// <summary>Sends a mod's zip to a server (POST api/upload, multipart "zip" and "note").</summary>
		public static IEnumerator Upload(string server, string key, string fileName, byte[] zip, string note, Action<Answer> done)
		{
			string boundary = "lokr" + Guid.NewGuid().ToString("N");
			string name = fileName.Replace("\"", "_").Replace("\r", "_").Replace("\n", "_");
			byte[] head = Encoding.UTF8.GetBytes("--" + boundary + "\r\nContent-Disposition: form-data; name=\"note\"\r\n\r\n" + (note ?? "") + "\r\n--" + boundary + "\r\nContent-Disposition: form-data; name=\"zip\"; filename=\"" + name + "\"\r\nContent-Type: application/zip\r\n\r\n");
			byte[] tail = Encoding.UTF8.GetBytes("\r\n--" + boundary + "--\r\n");
			byte[] body = new byte[head.Length + zip.Length + tail.Length];
			Buffer.BlockCopy(head, 0, body, 0, head.Length);
			Buffer.BlockCopy(zip, 0, body, head.Length, zip.Length);
			Buffer.BlockCopy(tail, 0, body, head.Length + zip.Length, tail.Length);
			UnityWebRequest request = new UnityWebRequest(server + "api/upload", UnityWebRequest.kHttpVerbPOST)
			{
				uploadHandler = new UploadHandlerRaw(body) { contentType = "multipart/form-data; boundary=" + boundary }
			};
			return Send(request, server, key, UploadSeconds, done);
		}

		/// <summary>Asks how an upload is doing (GET api/uploads/ID).</summary>
		public static IEnumerator Status(string server, string key, string id, Action<Answer> done)
		{
			return Send(new UnityWebRequest(server + "api/uploads/" + id, UnityWebRequest.kHttpVerbGET), server, key, StatusSeconds, done);
		}

		private static IEnumerator Send(UnityWebRequest request, string server, string key, int seconds, Action<Answer> done)
		{
			Answer answer = new Answer();
			using (request)
			{
				if (!ModServerList.MayAsk(request.url, out string why))
				{
					answer.Problem = PublishWords.Address(why);
					done(answer);
					yield break;
				}
				request.downloadHandler = new DownloadHandlerBuffer();
				request.redirectLimit = 0;
				request.timeout = seconds;
				request.SetRequestHeader("User-Agent", BugReportUpload.UserAgent);
				request.SetRequestHeader("Authorization", "Bearer " + key);
				UnityWebRequestAsyncOperation operation = request.SendWebRequest();
				while (!operation.isDone)
				{
					yield return null;
				}
				answer.Status = request.responseCode;
				JSONNode node = Parse(request.downloadHandler.text);
				if (request.responseCode >= 200 && request.responseCode < 300)
				{
					answer.Record = PublishRecord.From(node, server);
					answer.Problem = answer.Record == null ? StudioText.Get("publish.problem.answer") : null;
				}
				else if (node != null && node.IsObject && node.HasKey("error"))
				{
					answer.Problem = StudioText.Get("publish.problem.refused", ("why", PublishWords.Plain(node["error"].Value)));
				}
				else if (request.responseCode > 0)
				{
					answer.Problem = StudioText.Get("publish.problem.status", ("status", request.responseCode));
				}
				else
				{
					answer.Problem = StudioText.Get("publish.problem.unreachable", ("why", PublishWords.Plain(request.error)));
				}
				if (answer.Problem != null)
				{
					Debug.LogWarning("STUDIO_SHARE publishing: " + server + " answered " + answer.Status + ": " + answer.Problem);
				}
			}
			done(answer);
		}

		private static JSONNode Parse(string text)
		{
			try
			{
				return string.IsNullOrWhiteSpace(text) ? null : JSONNode.Parse(text);
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				return null;
			}
		}
	}
}
