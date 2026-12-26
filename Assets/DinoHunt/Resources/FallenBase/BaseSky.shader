// Storm at the end of the day: heavy cloud, one bright gap over the sea.
Shader "DinoHunt/BaseSky"
{
    Properties { [NoScaleOffset] _NoiseTex ("Noise", 2D) = "gray" {} }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "BaseCommon.hlsl"
            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);

            struct V { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };
            V Vert(float4 p : POSITION) { V o; o.positionCS = TransformObjectToHClip(p.xyz); o.dir = p.xyz; return o; }

            half4 Frag(V i) : SV_Target
            {
                float3 d = normalize(i.dir);
                half3 c = SkyGradient(d);
                float2 uv = d.xz / (max(d.y, 0) + 0.16) * 0.10;
                float t = _Time.y * 0.0022;
                half2 a = SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, uv + t, 0).rg;
                half b = SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, uv * 2.7 - t * 1.7 + a.r * 0.08, 0).r;
                half e = SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, uv * 7.3 + t * 3 + b * 0.05, 0).r;
                half cloud = a.r * 0.5 + b * 0.33 + e * 0.17;
                half cover = smoothstep(0.30, 0.62, cloud) * smoothstep(0.015, 0.16, d.y);
                half side = pow(saturate(dot(normalize(d.xz + 1e-4), normalize(_BaseSunDirection.xz)) * 0.5 + 0.5), 4);
                // Undersides catch the glow near the gap and go slate grey away from it.
                half3 dark = lerp(half3(0.022, 0.027, 0.034), half3(0.075, 0.085, 0.097), smoothstep(0.75, 0.4, cloud));
                half3 lit = dark + _BaseGlow * side * smoothstep(0.62, 0.36, cloud) * 0.5 * exp(-saturate(d.y) * 3.5);
                return half4(lerp(c, lit, cover * 0.93), 1);
            }
            ENDHLSL
        }
    }
}
