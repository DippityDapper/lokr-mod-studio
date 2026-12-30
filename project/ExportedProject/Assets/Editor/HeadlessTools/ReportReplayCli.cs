using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>Command-line entry for ReportReplay (tools/replay-report.sh): -executeMethod ReportReplayCli.Run -report report.zip [-out file]. Replays the report's run headless on an isolated profile made from its save, with the base game's content, and writes what happened: the run, how much of its log was followed, the first drift, and where it stopped. Exits 0 when every entry was followed, 1 otherwise.</summary>
public static class ReportReplayCli
{
	public static void Run()
	{
		string[] args = Environment.GetCommandLineArgs();
		string zip = Value(args, "-report");
		string text = "No report: pass -report with a bug report's zip.\n";
		bool followed = false;
		if (zip != null && File.Exists(zip))
		{
			GameDiagnostics.UseCoreContent();
			ReportReplay.Result result = ReportReplay.Read(zip).Replay();
			text = result.ToText();
			followed = result.FollowedAll;
		}
		Debug.Log("REPORT_REPLAY\n" + text);
		string output = Value(args, "-out");
		if (output != null)
		{
			File.WriteAllText(output, text);
		}
		EditorApplication.Exit(followed ? 0 : 1);
	}

	private static string Value(string[] args, string name)
	{
		int at = Array.IndexOf(args, name);
		return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
	}
}
