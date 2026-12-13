// Original schematic material for the Workshop reference scene.
// No external textures, packages or custom runtime component.
Shader "HPR/PreflightWorkshop/ReferenceColor"
{
 Properties { _Color ("Reference Color", Color) = (1,1,1,1) }
 CGINCLUDE
 #include "UnityCG.cginc"
 fixed4 _Color;
 struct Vertex { float4 position : POSITION; float3 normal : NORMAL; };
 struct Raster { float4 position : SV_POSITION; float3 normal : TEXCOORD0; };
 Raster ForwardVertex(Vertex v)
 {
     Raster o;
     o.position = UnityObjectToClipPos(v.position);
     o.normal = UnityObjectToWorldNormal(v.normal);
     return o;
 }
 fixed4 ForwardColor(Raster i) : SV_Target
 {
     // Schematic face shading, intentionally independent of scene lights.
     half face = saturate(dot(normalize(i.normal), normalize(float3(-0.55,0.82,-0.65))));
     return fixed4(_Color.rgb * (0.56h + 0.44h * face), 1);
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
         #pragma vertex ForwardVertex
         #pragma fragment ForwardColor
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
         #pragma vertex ForwardVertex
         #pragma fragment ForwardColor
         ENDCG
     }
 }
 Fallback Off
}
