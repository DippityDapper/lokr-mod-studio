using System;
using System.Collections;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.Services.Releases;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>Telling of a newer release (ReleaseNotice, ReleaseCheck): release versions read and compared (a pre-release's suffix, odd or missing tags, the copy's own version missing), GitHub's list read for the newest (drafts and odd tags passed over, pre-releases counted), where it asks (never GitHub from a test run, only a loopback override), the once-a-day rule, Not now, and a local test server (BugReportTestServer) answering, failing or not there at all; never GitHub itself.</summary>
public class ReleaseNoticeTests
{
	private string root;

	private BugReportTestServer server;

	private static readonly DateTime Noon = new DateTime(2026, 12, 31, 12, 0, 0, DateTimeKind.Utc);

	private const string Releases = "[{\"tag_name\": \"v0.3.0-rc1\", \"draft\": false, \"prerelease\": true}, {\"tag_name\": \"v0.4.0\", \"draft\": true, \"prerelease\": false}, {\"tag_name\": \"v0.2.0\", \"draft\": false, \"prerelease\": true, \"html_url\": \"https://example.invalid/v0.2.0\"}, {\"tag_name\": \"nightly\", \"draft\": false}, {\"name\": \"no tag\"}, {\"tag_name\": \"v0.1.0\", \"draft\": false, \"prerelease\": true}]";

