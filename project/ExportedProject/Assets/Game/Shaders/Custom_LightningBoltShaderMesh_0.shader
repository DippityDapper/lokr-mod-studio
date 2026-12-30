Shader "Custom/LightningBoltShaderMesh"
{
    Properties
    {
        _MainTex ("Main Texture (RGBA)", 2D) = "white" {}
        _TintColor ("Tint Color (RGB)", Color) = (1,1,1,1)
        _InvFade ("Soft Particles Factor", Range(0.01, 100)) = 1
        _JitterMultiplier ("Jitter Multiplier (Float)", Float) = 0
        _Turbulence ("Turbulence (Float)", Float) = 0
        _TurbulenceVelocity ("Turbulence Velocity (Vector)", Vector) = (0,0,0,0)
        _SrcBlendMode ("SrcBlendMode (Source Blend Mode)", Float) = 5
        _DstBlendMode ("DstBlendMode (Destination Blend Mode)", Float) = 1
    }

    SubShader
    {
        Tags { "Queue"="Transparent+1" }

        Pass
        {
            Name "LinePass"
            LOD 100
            Blend [_SrcBlendMode] [_DstBlendMode]
            ZWrite Off
            Cull Off
        CGPROGRAM
            #pragma vertex LightningVertexLine
            #pragma fragment LightningFragment
            #pragma multi_compile __ SOFTPARTICLES_ON
            #pragma multi_compile __ INTENSITY_FLICKER
            #pragma multi_compile __ ORTHOGRAPHIC_XZ
            #pragma multi_compile __ ORTHOGRAPHIC_XY
            #pragma multi_compile __ PERSPECTIVE
            #include "LightningBoltShaderMesh.cginc"
        ENDCG
        }
    }
}
