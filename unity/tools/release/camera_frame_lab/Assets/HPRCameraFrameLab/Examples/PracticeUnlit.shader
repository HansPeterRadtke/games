// Original private teaching shader, ChatGPT-assisted. Engine include only.
Shader "HPR/CameraFrameLab/PracticeUnlit"
{
    Properties { _Color ("Color", Color) = (0.25, 0.7, 0.85, 1) }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Color;
            struct Input { float4 vertex : POSITION; };
            struct Output { float4 pos : SV_POSITION; };
            Output vert(Input v) { Output o; o.pos = UnityObjectToClipPos(v.vertex); return o; }
            fixed4 frag(Output i) : SV_Target { return _Color; }
            ENDCG
        }
    }
    Fallback Off
}
