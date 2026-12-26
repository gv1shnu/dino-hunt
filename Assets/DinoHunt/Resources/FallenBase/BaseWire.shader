// Chain-link fence: the mesh is drawn per pixel and thins out to a grey veil in the distance.
Shader "DinoHunt/BaseWire"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-20" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "BaseCommon.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct V { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float2 uv : TEXCOORD1; };
            V Vert(float4 p : POSITION, float2 uv : TEXCOORD0)
            {
                V o;
                o.positionWS = TransformObjectToWorld(p.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = uv;
                return o;
            }
            half4 Frag(V i) : SV_Target
            {
                const float Hole = 0.085, Wire = 0.045; // metres, and wire as a share of a hole
                float2 d = float2(i.uv.x + i.uv.y, i.uv.x - i.uv.y) / Hole;
                float2 w = fwidth(d);
                float2 line2 = abs(frac(d) - 0.5);
                float2 on = saturate((Wire * 0.5 - line2) / max(w, 1e-4) + 0.5) * saturate(Wire / max(w, Wire)) ;
                float veil = saturate(max(w.x, w.y) * 1.2 - 0.3);
                half alpha = lerp(max(on.x, on.y), Wire * 2.2, veil) * 0.95;
                half3 c = half3(0.16, 0.13, 0.11) * (SampleSH(half3(0, 1, 0)) + 0.3 * _MainLightColor.rgb);
                return half4(MixHaze(c, i.positionWS), alpha);
            }
            ENDHLSL
        }
    }
}
