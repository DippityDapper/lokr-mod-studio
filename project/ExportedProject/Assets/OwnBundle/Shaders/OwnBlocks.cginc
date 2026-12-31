#ifndef OWN_BLOCKS_INCLUDED
#define OWN_BLOCKS_INCLUDED

#include "OwnPresets.cginc"

sampler2D _NextTex;
float _FrameBlend;
float _FrameSource;
float4 _StepsA;
float4 _StepsB;
sampler2D _Layer1Tex;
float4 _Layer1Tex_TexelSize;
fixed4 _Layer1Color;
float4 _Layer1;
float4 _Layer1Scroll;
sampler2D _Layer2Tex;
float4 _Layer2Tex_TexelSize;
fixed4 _Layer2Color;
float4 _Layer2;
float4 _Layer2Scroll;
float4 _DissolveA;
fixed4 _DissolveEdge;
fixed4 _RampDark;
fixed4 _RampMiddle;
fixed4 _RampLight;
float _RampAmount;
fixed4 _RimColor;
float4 _Rim;
float4 _Bright;
float4 _Mask;
float _MaskInvert;
sampler2D _MaskTex;
float _BlendMode;
float4 _Warp;
float4 _WarpMore;

struct appdata_blocks
{
	float4 vertex : POSITION;
	float4 color : COLOR;
	float4 texcoord : TEXCOORD0;
	float frameShare : TEXCOORD1;
};

struct v2f_blocks
{
	float4 vertex : SV_POSITION;
	fixed4 color : COLOR;
	float4 texcoord : TEXCOORD0;
	float2 local : TEXCOORD1;
	float frameShare : TEXCOORD2;
};

v2f_blocks BlocksVert(appdata_blocks v)
{
	v2f_blocks o;
	o.vertex = UnityObjectToClipPos(v.vertex);
	o.texcoord.xy = TRANSFORM_TEX(v.texcoord.xy, _MainTex);
	o.texcoord.zw = TRANSFORM_TEX(v.texcoord.zw, _MainTex);
	o.color = v.color * _Color;
	float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
	float3 origin = mul(unity_ObjectToWorld, float4(0, 0, 0, 1)).xyz;
	o.local = (world - origin).xy;
	o.frameShare = v.frameShare;
	return o;
}

float BlocksLight(float3 c)
{
	return dot(c, float3(0.299, 0.587, 0.114));
}

float BlocksWave(float speed)
{
	return 0.5 - 0.5 * cos(_Time.y * speed * 6.2831853);
}

fixed4 BlocksLayerPicture(sampler2D picture, float4 texel, float4 layer, float4 scroll, fixed4 tint, float2 pixels, float2 dx, float2 dy)
{
	float2 per = texel.xy / max(layer.z, 0.001);
	float2 at = pixels * per + _Time.y * scroll.xy;
	return tex2Dgrad(picture, frac(at), dx * per, dy * per) * tint;
}

float3 BlocksLayerMix(float3 c, fixed4 picture, float4 layer)
{
	float amount = saturate(picture.a * layer.y);
	if (layer.x > 1.5)
	{
		return c * lerp(float3(1, 1, 1), picture.rgb, amount);
	}
	if (layer.x > 0.5)
	{
		return c + picture.rgb * amount;
	}
	return lerp(c, picture.rgb, amount);
}

