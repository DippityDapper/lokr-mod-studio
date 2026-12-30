#ifndef OWN_PRESETS_INCLUDED
#define OWN_PRESETS_INCLUDED

#include "UnityCG.cginc"

sampler2D _MainTex;
float4 _MainTex_ST;
float4 _MainTex_TexelSize;
fixed4 _Color;
fixed4 _PresetColor;
float _Width;
float _Speed;
float _Amount;
float _Intensity;
fixed4 _EdgeColor;
float _EdgeWidth;
float _NoiseScale;
float _Pinch;
float _Swirl;
float _Ripple;
float _Wavelength;
sampler2D _LoKRWarpGrab;

struct appdata_t
{
	float4 vertex : POSITION;
	float4 color : COLOR;
	float2 texcoord : TEXCOORD0;
};

struct v2f
{
	float4 vertex : SV_POSITION;
	fixed4 color : COLOR;
	float2 texcoord : TEXCOORD0;
	float2 local : TEXCOORD1;
};

v2f PresetVert(appdata_t v)
{
	v2f o;
	o.vertex = UnityObjectToClipPos(v.vertex);
	o.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
	o.color = v.color * _Color;
	float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
	float3 origin = mul(unity_ObjectToWorld, float4(0, 0, 0, 1)).xyz;
	o.local = (world - origin).xy;
	return o;
}

v2f PresetVertOffset(appdata_t v, float2 direction, float pixels)
{
	v2f o = PresetVert(v);
	o.vertex.xy += direction * pixels * 2.0 / _ScreenParams.xy * o.vertex.w;
	return o;
}

float PresetPulse(float speed, float low)
{
	return speed <= 0 ? 1.0 : lerp(low, 1.0, 0.5 + 0.5 * sin(_Time.y * speed * 6.2831853));
}

fixed4 PresetSprite(v2f i)
{
	return tex2D(_MainTex, i.texcoord) * i.color;
}

fixed4 PresetMultiply(v2f i)
{
	fixed4 c = PresetSprite(i);
	return lerp(fixed4(1, 1, 1, 1), c, c.a);
}

fixed4 PresetPremultiplied(v2f i)
{
	return tex2D(_MainTex, i.texcoord) * i.color * i.color.a;
}

fixed4 PresetWarp(v2f i)
{
	float mask = saturate(tex2D(_MainTex, i.texcoord).a * i.color.a);
	float2 d = i.local;
	float r = length(d);
	float pinch = _Pinch >= 0 ? 1.0 + _Pinch * mask : 1.0 / (1.0 - _Pinch * mask);
	float turn = _Swirl * 6.2831853 * mask;
	float s = sin(turn);
	float c = cos(turn);
	float2 from = float2(d.x * c - d.y * s, d.x * s + d.y * c) * pinch;
	if (r > 0.0001 && _Ripple > 0)
	{
		from += d / r * (_Ripple * _Wavelength * 0.25 * mask * sin((r / _Wavelength - _Time.y * _Speed) * 6.2831853));
	}
	float3 origin = float3(unity_ObjectToWorld._m03, unity_ObjectToWorld._m13, unity_ObjectToWorld._m23);
	float4 grab = ComputeGrabScreenPos(UnityWorldToClipPos(origin + float3(from, 0)));
	return fixed4(tex2D(_LoKRWarpGrab, grab.xy / grab.w).rgb, saturate(mask * 16.0));
}

float PresetSilhouette(v2f i)
{
	return smoothstep(0.3, 0.6, tex2D(_MainTex, i.texcoord).a) * i.color.a;
}

fixed4 PresetGlow(v2f i, float weight)
{
	float a = saturate(PresetSilhouette(i) * weight * _Intensity * PresetPulse(_Speed, 0.45) * _PresetColor.a);
	return fixed4(_PresetColor.rgb * a, a * 0.55);
}

fixed4 PresetOutline(v2f i)
{
	return fixed4(_PresetColor.rgb, PresetSilhouette(i) * _PresetColor.a * PresetPulse(_Speed, 0.35));
}

float PresetHash(float2 p)
{
	return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
}

float PresetValueNoise(float2 p)
{
	float2 cell = floor(p);
	float2 f = frac(p);
	float2 u = f * f * (3.0 - 2.0 * f);
	float a = PresetHash(cell);
	float b = PresetHash(cell + float2(1, 0));
	float c = PresetHash(cell + float2(0, 1));
	float d = PresetHash(cell + float2(1, 1));
	return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
}

float PresetNoise(float2 p)
{
	return saturate(0.65 * PresetValueNoise(p) + 0.35 * PresetValueNoise(p * 2.7 + 17.3));
}

float PresetBody(fixed4 tex)
{
	float solid = smoothstep(0.3, 0.6, tex.a);
	float lit = smoothstep(0.08, 0.25, dot(tex.rgb, float3(0.299, 0.587, 0.114)));
	return max(solid, lit);
}

float2 PresetNoisePosition(v2f i)
{
	return _MainTex_TexelSize.z > 16 ? i.texcoord * _MainTex_TexelSize.zw * (_NoiseScale / 100.0) : i.local * _NoiseScale;
}

fixed4 PresetDissolve(v2f i)
{
	fixed4 c = PresetSprite(i);
	float amount = _Speed > 0 ? _Amount * (0.5 - 0.5 * cos(_Time.y * _Speed * 6.2831853)) : _Amount;
	float n = smoothstep(0.22, 0.78, PresetNoise(PresetNoisePosition(i)));
	float t = amount * (1.0 + _EdgeWidth) - _EdgeWidth;
	float edge = _EdgeWidth > 0 ? 1.0 - smoothstep(t + _EdgeWidth * 0.6, t + _EdgeWidth, n) : 0.0;
	c.rgb = lerp(c.rgb, _EdgeColor.rgb, edge * _EdgeColor.a);
	c.a *= step(t, n);
	return c;
}

fixed4 PresetTint(v2f i)
{
	fixed4 tex = tex2D(_MainTex, i.texcoord);
	fixed4 c = tex * i.color;
	float light = dot(c.rgb, float3(0.299, 0.587, 0.114));
	float3 tinted = saturate(_PresetColor.rgb * (0.25 + 1.1 * light));
	c.rgb = lerp(c.rgb, tinted, saturate(_Amount * PresetPulse(_Speed, 0.0) * _PresetColor.a * PresetBody(tex)));
	return c;
}

fixed4 PresetFlash(v2f i)
{
	fixed4 tex = tex2D(_MainTex, i.texcoord);
	fixed4 c = tex * i.color;
	float f = _Speed > 0 ? pow(0.5 + 0.5 * sin(_Time.y * _Speed * 6.2831853), 3.0) : 1.0;
	c.rgb = lerp(c.rgb, _PresetColor.rgb, saturate(_Amount * f * _PresetColor.a * PresetBody(tex)));
	return c;
}

#endif
