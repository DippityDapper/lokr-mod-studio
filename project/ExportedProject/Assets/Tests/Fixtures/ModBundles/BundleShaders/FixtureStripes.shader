Shader "LoKR Fixtures/Stripes"
{
	Properties
	{
		[PerRendererData] _MainTex ("Picture", 2D) = "white" {}
		_Color ("Tint", Color) = (1,1,1,1)
		_StripeColor ("Stripe colour", Color) = (0.2,0.8,1,1)
		_Stripes ("Stripes per unit", Range(0.5,32)) = 4
		_Speed ("Speed", Range(0,10)) = 1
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
		}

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
				float2 world : TEXCOORD1;
			};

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
