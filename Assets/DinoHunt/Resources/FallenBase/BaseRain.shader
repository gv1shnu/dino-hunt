// Light rain: one mesh of streaks that wraps around the camera. None falls under a roof.
Shader "DinoHunt/BaseRain"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+50" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "BaseCommon.hlsl"
            float4 _BaseRoofs[8]; // min x, min z, max x, max z

            struct V { float4 positionCS : SV_POSITION; half2 uv : TEXCOORD0; half alpha : TEXCOORD1; };

            V Vert(float3 seed : POSITION, float2 corner : TEXCOORD0)
            {
                const float3 Box = float3(44, 26, 44);
                float3 fall = float3(-2.5, -34, -7) * (0.85 + seed.x * 0.3);
                float3 eye = _WorldSpaceCameraPos;
                float3 p = frac(seed + (fall * _Time.y - eye) / Box) * Box - Box * 0.5 + eye;

                float3 toEye = eye - p;
                float3 along = normalize(fall), across = normalize(cross(along, toEye));
                float distance = length(toEye);
                V o;
                o.alpha = saturate(distance * 0.25 - 0.4) * saturate((22 - distance) / 8);
                for (int i = 0; i < 8; i++)
                    if (p.x > _BaseRoofs[i].x && p.x < _BaseRoofs[i].z && p.z > _BaseRoofs[i].y && p.z < _BaseRoofs[i].w) o.alpha = 0;
                p += across * corner.x * (0.010 + distance * 0.0009) - along * corner.y * 0.85;
                o.positionCS = o.alpha > 0 ? TransformWorldToHClip(p) : float4(0, 0, -10, 1);
                o.uv = corner;
                return o;
            }
            half4 Frag(V i) : SV_Target
            {
                half shape = (1 - abs(i.uv.x)) * i.uv.y * (1 - i.uv.y) * 4;
                return half4(half3(0.55, 0.6, 0.66), shape * i.alpha * 0.075);
            }
            ENDHLSL
        }
    }
}
