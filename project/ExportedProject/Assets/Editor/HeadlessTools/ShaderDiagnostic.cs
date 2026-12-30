using UnityEngine;
using UnityEditor;
using TMPro;

public static class ShaderDiagnostic
{
	public static void Run()
	{
		CheckMaterial("Assets/Game/Fonts/ObelixPro SDF Material.mat");
		CheckMaterial("Assets/Resources/greyscaletest.asset");
		CheckMaterial("Assets/Game/Materials/TextMeshPro_Sprite_6.mat");
		CheckMaterial("Assets/Resources/fonts & materials/LiberationSans SDF Material.mat");
		CheckFontAsset("Assets/Resources/fonts & materials/LiberationSans SDF.asset");
		CheckShaderAsset("Assets/Game/Shaders/TextMeshPro_Distance Field.shader");
		CheckShaderAsset("Assets/Game/Shaders/TextMeshPro_Mobile_Distance Field.shader");
		CheckMaterial("Assets/Game/Fonts/ObelixPro SDF ButtonOrangeWithBorder2.mat");
		CheckShaderAsset("Assets/Game/Shaders/Sprites_Default.shader");
		CheckShaderAsset("Assets/Resources/uishiny.shader");
		EditorApplication.Exit(0);
	}

	private static void CheckMaterial(string path)
	{
		Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
		if (mat == null)
		{
			Debug.Log($"DIAG: {path} -> Material asset is NULL");
			return;
		}
		Shader s = mat.shader;
		if (s == null)
		{
			Debug.Log($"DIAG: {path} -> mat.shader is NULL");
			return;
		}
		Debug.Log($"DIAG: {path} -> shader='{s.name}' isSupported={s.isSupported} passCount={s.passCount}");
	}

	private static void CheckFontAsset(string path)
	{
		TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
		if (font == null)
		{
			Debug.Log($"DIAG-FONT: {path} -> TMP_FontAsset is NULL");
			return;
		}
		Material mat = font.material;
		Debug.Log($"DIAG-FONT: {path} -> material='{(mat == null ? "NULL" : mat.name)}' shader='{(mat == null || mat.shader == null ? "NULL" : mat.shader.name)}' atlasTexture='{(font.atlasTexture == null ? "NULL" : font.atlasTexture.name)}' characterCount={font.characterTable.Count}");
	}

	private static void CheckShaderAsset(string path)
	{
		Shader s = AssetDatabase.LoadAssetAtPath<Shader>(path);
		if (s == null)
		{
			Debug.Log($"DIAG: {path} -> Shader asset is NULL (failed to load)");
			return;
		}
		Debug.Log($"DIAG: {path} -> loaded OK, name='{s.name}' isSupported={s.isSupported} passCount={s.passCount}");

		ShaderMessage[] messages = ShaderUtil.GetShaderMessages(s);
		Debug.Log($"DIAG:   messageCount={messages.Length}");
		foreach (ShaderMessage m in messages)
		{
			Debug.Log($"DIAG:   [{m.severity}] {m.message} ({m.file}:{m.line}) platform={m.platform}");
		}
	}
}
