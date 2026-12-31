# 57. A shader of your own, with Unity

## What you'll make

Proto Arcanist's **arcane burst** drawn with moving gold stripes by a **shader you write yourself**: built with Unity
into your mod's own bundles, for both systems the game runs on, and picked in Mod Studio like the ready shaders (glow,
outline, dissolve, tint, flash, warp). The same shader can draw a projectile, a stage of an effect, a particle layer or
a character's body.

This one is for modders with Unity. Unity turns a shader's text into what a graphics card draws only in its editor,
never in a running game, so a shader can't go into a mod as text: it goes in built. Without Unity, use the ready
shaders ([tutorial 38](38-effects-and-projectiles.md)).

## Before you start

- The arcane burst from [tutorial 38](38-effects-and-projectiles.md) (any sprite effect of your mod works the same).
- **Unity 2020.3.18f1**, exactly that version (the game's: a bundle built with another Unity can't be read). In Unity
  Hub, **Installs**, then **Install Editor**, then the **Archive** (download archive) for 2020.3.18f1. Add the modules
  **Linux Build Support (Mono)** and **Windows Build Support (Mono)** (on Windows the Windows one comes with Unity). A
  free Personal licence is enough.
- An empty Unity project of your own (Unity Hub, **Projects**, **New project**, the 3D template), not the game.
- The tutorial's example: the folder [`my-shader`](art/my-shader) in Mod Studio's own folder, `docs/tutorials/art`. It
  holds the shader, a material of it, the build script and the bundles already built, so you can try the Mod Studio
  part without Unity too.

## Write the shader

1. In Unity's **Project** panel, make a folder `MyMod` in `Assets` (right-click **Assets**, **Create**, **Folder**).
2. In it, **Create**, **Shader**, **Unlit Shader**, name it `MyStripes`, open it and replace all its text with this (or
   copy `MyStripes.shader` from the example):

   ```shaderlab
   Shader "My Mod/Stripes"
   {
   	Properties
   	{
   		[PerRendererData] _MainTex ("Picture", 2D) = "white" {}
   		_Color ("Tint", Color) = (1,1,1,1)
   		_StripeColor ("Stripe colour", Color) = (1,0.82,0.25,1)
   		_Stripes ("Stripes per unit", Range(0.5,32)) = 4
   		_Speed ("Speed", Range(0,10)) = 1
   	}

   	SubShader
   	{
   		Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
   		Cull Off
   		Lighting Off
   		ZWrite Off
   		Blend SrcAlpha OneMinusSrcAlpha

   		Pass
   		{
   			CGPROGRAM
   			#pragma vertex vert
   			#pragma fragment frag
   			#include "UnityCG.cginc"

   			sampler2D _MainTex;
   			float4 _MainTex_ST;
   			fixed4 _Color;
   			fixed4 _StripeColor;
   			float _Stripes;
   			float _Speed;

   			struct appdata_t { float4 vertex : POSITION; float4 color : COLOR; float2 texcoord : TEXCOORD0; };
   			struct v2f { float4 vertex : SV_POSITION; fixed4 color : COLOR; float2 texcoord : TEXCOORD0; float2 world : TEXCOORD1; };

   			v2f vert(appdata_t v)
   			{
   				v2f o;
   				o.vertex = UnityObjectToClipPos(v.vertex);
   				o.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
   				o.color = v.color * _Color;
   				o.world = mul(unity_ObjectToWorld, v.vertex).xy;
   				return o;
   			}

   			fixed4 frag(v2f i) : SV_Target
   			{
   				fixed4 c = tex2D(_MainTex, i.texcoord) * i.color;
   				float stripe = step(0.5, frac((i.world.x + i.world.y) * _Stripes - _Time.y * _Speed));
   				c.rgb = lerp(c.rgb, _StripeColor.rgb, stripe * _StripeColor.a);
   				return c;
   			}
   			ENDCG
   		}
   	}
   }
   ```

   What matters for the game:
   - **Its name**, the first line: `"My Mod/Stripes"`. Start it with your mod's name, so no other mod's shader has it.
   - **`_MainTex` is the picture the game gives it**: the effect's frame, the particle's picture or the body's art. Mark
     it `[PerRendererData]`, as here; a mod can't set a texture of its own.
   - **Multiply by the vertex colour** (`v.color`): the game fades effects and flashes hit units through it.
   - **Draw as Unity's sprites do**: the transparent queue, alpha blending, no depth writing, both sides (`Cull Off`).
   - **The other properties** (`_StripeColor`, `_Stripes`, `_Speed`) are what Mod Studio lets you set, by the names in
     the brackets: a colour, a number or a range.
