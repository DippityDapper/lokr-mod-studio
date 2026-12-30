#include "UnityCG.cginc"

sampler2D _MainTex;
fixed4 _TintColor;
float _JitterMultiplier;
float _Turbulence;
float4 _TurbulenceVelocity;
float4 _LightningTime;
float4 _IntensityFlicker;
sampler2D _IntensityFlickerTexture;
float _InvFade;
UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

struct appdata_t
{
    float4 vertex : POSITION;
    float4 dir : TANGENT;
    fixed4 color : COLOR;
    float3 lineDir : NORMAL;
    float4 texcoord : TEXCOORD0;
    float4 lifeTime : TEXCOORD1;
};

struct v2f
{
    float2 texcoord : TEXCOORD0;
    fixed4 color : COLOR;
    float4 vertex : SV_POSITION;
#if defined(SOFTPARTICLES_ON)
    float4 projPos : TEXCOORD1;
#endif
};

float LightningFade(float4 lifeTime, float now)
{
    float fadeIn = saturate((now - lifeTime.x) / max(lifeTime.y - lifeTime.x + 0.00001, 0.00001));
    float fadeOut = 1.0 - saturate((now - lifeTime.z) / max(lifeTime.w - lifeTime.z, 0.00001));
    float fade = now < lifeTime.y ? fadeIn : fadeOut;
#if defined(INTENSITY_FLICKER)
    float flicker = tex2Dlod(_IntensityFlickerTexture, float4(now * _IntensityFlicker.z + lifeTime.x, lifeTime.x, 0, 0)).a + _IntensityFlicker.w;
    return saturate(lerp(_IntensityFlicker.x, _IntensityFlicker.y, flicker) * fade);
#else
    return min(fade, 1.0);
#endif
}

float LightningJitter(float3 position)
{
    return frac(sin(dot(position * _LightningTime.xyz, float3(12.9898, 78.233, 45.5432))) * 43758.5453) * _JitterMultiplier;
}

float3 LightningTurbulence(float4 dir, float elapsed)
{
    float amount = _Turbulence / max(abs(dir.w), 0.5) * elapsed;
#if defined(PERSPECTIVE)
    return normalize(dir.xyz) * amount + _TurbulenceVelocity.xyz * elapsed;
#elif defined(ORTHOGRAPHIC_XY)
    float2 offset = (dir.xy * rsqrt(dot(dir, dir))) * amount + _TurbulenceVelocity.xy * elapsed;
    return float3(offset, 0);
#else
    float2 offset = (normalize(dir.xz) + _TurbulenceVelocity.xz * elapsed) * amount;
    return float3(offset.x, 0, offset.y);
#endif
}

v2f LightningFinish(appdata_t v, float3 position, fixed4 color)
{
    v2f o;
    o.texcoord = v.texcoord.xy;
    o.color = color;
    o.vertex = UnityObjectToClipPos(float4(position, 1));
#if defined(SOFTPARTICLES_ON)
    o.projPos = ComputeScreenPos(o.vertex);
    COMPUTE_EYEDEPTH(o.projPos.z);
#endif
    return o;
}

v2f LightningVertexLine(appdata_t v)
{
    float now = _LightningTime.y;
    float fade = LightningFade(v.lifeTime, now);
    float elapsed = (now - v.lifeTime.x) / (v.lifeTime.w - v.lifeTime.x);
    fixed4 tint = fade * _TintColor * float4(v.color.rgb, 1);
    tint.a *= v.color.a * 10.0;
    float jitter = 1.0 + LightningJitter(v.vertex.xyz);
#if defined(PERSPECTIVE)
    float3 side = normalize(cross(v.dir.xyz, _WorldSpaceCameraPos.xyz - v.vertex.xyz)) * v.dir.w;
#elif defined(ORTHOGRAPHIC_XY)
    float3 side = float3(normalize(float2(-v.dir.y, v.dir.x)) * v.dir.w, 0);
#else
    float2 sideXZ = normalize(float2(-v.dir.z, v.dir.x)) * v.dir.w;
    float3 side = float3(sideXZ.x, 0, sideXZ.y);
#endif
    float3 position = v.vertex.xyz + side * jitter + LightningTurbulence(v.dir, elapsed);
    return LightningFinish(v, position, tint);
}

v2f LightningVertexGlow(appdata_t v)
{
    float now = _LightningTime.y;
    float fade = LightningFade(v.lifeTime, now);
    float elapsed = (now - v.lifeTime.x) / (v.lifeTime.w - v.lifeTime.x);
    fixed4 tint = fade * _TintColor * float4(v.color.rgb, 1);
    tint.a *= v.texcoord.w;
    float jitter = 1.0 + LightningJitter(v.vertex.xyz) * 0.05;
    float width = abs(v.dir.w) * 2.0 * v.texcoord.z;
    float along = (v.texcoord.x - 0.5) * 2.0 * width * 1.5;
    float widthSign = v.dir.w / abs(v.dir.w);
#if defined(PERSPECTIVE)
    float3 side = cross(normalize(v.lineDir), normalize(_WorldSpaceCameraPos.xyz - v.vertex.xyz)) * width * widthSign;
    float3 position = v.vertex.xyz + normalize(v.lineDir) * along + side * jitter;
#elif defined(ORTHOGRAPHIC_XY)
    float2 side = normalize(float2(-v.lineDir.y, v.lineDir.x)) * width * widthSign;
    float3 position = float3(v.vertex.xy + normalize(v.lineDir.xy) * along + side * jitter, v.vertex.z);
#else
    float2 side = normalize(float2(-v.lineDir.z, v.lineDir.x)) * width * widthSign;
    float2 positionXZ = v.vertex.xz + normalize(v.lineDir.xz) * along + side * jitter;
    float3 position = float3(positionXZ.x, v.vertex.y, positionXZ.y);
#endif
    position += LightningTurbulence(v.dir, elapsed);
    return LightningFinish(v, position, tint);
}

fixed4 LightningFragment(v2f i) : SV_Target
{
    fixed4 color = i.color;
#if defined(SOFTPARTICLES_ON)
    float sceneZ = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.projPos)));
    color.a *= saturate(_InvFade * (sceneZ - i.projPos.z));
#endif
    return tex2D(_MainTex, i.texcoord) * color;
}
