#!/usr/bin/env python3
"""Writes our own bundle's shaders (ExportedProject/Assets/OwnBundle/Shaders/*.shader; docs/modding/shader-presets.md):
the six shader presets (glow, outline, dissolve, tint, flash, warp) and a particle shader for each of the particle files'
blends (alpha, additive, multiply: darkening, premultiplied), all ours. Glow and outline draw
the sprite's silhouette shifted a few screen pixels in eight directions behind it (glow in four rings, each pass
adding light and a little cover, so it shows on the game's bright ground as well as on dark) (the whole rig at once, so a
character made of parts gets one outline around it, not one per part), then the sprite. Warp draws no picture of its
own: one named grab of the screen (_LoKRWarpGrab, taken once a frame by the first warp drawn and shared by every
other) is drawn back bent round the sprite's centre, the sprite's alpha saying where and how much (opaque above
1/16 of it, so the picture behind is replaced, not seen twice). The maths is in
OwnPresets.cginc beside them. Run it after changing the passes here; Unity compiles the shaders on import.
Usage: tools/own-bundle-shaders.py
"""
import math
import os

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "ExportedProject", "Assets", "OwnBundle", "Shaders")
DIRECTIONS = [(round(math.cos(a * math.pi / 4), 4), round(math.sin(a * math.pi / 4), 4)) for a in range(8)]

COMMON = """		[PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
		_Color ("Tint (the game fades it)", Color) = (1,1,1,1)
"""

STATE = """		Tags
		{
			"Queue"="Transparent"
			"IgnoreProjector"="True"
			"RenderType"="Transparent"
			"PreviewType"="Plane"
			"CanUseSpriteAtlas"="True"
		}

		Cull Off
		Lighting Off
		ZWrite Off
		ZTest LEqual
"""


def pass_block(blend, vert, frag):
    return f"""		Pass
		{{
			Blend {blend}
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma target 3.0
			#include "OwnPresets.cginc"
			v2f vert(appdata_t v) {{ return {vert}; }}
			fixed4 frag(v2f i) : SV_Target {{ return {frag}; }}
			ENDCG
		}}
"""


def shader(name, properties, passes):
    return f"""Shader "LoKR Modding/{name}"
{{
	Properties
	{{
{COMMON}{properties}	}}

	SubShader
	{{
{STATE}
{"".join(passes)}	}}
}}
"""


WARP_TEXT = """Shader "LoKR Modding/Warp"
{
	Properties
	{
COMMON		_Pinch ("Pinch toward the centre (negative: push outward)", Range(-1,1)) = 0.3
		_Swirl ("Swirl (turns, negative the other way)", Range(-1,1)) = 0
		_Ripple ("Ripple strength", Range(0,1)) = 0
		_Wavelength ("Ripple wavelength (units)", Range(0.02,10)) = 0.5
		_Speed ("Ripples outward per second (0: still)", Range(0,30)) = 1
	}

	SubShader
	{
		Tags
		{
			"Queue"="Transparent"
			"IgnoreProjector"="True"
			"RenderType"="Transparent"
			"PreviewType"="Plane"
			"CanUseSpriteAtlas"="True"
			"DisableBatching"="True"
		}

		Cull Off
		Lighting Off
		ZWrite Off
		ZTest LEqual

		GrabPass
		{
			"_LoKRWarpGrab"
		}

PASS	}
}
"""


def offset_passes(blend, rings, frag):
    return [pass_block(blend, f"PresetVertOffset(v, float2({dx}, {dy}), _Width * {ring})", frag(weight))
            for ring, weight in rings for dx, dy in DIRECTIONS]


SPRITE = pass_block("SrcAlpha OneMinusSrcAlpha", "PresetVert(v)", "PresetSprite(i)")

SHADERS = {
    "Glow": shader("Glow", """		_PresetColor ("Colour", Color) = (1,0.851,0.4,1)
		_Width ("Width (screen pixels)", Range(0,32)) = 6
		_Intensity ("Intensity", Range(0,8)) = 1
		_Speed ("Pulses per second (0: steady)", Range(0,30)) = 0
""", offset_passes("One OneMinusSrcAlpha", [(0.25, 0.13), (0.5, 0.1), (0.75, 0.075), (1.0, 0.05)], lambda w: f"PresetGlow(i, {w})") + [SPRITE]),
    "Outline": shader("Outline", """		_PresetColor ("Colour", Color) = (1,1,1,1)
		_Width ("Width (screen pixels)", Range(0,32)) = 2
		_Speed ("Pulses per second (0: steady)", Range(0,30)) = 0
""", offset_passes("SrcAlpha OneMinusSrcAlpha", [(0.5, 0), (1.0, 0)], lambda w: "PresetOutline(i)") + [SPRITE]),
    "Dissolve": shader("Dissolve", """		_Amount ("Amount dissolved", Range(0,1)) = 0.5
		_Speed ("Dissolves per second (0: held at the amount)", Range(0,30)) = 0
		_EdgeColor ("Edge colour", Color) = (1,0.549,0.102,1)
		_EdgeWidth ("Edge width", Range(0,0.5)) = 0.08
		_NoiseScale ("Noise cells per world unit (per 100 texture pixels)", Range(0.1,100)) = 4
""", [pass_block("SrcAlpha OneMinusSrcAlpha", "PresetVert(v)", "PresetDissolve(i)")]),
    "Tint": shader("Tint", """		_PresetColor ("Colour", Color) = (1,0.302,0.302,1)
		_Amount ("Amount", Range(0,1)) = 0.6
		_Speed ("Pulses per second (0: steady)", Range(0,30)) = 0
""", [pass_block("SrcAlpha OneMinusSrcAlpha", "PresetVert(v)", "PresetTint(i)")]),
    "Flash": shader("Flash", """		_PresetColor ("Colour", Color) = (1,1,1,1)
		_Amount ("Amount at the peak", Range(0,1)) = 1
		_Speed ("Flashes per second (0: held)", Range(0,30)) = 2
""", [pass_block("SrcAlpha OneMinusSrcAlpha", "PresetVert(v)", "PresetFlash(i)")]),
    "Warp": WARP_TEXT.replace("COMMON", COMMON).replace("PASS", pass_block("SrcAlpha OneMinusSrcAlpha", "PresetVert(v)", "PresetWarp(i)")),
    "Particles Additive": shader("Particles Additive", "", [pass_block("SrcAlpha One", "PresetVert(v)", "PresetSprite(i)")]),
    "Particles Alpha": shader("Particles Alpha", "", [pass_block("SrcAlpha OneMinusSrcAlpha", "PresetVert(v)", "PresetSprite(i)")]),
    "Particles Multiply": shader("Particles Multiply", "", [pass_block("Zero SrcColor", "PresetVert(v)", "PresetMultiply(i)")]),
    "Particles Premultiplied": shader("Particles Premultiplied", "", [pass_block("One OneMinusSrcAlpha", "PresetVert(v)", "PresetPremultiplied(i)")]),
}


def main():
    os.makedirs(OUT, exist_ok=True)
    for name, text in SHADERS.items():
        path = os.path.join(OUT, "Own" + name.replace(" ", "") + ".shader")
        with open(path, "w", newline="\n") as f:
            f.write(text)
        print("wrote", os.path.relpath(path, ROOT))


if __name__ == "__main__":
    main()