float BlocksRimLight(float2 uv, float2 dx, float2 dy, float alpha)
{
	float2 reach = _MainTex_TexelSize.xy * _Rim.x;
	float around = 0;
	around += tex2Dgrad(_MainTex, uv + float2(1, 0) * reach, dx, dy).a;
	around += tex2Dgrad(_MainTex, uv + float2(-1, 0) * reach, dx, dy).a;
	around += tex2Dgrad(_MainTex, uv + float2(0, 1) * reach, dx, dy).a;
	around += tex2Dgrad(_MainTex, uv + float2(0, -1) * reach, dx, dy).a;
	around += tex2Dgrad(_MainTex, uv + float2(0.7071, 0.7071) * reach, dx, dy).a;
	around += tex2Dgrad(_MainTex, uv + float2(-0.7071, 0.7071) * reach, dx, dy).a;
	around += tex2Dgrad(_MainTex, uv + float2(0.7071, -0.7071) * reach, dx, dy).a;
	around += tex2Dgrad(_MainTex, uv + float2(-0.7071, -0.7071) * reach, dx, dy).a;
	around += tex2Dgrad(_MainTex, uv + float2(0.5, 0) * reach, dx, dy).a;
	around += tex2Dgrad(_MainTex, uv + float2(-0.5, 0) * reach, dx, dy).a;
	around += tex2Dgrad(_MainTex, uv + float2(0, 0.5) * reach, dx, dy).a;
	around += tex2Dgrad(_MainTex, uv + float2(0, -0.5) * reach, dx, dy).a;
	around += tex2Dgrad(_MainTex, uv + float2(0.3536, 0.3536) * reach, dx, dy).a;
	around += tex2Dgrad(_MainTex, uv + float2(-0.3536, 0.3536) * reach, dx, dy).a;
	around += tex2Dgrad(_MainTex, uv + float2(0.3536, -0.3536) * reach, dx, dy).a;
	around += tex2Dgrad(_MainTex, uv + float2(-0.3536, -0.3536) * reach, dx, dy).a;
	float edge = saturate((alpha - around / 16.0) * 2.0);
	return edge * _Rim.y * PresetPulse(_Rim.z, 0.35) * _RimColor.a;
}

fixed4 BlocksDissolve(fixed4 c, v2f_blocks i)
{
	float amount = _DissolveA.y > 0 ? _DissolveA.x * BlocksWave(_DissolveA.y) : _DissolveA.x;
	float2 at = _MainTex_TexelSize.z > 16 ? i.texcoord.xy * _MainTex_TexelSize.zw * (_DissolveA.w / 100.0) : i.local * _DissolveA.w;
	float n = smoothstep(0.22, 0.78, PresetNoise(at));
	float width = _DissolveA.z;
	float t = amount * (1.0 + width) - width;
	float edge = width > 0 ? 1.0 - smoothstep(t + width * 0.6, t + width, n) : 0.0;
	c.rgb = lerp(c.rgb, _DissolveEdge.rgb, edge * _DissolveEdge.a);
	c.a *= n > t ? 1.0 : 0.0;
	return c;
}

float3 BlocksRamp(float3 c)
{
	float light = saturate(BlocksLight(c));
	float3 ramp = light < 0.5 ? lerp(_RampDark.rgb, _RampMiddle.rgb, light * 2.0) : lerp(_RampMiddle.rgb, _RampLight.rgb, light * 2.0 - 1.0);
	return lerp(c, ramp, _RampAmount);
}

float3 BlocksBrightness(float3 c)
{
	float amount = _Bright.w > 0 ? lerp(1.0, _Bright.x, BlocksWave(_Bright.w)) : _Bright.x;
	c = (c - 0.5) * _Bright.y + 0.5;
	c = lerp(BlocksLight(c).xxx, c, _Bright.z);
	return max(c * amount, 0);
}

fixed4 BlocksStep(fixed4 c, float which, v2f_blocks i, fixed4 layer1, fixed4 layer2, float rim)
{
	[branch] if (which == 1)
	{
		c.rgb = BlocksLayerMix(c.rgb, layer1, _Layer1);
	}
	else if (which == 2)
	{
		c.rgb = BlocksLayerMix(c.rgb, layer2, _Layer2);
	}
	else if (which == 3)
	{
		c = BlocksDissolve(c, i);
	}
	else if (which == 4)
	{
		c.rgb = BlocksRamp(c.rgb);
	}
	else if (which == 5)
	{
		c.rgb += _RimColor.rgb * rim;
	}
	else if (which == 6)
	{
		c.rgb = BlocksBrightness(c.rgb);
	}
	return c;
}

float BlocksMask(float2 uv, float2 dx, float2 dy)
{
	float soft = max(_Mask.y, 0.001);
	float shown;
	[branch] if (_Mask.x > 2.5)
	{
		fixed4 picture = tex2Dgrad(_MaskTex, uv, dx, dy);
		shown = picture.a * max(picture.r, max(picture.g, picture.b));
	}
	else if (_Mask.x > 1.5)
	{
		float along = dot(uv - 0.5, float2(cos(_Mask.w), sin(_Mask.w))) + 0.5;
		shown = 1.0 - smoothstep(_Mask.z - soft, _Mask.z, along);
	}
	else
	{
		float d = length(uv - 0.5) * 2.0;
		shown = 1.0 - smoothstep(_Mask.z * (1.0 - soft), _Mask.z, d);
	}
	return _MaskInvert > 0.5 ? 1.0 - shown : shown;
}