	[SetUp]
	public void Folder()
	{
		root = Path.Combine(Application.temporaryCachePath, "ReleaseNoticeTests", Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(root);
	}

	[TearDown]
	public void Clean()
	{
		ReleaseNotice.TestAddress = null;
		ReleaseNotice.TestVersion = null;
		server?.Dispose();
		server = null;
		if (Directory.Exists(root))
		{
			Directory.Delete(root, true);
		}
	}

	/// <summary>The test server's address for GitHub's list.</summary>
	private string Address => "http://127.0.0.1:" + server.Port + "/repos/owner/repo/releases?per_page=10";

	/// <summary>Steps a check until its question ended (at most 30 s), then gives Tick's answer.</summary>
	private static IEnumerator Answer(ReleaseCheck check, Action<bool> done)
	{
		float deadline = Time.realtimeSinceStartup + 30f;
		bool changed = false;
		while (check.Asking)
		{
			Assert.Less(Time.realtimeSinceStartup, deadline, "the question never ended");
			changed |= check.Tick(Noon);
			yield return null;
		}
		done(changed);
	}

	/// <summary>MAJOR.MINOR.PATCH with or without v; a pre-release or build suffix, two or four parts, words, nothing: not a version; compared by number (0.10.0 after 0.9.0), never with something that isn't one.</summary>
	[Test]
	public void VersionsAreReadAndCompared()
	{
		Assert.AreEqual("0.1.0", ReleaseNotice.Normal("0.1.0"));
		Assert.AreEqual("0.2.0", ReleaseNotice.Normal("v0.2.0"));
		Assert.AreEqual("1.10.3", ReleaseNotice.Normal(" V1.10.3 \n"));
		foreach (string odd in new[] { "v0.2.0-beta", "0.2.0+build", "0.2", "1.2.3.4", "v", "", "  ", null, "latest", "nightly", "0.x.0", "-1.0.0", "1..0" })
		{
			Assert.IsNull(ReleaseNotice.Normal(odd), odd ?? "null");
		}
		Assert.IsTrue(ReleaseNotice.Newer("0.10.0", "0.9.0"));
		Assert.IsTrue(ReleaseNotice.Newer("v1.0.0", "0.99.99"));
		Assert.IsFalse(ReleaseNotice.Newer("0.1.0", "0.1.0"));
		Assert.IsFalse(ReleaseNotice.Newer("0.1.0", "0.2.0"));
		Assert.IsFalse(ReleaseNotice.Newer("0.2.0", null), "the copy's version missing: never newer");
		Assert.IsFalse(ReleaseNotice.Newer(null, "0.1.0"));
		Assert.IsFalse(ReleaseNotice.Newer("v0.3.0-rc1", "0.1.0"));
	}

	/// <summary>The newest in GitHub's list: a pre-release counts, a draft, a tag with a suffix, a tag that isn't a version and a release without a tag are passed over; an empty list has none; what isn't a list (GitHub's rate-limit answer, a web page, nothing) can't be read.</summary>
	[Test]
	public void TheNewestReleaseIsReadFromGitHubsList()
	{
		Assert.IsTrue(ReleaseNotice.TryNewest(Releases, out string newest));
		Assert.AreEqual("0.2.0", newest, "v0.3.0-rc1's suffix and v0.4.0's draft passed over; v0.2.0 is a pre-release and counts");
		Assert.IsTrue(ReleaseNotice.TryNewest("[]", out newest));
		Assert.IsNull(newest);
		Assert.IsTrue(ReleaseNotice.TryNewest("[{\"tag_name\": \"v0.9.0\"}, {\"tag_name\": \"v0.10.0\"}]", out newest));
		Assert.AreEqual("0.10.0", newest);
		foreach (string unreadable in new[] { "{\"message\": \"API rate limit exceeded\"}", "<html>not json</html>", "", null, "[{\"tag_name\": \"v0.2.0\"" })
		{
			Assert.IsFalse(ReleaseNotice.TryNewest(unreadable, out newest), unreadable ?? "null");
			Assert.IsNull(newest);
		}
	}

	/// <summary>The copy's release: the first line of release-version.txt beside its programs (with or without v); none when the file is missing, empty or not a version; never in the editor without TestVersion ("" is none).</summary>
	[Test]
	public void TheCopysVersionComesFromItsFile()
	{
		Assert.IsNull(ReleaseNotice.VersionIn(root), "no file");
		File.WriteAllText(Path.Combine(root, ReleaseNotice.VersionFile), "0.2.0\n");
		Assert.AreEqual("0.2.0", ReleaseNotice.VersionIn(root));
		File.WriteAllText(Path.Combine(root, ReleaseNotice.VersionFile), "v0.3.1\nmore\n");
		Assert.AreEqual("0.3.1", ReleaseNotice.VersionIn(root));
		File.WriteAllText(Path.Combine(root, ReleaseNotice.VersionFile), "a local build\n");
		Assert.IsNull(ReleaseNotice.VersionIn(root));
		File.WriteAllText(Path.Combine(root, ReleaseNotice.VersionFile), "");
		Assert.IsNull(ReleaseNotice.VersionIn(root));
		Assert.IsNull(ReleaseNotice.VersionIn(null));
		Assert.IsNull(ReleaseNotice.CopyVersion, "the editor names no release");
		ReleaseNotice.TestVersion = "v0.1.0";
		Assert.AreEqual("0.1.0", ReleaseNotice.CopyVersion);
		ReleaseNotice.TestVersion = "";
		Assert.IsNull(ReleaseNotice.CopyVersion);
	}

	/// <summary>Where it asks: GitHub's list by default; -releases-url, then the environment variable, then the test address first of all; in a test run never GitHub and only a loopback override; an override that isn't an http address, nowhere. This test run (the editor) asks nowhere without an override.</summary>
	[Test]
	public void ItAsksGitHubOnlyOutsideTestRuns()
	{
		string[] none = { "legends.exe" };
		Assert.AreEqual(ReleaseNotice.Address, ReleaseNotice.Resolve(none, null, null, false));
		StringAssert.StartsWith("https://api.github.com/repos/DippityDapper/lokr-mod-studio/releases", ReleaseNotice.Address);
		Assert.IsNull(ReleaseNotice.Resolve(none, null, null, true), "a test run never asks GitHub");
		string[] option = { "legends.exe", "-releases-url", "http://127.0.0.1:9/releases" };
		Assert.AreEqual("http://127.0.0.1:9/releases", ReleaseNotice.Resolve(option, "http://localhost:8/other", null, true));
		Assert.AreEqual("http://localhost:8/other", ReleaseNotice.Resolve(none, "http://localhost:8/other", null, true));
		Assert.AreEqual("http://[::1]:7/test", ReleaseNotice.Resolve(option, null, "http://[::1]:7/test", true));
		Assert.IsNull(ReleaseNotice.Resolve(new[] { "legends.exe", "-releases-url", "https://example.com/releases" }, null, null, true), "only loopback in a test run");
		Assert.AreEqual("https://example.com/releases", ReleaseNotice.Resolve(new[] { "legends.exe", "-releases-url", "https://example.com/releases" }, null, null, false));
		Assert.IsNull(ReleaseNotice.Resolve(new[] { "legends.exe", "-releases-url", "ftp://127.0.0.1/x" }, null, null, false));
		Assert.IsNull(ReleaseNotice.Resolve(none, "not an address", null, false));
		Assert.IsNull(ReleaseNotice.Current, "the editor without an override asks nowhere");
		ReleaseNotice.TestAddress = "http://127.0.0.1:9/releases";
		Assert.AreEqual("http://127.0.0.1:9/releases", ReleaseNotice.Current);
	}

	/// <summary>Due when nothing was answered yet (or the time can't be read), not for a day after an answer, due again after it, and due when the clock went back; told only of a release newer than the copy's and than the one put off.</summary>
	[Test]
	public void OnceADayAndOnlyNewer()
	{
		Assert.IsTrue(ReleaseNotice.Due(null, Noon));
		Assert.IsTrue(ReleaseNotice.Due(new ReleaseNotice.State(), Noon));
		Assert.IsTrue(ReleaseNotice.Due(new ReleaseNotice.State { checkedAt = "yesterday" }, Noon));
		string answered = Noon.ToString("o");
		Assert.IsFalse(ReleaseNotice.Due(new ReleaseNotice.State { checkedAt = answered }, Noon.AddHours(23)));
		Assert.IsTrue(ReleaseNotice.Due(new ReleaseNotice.State { checkedAt = answered }, Noon.AddHours(24)));
		Assert.IsTrue(ReleaseNotice.Due(new ReleaseNotice.State { checkedAt = answered }, Noon.AddHours(-2)), "the clock went back");
		Assert.IsFalse(ReleaseNotice.Due(new ReleaseNotice.State { checkedAt = answered }, Noon.AddHours(5).ToLocalTime()), "local time compared as UTC");
		Assert.AreEqual("0.2.0", ReleaseNotice.ToTell("0.1.0", new ReleaseNotice.State { newest = "0.2.0" }));
		Assert.IsNull(ReleaseNotice.ToTell(null, new ReleaseNotice.State { newest = "0.2.0" }), "no copy version: nothing told");
		Assert.IsNull(ReleaseNotice.ToTell("0.2.0", new ReleaseNotice.State { newest = "0.2.0" }));
		Assert.IsNull(ReleaseNotice.ToTell("0.3.0", new ReleaseNotice.State { newest = "0.2.0" }));
		Assert.IsNull(ReleaseNotice.ToTell("0.1.0", new ReleaseNotice.State()));
		Assert.IsNull(ReleaseNotice.ToTell("0.1.0", new ReleaseNotice.State { newest = "0.2.0", notNow = "0.2.0" }), "put off");
		Assert.AreEqual("0.3.0", ReleaseNotice.ToTell("0.1.0", new ReleaseNotice.State { newest = "0.3.0", notNow = "0.2.0" }), "a newer one than the one put off");
	}

	/// <summary>The state kept: written and read back as JSON (odd versions dropped), an empty one from a missing or broken file.</summary>
	[Test]
	public void TheStateIsKeptInAFile()
	{
		string file = Path.Combine(root, "settings", "release-notice.json");
		ReleaseNotice.State empty = ReleaseNotice.State.Load(file);
		Assert.IsNull(empty.checkedAt);
		Assert.IsNull(empty.newest);
		new ReleaseNotice.State { checkedAt = Noon.ToString("o"), newest = "0.2.0", notNow = "0.1.5" }.Save(file);
		ReleaseNotice.State read = ReleaseNotice.State.Load(file);
		Assert.AreEqual(Noon.ToString("o"), read.checkedAt);
		Assert.AreEqual("0.2.0", read.newest);
		Assert.AreEqual("0.1.5", read.notNow);
		Assert.AreEqual("0.2.0", ReleaseNotice.State.Read(JSONNode.Parse("{\"newest\": \"v0.2.0\", \"notNow\": \"later\"}")).newest);
		Assert.IsNull(ReleaseNotice.State.Read(JSONNode.Parse("{\"newest\": \"v0.2.0\", \"notNow\": \"later\"}")).notNow);
		File.WriteAllText(file, "{ broken");
		Assert.IsNull(ReleaseNotice.State.Load(file).newest);
	}

	/// <summary>A local server answering GitHub's list: asked once with the plain user agent (lokr-modding) and GitHub's JSON accepted, nothing about the player; the answer remembered (when, and the newest) and told; within a day the next start asks nothing and tells it from memory; a day later it asks again; Not now puts it off until a newer one.</summary>
	[UnityTest]
	public IEnumerator AnAnswerIsRememberedForADay()
	{
		server = new BugReportTestServer();
		server.Answer(200, Releases);
		ReleaseNotice.State state = new ReleaseNotice.State();
		ReleaseCheck check = new ReleaseCheck(state, "0.1.0", Address, Noon);
		Assert.IsTrue(check.Asking);
		Assert.IsNull(check.Tell, "nothing known yet");
		bool changed = false;
		yield return Answer(check, c => changed = c);
		Assert.IsTrue(changed);
		Assert.AreEqual("0.2.0", check.Tell);
		Assert.AreEqual("0.2.0", state.newest);
		Assert.AreEqual(Noon.ToString("o"), state.checkedAt);
		BugReportTestServer.Received got = server.Requests.Single();
		Assert.AreEqual("GET", got.method);
		Assert.AreEqual("/repos/owner/repo/releases", got.path);
		Assert.AreEqual("lokr-modding", got.headers["User-Agent"]);
		Assert.AreEqual("application/vnd.github+json", got.headers["Accept"]);
		Assert.IsFalse(got.headers.ContainsKey("Authorization"), "no token");
		Assert.AreEqual(0, got.body.Length, "nothing sent but the question");
		ReleaseCheck later = new ReleaseCheck(state, "0.1.0", Address, Noon.AddHours(20));
		Assert.IsFalse(later.Asking, "once a day");
		Assert.AreEqual("0.2.0", later.Tell, "told from memory");
		later.NotNow();
		Assert.AreEqual("0.2.0", state.notNow);
		Assert.IsNull(later.Tell, "put off");
		server.Answer(200, "[{\"tag_name\": \"v0.3.0\", \"draft\": false, \"prerelease\": true}]");
		ReleaseCheck nextDay = new ReleaseCheck(state, "0.1.0", Address, Noon.AddHours(25));
		Assert.IsTrue(nextDay.Asking, "a day later it asks again");
		yield return Answer(nextDay, c => changed = c);
		Assert.AreEqual("0.3.0", nextDay.Tell, "a newer one than the one put off is told");
		Assert.AreEqual(2, server.Requests.Count);
		ReleaseCheck updated = new ReleaseCheck(state, "0.3.0", Address, Noon.AddHours(1));
		Assert.IsFalse(updated.Asking);
		Assert.IsNull(updated.Tell, "once updated, nothing to tell");
	}

	/// <summary>Offline (no server there): nothing told and nothing remembered, so the next start asks again; a server error or an answer that isn't a list: remembered as asked (no second question that day) with the newest seen kept; a copy naming no release, or nowhere to ask, never asks.</summary>
	[UnityTest]
	public IEnumerator FailuresAreQuiet()
	{
		ReleaseNotice.State state = new ReleaseNotice.State { newest = "0.2.0" };
		ReleaseCheck offline = new ReleaseCheck(state, "0.1.0", "http://127.0.0.1:" + BugReportTestServer.FreePort() + "/releases", Noon);
		Assert.IsTrue(offline.Asking);
		bool changed = true;
		yield return Answer(offline, c => changed = c);
		Assert.IsFalse(changed, "offline: nothing changes");
		Assert.IsNull(state.checkedAt, "nothing remembered: the next start asks again");
		Assert.AreEqual("0.2.0", offline.Tell, "what was known is still told");
		server = new BugReportTestServer();
		foreach ((int status, string body) in new[] { (500, "{}"), (403, "{\"message\": \"API rate limit exceeded\"}"), (200, "{\"message\": \"Not Found\"}"), (200, "<html></html>") })
		{
			server.Answer(status, body);
			state.checkedAt = null;
			ReleaseCheck failed = new ReleaseCheck(state, "0.1.0", Address, Noon);
			yield return Answer(failed, c => changed = c);
			Assert.IsTrue(changed, status + " " + body);
			Assert.AreEqual(Noon.ToString("o"), state.checkedAt, "asked: not again today");
			Assert.AreEqual("0.2.0", state.newest, "the newest seen kept");
		}
		int asked = server.Requests.Count;
		state.checkedAt = null;
		Assert.IsFalse(new ReleaseCheck(state, null, Address, Noon).Asking, "a copy naming no release never asks");
		Assert.IsNull(new ReleaseCheck(state, null, Address, Noon).Tell);
		Assert.IsFalse(new ReleaseCheck(state, "0.1.0", null, Noon).Asking, "nowhere to ask");
		Assert.AreEqual("0.2.0", new ReleaseCheck(state, "0.1.0", null, Noon).Tell);
		yield return null;
		Assert.AreEqual(asked, server.Requests.Count);
	}

	/// <summary>A server that never answers: dropped (Dispose) without remembering anything.</summary>
	[UnityTest]
	public IEnumerator AQuestionStillGoingIsDropped()
	{
		server = new BugReportTestServer();
		server.NeverAnswer();
		ReleaseNotice.State state = new ReleaseNotice.State();
		ReleaseCheck check = new ReleaseCheck(state, "0.1.0", Address, Noon);
		for (int i = 0; i < 5; i++)
		{
			Assert.IsFalse(check.Tick(Noon));
			yield return null;
		}
		check.Dispose();
		Assert.IsFalse(check.Asking);
		Assert.IsFalse(check.Tick(Noon));
		Assert.IsNull(state.checkedAt);
	}
}
