Shader "VRChat/CanLiquid"
{
	Properties
	{
		_LiquidColor ("Liquid Color", Color) = (0.10, 0.72, 0.03, 1)
		_TopColor ("Surface Color", Color) = (0.55, 0.98, 0.18, 1)
	}
	SubShader
	{
		Tags { "Queue"="Geometry+1" "RenderType"="Opaque" }
		Cull Off
		ZWrite On
		ZTest LEqual

		Pass
		{
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma target 3.0
			#include "UnityCG.cginc"

			float4 _LiquidColor;
			float4 _TopColor;

			struct appdata
			{
				float4 vertex : POSITION;
				float3 normal : NORMAL;
			};

			struct v2f
			{
				float4 pos : SV_POSITION;
				float3 localPos : TEXCOORD0;
				float3 localNormal : TEXCOORD1;
			};

			v2f vert(appdata v)
			{
				v2f o;
				o.pos = UnityObjectToClipPos(v.vertex);
				o.localPos = v.vertex.xyz;
				o.localNormal = v.normal;
				return o;
			}

			fixed4 frag(v2f i) : SV_Target
			{
				// Mesh is already the liquid volume (bottom half of the can).
				// Bone +Y points at the bottom, so the mouth sees the -Y cap.
				float3 nrm = normalize(i.localNormal);
				float surface = saturate(-nrm.y);
				float along = saturate(i.localPos.y * -0.5 + 0.5);
				float3 body = lerp(_LiquidColor.rgb * 0.5, _LiquidColor.rgb, along);
				float3 col = lerp(body, _TopColor.rgb, surface);
				return float4(col, 1);
			}
			ENDCG
		}
	}
	Fallback Off
}