3. **Create**, **Material**, name it `my-stripes`. In the **Inspector**, pick **My Mod/Stripes** as its shader and set
   its **Stripe colour**, **Stripes per unit** (6) and **Speed** (1). These are its own values: Mod Studio starts from
   them and can change them for each effect.

## Build your mod's bundles

4. In `MyMod`, make a folder `Editor`, and in it **Create**, **C# Script**, `BuildModBundles`. Replace its text with
   this (or copy `Editor/BuildModBundles.cs` from the example):

   ```csharp
   using System;
   using System.IO;
   using System.Linq;
   using UnityEditor;
   using UnityEngine;

   public static class BuildModBundles
   {
   	public const string BundleName = "shaders.my-mod";

   	public const string SourceFolder = "Assets/MyMod";

   	[MenuItem("My Mod/Build the mod's bundles")]
   	public static void Build()
   	{
   		string mod = Argument("-modFolder") ?? EditorPrefs.GetString("MyMod.modFolder", "");
   		if (!Application.isBatchMode && !File.Exists(Path.Combine(mod, "mod.json")))
   		{
   			mod = EditorUtility.OpenFolderPanel("Your mod's folder (the one holding mod.json)", mod, "");
   		}
   		if (string.IsNullOrEmpty(mod) || !File.Exists(Path.Combine(mod, "mod.json")))
   		{
   			throw new ArgumentException("Pick your mod's folder: the one holding mod.json.");
   		}
   		EditorPrefs.SetString("MyMod.modFolder", mod);
   		string[] assets = AssetDatabase.FindAssets("t:Shader t:Material", new[] { SourceFolder }).Select(AssetDatabase.GUIDToAssetPath).Distinct().ToArray();
   		if (assets.Length == 0)
   		{
   			throw new ArgumentException("No shader or material in " + SourceFolder + ".");
   		}
   		foreach ((string platform, BuildTarget target) in new[] { ("Linux", BuildTarget.StandaloneLinux64), ("Windows", BuildTarget.StandaloneWindows64) })
   		{
   			string output = Path.Combine(mod, "bundles", platform);
   			Directory.CreateDirectory(output);
   			AssetBundleBuild bundle = new AssetBundleBuild { assetBundleName = BundleName, assetNames = assets };
   			if (BuildPipeline.BuildAssetBundles(output, new[] { bundle }, BuildAssetBundleOptions.ChunkBasedCompression, target) == null)
   			{
   				throw new InvalidOperationException("The bundle didn't build for " + platform + ": is Unity's " + platform + " Build Support installed (Unity Hub, Installs, Add modules)?");
   			}
   		}
   		Debug.Log("Built " + BundleName + " (" + string.Join(", ", assets) + ") into " + Path.Combine(mod, "bundles") + ", Linux and Windows");
   	}

   	private static string Argument(string name)
   	{
   		string[] args = Environment.GetCommandLineArgs();
   		int at = Array.IndexOf(args, name);
   		return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
   	}
   }
   ```

5. Change `my-mod` in `shaders.my-mod` to your mod's id (on its page in Mod Studio, under its name: `bog-raiders`).
   A bundle named `shaders.` and your mod's id holds shaders and materials of your own; no other mod may use that name.
