using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class HeadlessPlayRunner
{
	private static float startTime;
	private static bool started;
	private static float durationSeconds = 15f;

	public static void RunPlayTest()
	{
		EditorSceneManager.OpenScene("Assets/Scenes/GameScenes/KRLegendsMetaGame.unity");
		EditorApplication.update += Tick;
		EditorApplication.isPlaying = true;
	}

	private static void Tick()
	{
		if (!started)
		{
			if (!EditorApplication.isPlaying)
			{
				return;
			}
			started = true;
			startTime = Time.realtimeSinceStartup;
			Debug.Log("HEADLESS_PLAY_TEST_STARTED");
		}
		else if (Time.realtimeSinceStartup - startTime > durationSeconds)
		{
			EditorApplication.update -= Tick;
			Debug.Log("HEADLESS_PLAY_TEST_COMPLETE");
			EditorApplication.isPlaying = false;
			EditorApplication.Exit(0);
		}
	}
}
