// Original schematic teaching material; no external package dependency.
Shader "HPR/AnimationGate/PracticeColor"
{
 Properties { _Color ("Station Color", Color) = (1,1,1,1) }
 CGINCLUDE
 #include "UnityCG.cginc"
 fixed4 _Color;
 struct Input { float4 vertex : POSITION; float3 normal : NORMAL; };
 struct Interpolators { float4 position : SV_POSITION; float3 normal : TEXCOORD0; };
 Interpolators Vert(Input v)
 {
     Interpolators o;
     o.position = UnityObjectToClipPos(v.vertex);
     o.normal = UnityObjectToWorldNormal(v.normal);
     return o;
 }
 fixed4 Frag(Interpolators i) : SV_Target
 {
     // Stable illustrative face shading, not a physical lighting model.
     half shade = 0.48h + 0.52h * saturate(dot(normalize(i.normal), normalize(float3(-0.4,0.8,-0.45))));
     return fixed4(_Color.rgb * shade, _Color.a);
 }
 ENDCG
 SubShader
 {
     Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
     Pass
     {
         Tags { "LightMode"="SRPDefaultUnlit" }
         ZWrite On
         CGPROGRAM
         #pragma vertex Vert
         #pragma fragment Frag
         ENDCG
     }
 }
 SubShader
 {
     Tags { "RenderType"="Opaque" "Queue"="Geometry" }
     Pass
     {
         ZWrite On
         CGPROGRAM
         #pragma vertex Vert
         #pragma fragment Frag
         ENDCG
     }
 }
 Fallback Off
}