6. Back in Unity, the menu **My Mod**, **Build the mod's bundles**. The first time it asks for your mod's folder (the
   one holding `mod.json`; its path is on the mod's page in Mod Studio). It builds the bundle twice, into your mod:

   ```
   bog-raiders/bundles/Linux/shaders.bog-raiders      the moddable game on Linux
   bog-raiders/bundles/Windows/shaders.bog-raiders    the moddable game on Windows, and the moddable copy of the Steam game
   ```

   with Unity's `.manifest` files beside them (the game ignores those). Build both: players on a system without its
   bundle see the effect drawn without your shader.
7. Each time you change the shader or the material, build again. The game reads the new bundle when the mods are
   read again (**Reload mods**, [tutorial 21](21-link-to-the-game.md)); Mod Studio when you close it and open it again.

## Pick it in Mod Studio

8. Open the arcane burst on the effects screen (your mod's page, **Effects**, then **Arcane burst** in the list). Under
   **Glow, outline and more**, click its chip (**None**) and press **From your bundle**, the last choice:

   ![A look drawn over it: the ready shaders, then From your bundle](images/t57-choice.png)

9. A chip under it names the one used: the first your bundles hold. Click it to see them all: the material
   **my-stripes** (with its own values) and the shader **My Mod/Stripes** on its own (with the shader's), each saying
   which mod's bundles hold it. Press **my-stripes**.

   ![Your bundles' shaders and materials: my-stripes and My Mod/Stripes](images/t57-pick.png)

   - Your mod has no bundles yet, or has them for only one system? Mod Studio says so here, in words.
   - Mod Studio reads the bundles of the system it runs on (Windows' on Windows): build that one at least to see your
     shader listed.
10. Under it, each colour and number your shader takes, by its words in the shader (**Stripe colour (_StripeColor)**,
    **Stripes per unit (_Stripes)**, ...): a colour from the swatches, typed or from **More colours...**, a number typed
    in the range your shader gives it. Type `8` for **Stripes per unit**. A value the same as the material's own isn't
    written.

    ![The material's colours and numbers: its stripes made 8](images/t57-values.png)

11. The stage plays the burst in its stripes (under it, **On the unit hit** plays it on the unit it hits, as here). Mod
    Studio writes it into the burst's `fx.json` as the game reads it,

    ```json
    "shader": { "bundle": "my-stripes", "_Stripes": 8 }
    ```

    and makes your mod say it needs a game that reads it (its `mod.json` `gameApi` 3.27).

    ![The arcane burst in gold stripes on the stage](images/t57-stage.png)

## On other looks

- **A projectile** or **a stage** of an effect: the same **Glow, outline and more** setting.
- **A particle layer**: its **How it is drawn** part, **Use one from your bundle** (under the game's shaders by name);
  **Use the blend's own shader** takes it away. The layer's picture is drawn with it.
- **A character's body** (a game body): on its workbench, **Recolour**, then **From your bundle** under **Shader
  effect**, each shader and material of your bundles as a chip.

## If something goes wrong

The game's content report (F8 in developer mode, [tutorial 22](22-live-changes.md)) says why a shader of yours isn't
drawn, and the look is drawn without it:
- **no shader or material "my-stripes" in the mods' bundles for Windows (they hold ...)**: the name isn't in your
  bundles (a typo, or a material not in `MyMod` when you built).
- **... has no Windows folder (only Linux); build the bundles for Windows too**: one system's bundle is missing.
- **"my-stripes" has no "_Glow" (it has _Color, _StripeColor, _Stripes, _Speed)**: a property your shader doesn't have;
  the rest is still set.
- **... could not be loaded: build it for Windows with Unity 2020.3.18f1**: built with another Unity version, or for
  another system.
- **Pink, or nothing drawn**: the shader didn't compile for that system; Unity's **Console** shows its errors when you
  build.

Your bundles are part of your mod's folder and are shared with it ([tutorial 25](25-sharing.md)). Ship only shaders
of your own, never the game's.
