using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace Lokr.Studio
{
	/// <summary>A local stand-in for the report server, for Mod Studio's tests and its -capture-report pictures (never the real server): an HttpListener on 127.0.0.1 at a free port answering every request with the answer set (a status, a JSON body and headers, or none at all), reading bodies as slowly as told (so a send's progress shows), and keeping each request (its headers and multipart parts) to look at. BugReportUpload.TestAddress = Address points Mod Studio at it.</summary>
	public sealed class ReportTestServer : IDisposable
	{
		/// <summary>A request as the server got it.</summary>
		public sealed class Received
		{
			/// <summary>The method.</summary>
			public string method;

			/// <summary>The path asked for.</summary>
			public string path;

			/// <summary>The headers by name, any case.</summary>
			public Dictionary<string, string> headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

			/// <summary>The body as sent.</summary>
			public byte[] body = new byte[0];

			/// <summary>The multipart parts by name: their bytes.</summary>
			public Dictionary<string, byte[]> parts = new Dictionary<string, byte[]>(StringComparer.Ordinal);

			/// <summary>The multipart parts' names, in the order sent.</summary>
			public List<string> order = new List<string>();

			/// <summary>A text part as UTF-8, or null when it wasn't sent.</summary>
			public string Text(string name)
			{
				return parts.TryGetValue(name, out byte[] bytes) ? Encoding.UTF8.GetString(bytes) : null;
			}
		}

		private readonly HttpListener listener = new HttpListener();

		private readonly Thread thread;

		private readonly List<Received> requests = new List<Received>();

		private readonly ManualResetEvent stopping = new ManualResetEvent(false);

		private int status = 200;

		private string body = "{\"id\": \"20261225-test01\", \"bytes\": 1}";

		private Dictionary<string, string> headers = new Dictionary<string, string>();

		private bool silent;

		/// <summary>The port it listens on.</summary>
		public int Port { get; }

		/// <summary>Its upload address (http://127.0.0.1:port/api/report).</summary>
		public string Address => "http://127.0.0.1:" + Port + "/api/report";

		/// <summary>How many bytes of a body it reads a second (0: as fast as they come).</summary>
		public int ReadBytesPerSecond { get; set; }

		/// <summary>How long it waits after reading a body before answering, in milliseconds.</summary>
		public int AnswerDelayMilliseconds { get; set; }

		/// <summary>The requests so far, oldest first.</summary>
		public IReadOnlyList<Received> Requests
		{
			get
			{
				lock (requests)
				{
					return requests.ToList();
				}
			}
		}

		/// <summary>Starts listening on a free port of 127.0.0.1, answering 200 with an id until told otherwise.</summary>
		public ReportTestServer()
		{
			Port = FreePort();
			listener.Prefixes.Add("http://127.0.0.1:" + Port + "/");
			listener.Start();
			thread = new Thread(Serve)
			{
				IsBackground = true,
				Name = "Studio report test server"
			};
			thread.Start();
		}

		/// <summary>A port of 127.0.0.1 nothing listens on now.</summary>
		public static int FreePort()
		{
			TcpListener probe = new TcpListener(IPAddress.Loopback, 0);
			probe.Start();
			int port = ((IPEndPoint)probe.LocalEndpoint).Port;
			probe.Stop();
			return port;
		}

		/// <summary>Answers from now on with a status, a JSON body and headers (name, value, name, value, ...).</summary>
		public void Answer(int code, string json, params string[] nameValues)
		{
			Dictionary<string, string> made = new Dictionary<string, string>();
			for (int i = 0; i + 1 < nameValues.Length; i += 2)
			{
				made[nameValues[i]] = nameValues[i + 1];
			}
			lock (requests)
			{
				status = code;
				body = json;
				headers = made;
				silent = false;
			}
		}

		/// <summary>From now on takes requests and never answers them (until disposed).</summary>
		public void NeverAnswer()
		{
			lock (requests)
			{
				silent = true;
			}
		}

		/// <summary>Stops listening.</summary>
		public void Dispose()
		{
			stopping.Set();
			try
			{
				listener.Stop();
				listener.Close();
			}
			catch (Exception)
			{
			}
		}

		private void Serve()
		{
			while (!stopping.WaitOne(0))
			{
				HttpListenerContext context;
				try
				{
					context = listener.GetContext();
				}
				catch (Exception)
				{
					return;
				}
				ThreadPool.QueueUserWorkItem(_ => Handle(context));
			}
		}

		private void Handle(HttpListenerContext context)
		{
			try
			{
				Received got = new Received
				{
					method = context.Request.HttpMethod,
					path = context.Request.Url.AbsolutePath
				};
				foreach (string name in context.Request.Headers.AllKeys)
				{
					got.headers[name] = context.Request.Headers[name];
				}
				got.body = ReadBody(context.Request.InputStream);
				ReadParts(got, context.Request.ContentType ?? "");
				int code;
				string json;
				Dictionary<string, string> extra;
				bool quiet;
				lock (requests)
				{
					requests.Add(got);
					code = status;
					json = body;
					extra = headers;
					quiet = silent;
				}
				if (quiet)
				{
					stopping.WaitOne();
					context.Response.Abort();
					return;
				}
				if (AnswerDelayMilliseconds > 0 && stopping.WaitOne(AnswerDelayMilliseconds))
				{
					context.Response.Abort();
					return;
				}
				byte[] answer = Encoding.UTF8.GetBytes(json ?? "");
				context.Response.StatusCode = code;
				context.Response.ContentType = "application/json";
				foreach (KeyValuePair<string, string> header in extra)
				{
					context.Response.AddHeader(header.Key, header.Value);
				}
				context.Response.ContentLength64 = answer.Length;
				context.Response.OutputStream.Write(answer, 0, answer.Length);
				context.Response.OutputStream.Close();
			}
			catch (Exception)
			{
				try
				{
					context.Response.Abort();
				}
				catch (Exception)
				{
				}
			}
		}

		/// <summary>A body read whole, at ReadBytesPerSecond when set.</summary>
		private byte[] ReadBody(Stream input)
		{
			using (MemoryStream read = new MemoryStream())
			{
				int chunk = ReadBytesPerSecond > 0 ? Math.Max(1024, ReadBytesPerSecond / 20) : 65536;
				byte[] buffer = new byte[chunk];
				int count;
				while ((count = input.Read(buffer, 0, buffer.Length)) > 0)
				{
					read.Write(buffer, 0, count);
					if (ReadBytesPerSecond > 0 && stopping.WaitOne(Math.Max(1, count * 1000 / ReadBytesPerSecond)))
					{
						break;
					}
				}
				return read.ToArray();
			}
		}

		/// <summary>Splits a multipart/form-data body into its named parts.</summary>
		public static void ReadParts(Received got, string contentType)
		{
			const string marker = "boundary=";
			int at = contentType.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
			if (at < 0 || got.body == null)
			{
				return;
			}
			string boundary = contentType.Substring(at + marker.Length).Trim().Trim('"');
			byte[] dash = Encoding.ASCII.GetBytes("--" + boundary);
			byte[] split = Encoding.ASCII.GetBytes("\r\n\r\n");
			int start = Find(got.body, dash, 0);
			while (start >= 0)
			{
				int headerStart = start + dash.Length;
				if (headerStart + 2 <= got.body.Length && got.body[headerStart] == '-' && got.body[headerStart + 1] == '-')
				{
					return;
				}
				headerStart += 2;
				int headerEnd = Find(got.body, split, headerStart);
				if (headerEnd < 0)
				{
					return;
				}
				int next = Find(got.body, dash, headerEnd + split.Length);
				if (next < 0)
				{
					return;
				}
				string partHeaders = Encoding.UTF8.GetString(got.body, headerStart, headerEnd - headerStart);
				int dataStart = headerEnd + split.Length;
				byte[] data = new byte[Math.Max(0, next - 2 - dataStart)];
				Array.Copy(got.body, dataStart, data, 0, data.Length);
				string name = NameOf(partHeaders);
				if (name != null)
				{
					got.parts[name] = data;
					got.order.Add(name);
				}
				start = next;
			}
		}

		private static string NameOf(string partHeaders)
		{
			const string marker = "name=\"";
			int at = partHeaders.IndexOf(marker, StringComparison.Ordinal);
			if (at < 0)
			{
				return null;
			}
			int end = partHeaders.IndexOf('"', at + marker.Length);
			return end < 0 ? null : partHeaders.Substring(at + marker.Length, end - at - marker.Length);
		}

		private static int Find(byte[] haystack, byte[] needle, int from)
		{
			for (int i = Math.Max(0, from); i <= haystack.Length - needle.Length; i++)
			{
				int j = 0;
				while (j < needle.Length && haystack[i + j] == needle[j])
				{
					j++;
				}
				if (j == needle.Length)
				{
					return i;
				}
			}
			return -1;
		}
	}
}
