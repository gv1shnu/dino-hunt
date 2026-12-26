// Stains on the ground: scorch marks, drag trails, tyre tracks. Only ever darkens what is below.
Shader "DinoHunt/BaseDecal"
{
    Properties { [NoScaleOffset] _NoiseTex ("Noise", 2D) = "gray" {} }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-100" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Blend DstColor Zero
            ZWrite Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "BaseCommon.hlsl"
            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);
            struct V { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float2 uv : TEXCOORD1; half4 color : COLOR; };
            V Vert(float4 p : POSITION, float2 uv : TEXCOORD0, half4 color : COLOR)
            {
                V o;
                o.positionWS = TransformObjectToWorld(p.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = uv;
                o.color = color;
                return o;
            }
            half4 Frag(V i) : SV_Target
            {
                // uv runs -1..1 across the stain; colour is the tint at full strength, alpha the strength.
                half4 n = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, i.positionWS.xz * 0.11);
                half edge = saturate((1 - length(i.uv)) * 2.2 + (n.r - 0.5) * 1.1) * saturate((1 - length(i.uv)) * 6);
                half strength = edge * i.color.a * lerp(0.55, 1.1, n.g);
                float3 v = i.positionWS - _WorldSpaceCameraPos;
                float haze = length(v) * unity_FogParams.x;
                return half4(lerp(half3(1, 1, 1), i.color.rgb, saturate(strength) * exp2(-haze * haze)), 1);
            }
            ENDHLSL
        }
    }
}