fixed4 BlocksColor(v2f_blocks i)
{
	float2 uv = i.texcoord.xy;
	float2 dx = ddx(uv);
	float2 dy = ddy(uv);
	float2 uv2 = i.texcoord.zw;
	float2 dx2 = ddx(uv2);
	float2 dy2 = ddy(uv2);
	fixed4 tex = tex2D(_MainTex, uv);
	[branch] if (_FrameSource > 1.5)
	{
		tex = lerp(tex, tex2Dgrad(_NextTex, uv, dx, dy), saturate(_FrameBlend));
	}
	else if (_FrameSource > 0.5)
	{
		tex = lerp(tex, tex2Dgrad(_MainTex, uv2, dx2, dy2), saturate(i.frameShare));
	}
	fixed4 c = tex * i.color;
	float2 pixels = uv * _MainTex_TexelSize.zw;
	float2 px = dx * _MainTex_TexelSize.zw;
	float2 py = dy * _MainTex_TexelSize.zw;
	fixed4 layer1 = 0;
	fixed4 layer2 = 0;
	float rim = 0;
	[branch] if (_Layer1.w > 0.5)
	{
		layer1 = BlocksLayerPicture(_Layer1Tex, _Layer1Tex_TexelSize, _Layer1, _Layer1Scroll, _Layer1Color, pixels, px, py);
	}
	[branch] if (_Layer2.w > 0.5)
	{
		layer2 = BlocksLayerPicture(_Layer2Tex, _Layer2Tex_TexelSize, _Layer2, _Layer2Scroll, _Layer2Color, pixels, px, py);
	}
	[branch] if (_Rim.w > 0.5)
	{
		rim = BlocksRimLight(uv, dx, dy, tex.a);
	}
	c = BlocksStep(c, _StepsA.x, i, layer1, layer2, rim);
	c = BlocksStep(c, _StepsA.y, i, layer1, layer2, rim);
	c = BlocksStep(c, _StepsA.z, i, layer1, layer2, rim);
	c = BlocksStep(c, _StepsA.w, i, layer1, layer2, rim);
	c = BlocksStep(c, _StepsB.x, i, layer1, layer2, rim);
	c = BlocksStep(c, _StepsB.y, i, layer1, layer2, rim);
	[branch] if (_Mask.x > 0.5)
	{
		c.a *= BlocksMask(uv, dx, dy);
	}
	c.a = saturate(c.a);
	return c;
}

fixed4 BlocksOutput(fixed4 c, v2f_blocks i)
{
	if (_BlendMode > 3.5)
	{
		return fixed4(c.rgb * i.color.a, c.a);
	}
	if (_BlendMode > 2.5)
	{
		return fixed4(c.rgb * c.a, c.a);
	}
	if (_BlendMode > 1.5)
	{
		return fixed4(lerp(float3(1, 1, 1), c.rgb, c.a), 1);
	}
	if (_BlendMode > 0.5)
	{
		return fixed4(c.rgb * c.a, 0);
	}
	return fixed4(c.rgb * c.a, c.a);
}

fixed4 BlocksWarpOutput(fixed4 c, v2f_blocks i)
{
	float mask = c.a;
	float2 d = i.local;
	float r = length(d);
	float pinch = _Warp.x >= 0 ? 1.0 + _Warp.x * mask : 1.0 / (1.0 - _Warp.x * mask);
	float turn = _Warp.y * 6.2831853 * mask;
	float s = sin(turn);
	float co = cos(turn);
	float2 from = float2(d.x * co - d.y * s, d.x * s + d.y * co) * pinch;
	if (r > 0.0001 && _Warp.z > 0)
	{
		from += d / r * (_Warp.z * _Warp.w * 0.25 * mask * sin((r / _Warp.w - _Time.y * _WarpMore.x) * 6.2831853));
	}
	float3 origin = float3(unity_ObjectToWorld._m03, unity_ObjectToWorld._m13, unity_ObjectToWorld._m23);
	float4 grab = ComputeGrabScreenPos(UnityWorldToClipPos(origin + float3(from, 0)));
	float3 bent = tex2D(_LoKRWarpGrab, grab.xy / grab.w).rgb;
	return fixed4(lerp(bent, c.rgb, saturate(c.a * _WarpMore.y)), saturate(mask * 16.0));
}

#endif
