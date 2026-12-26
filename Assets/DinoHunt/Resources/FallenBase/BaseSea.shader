// The sea: rolling waves, small ripples, sky reflection, and foam running up the beach.
// Vertex colour r holds the water's depth in metres / 8, worked out from the map's ground height.
Shader "DinoHunt/BaseSea"
{
    Properties { [NoScaleOffset] _NoiseTex ("Noise", 2D) = "gray" {} }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-50" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "BaseCommon.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);

            struct V { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float4 waveDepth : TEXCOORD1; };

            // Height and slope of the swell, in world units.
            float3 Swell(float2 p, float size)
            {
                float3 sum = 0;
                float4 waves[4] = { float4(0.10, -1, 0.085, 1.1), float4(-0.35, -0.94, 0.16, 1.55), float4(0.5, -0.86, 0.31, 2.2), float4(-0.12, -0.99, 0.52, 2.9) };
                float heights[4] = { 0.62, 0.30, 0.13, 0.06 };
                for (int i = 0; i < 4; i++)
                {
                    float phase = dot(p, waves[i].xy) * waves[i].z + _Time.y * -waves[i].w * -0.62;
                    float s = sin(phase), a = heights[i] * size;
                    sum.x += (1 - abs(s)) * 2 * a - a; // sharp crests
                    sum.yz += -sign(s) * cos(phase) * 2 * a * waves[i].z * waves[i].xy;
                }
                return sum;
            }

            V Vert(float4 p : POSITION, float4 color : COLOR)
            {
                V o;
                float3 w = TransformObjectToWorld(p.xyz);
                float depth = color.r * 8;
                float3 swell = Swell(w.xz, saturate(depth * 0.45));
                w.y += swell.x + sin(_Time.y * 0.55) * 0.06; // the whole edge breathes in and out
                o.positionWS = w;
                o.positionCS = TransformWorldToHClip(w);
                o.waveDepth = float4(swell, depth);
                return o;
            }

            half4 Frag(V i) : SV_Target
            {
                float2 p = i.positionWS.xz;
                float depth = max(i.waveDepth.w, 0) + i.waveDepth.x * 0.25;
                float3 toEye = _WorldSpaceCameraPos - i.positionWS;
                float dist = length(toEye);
                toEye /= dist;

                float t = _Time.y;
                float2 e = float2(0.35, 0);
                float2 r1 = p * 0.021 + float2(0.010, -0.021) * t, r2 = p * 0.063 + float2(-0.017, -0.03) * t;
                #define RIPPLE(o) (SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, r1 + (o) * 0.021).r * 0.62 + SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, r2 + (o) * 0.063).r * 0.34)
                float h0 = RIPPLE(float2(0, 0)), hx = RIPPLE(e.xy), hz = RIPPLE(e.yx);
                float2 slope = i.waveDepth.yz + float2(hx - h0, hz - h0) / e.x * 0.9;
                float3 n = normalize(float3(-slope.x, 1 + dist * 0.004, -slope.y));

                half fresnel = 0.02 + 0.98 * pow(1 - saturate(dot(n, toEye)), 5);
                float3 r = reflect(-toEye, n);
                r.y = abs(r.y);
                half3 sky = SkyGradient(r);
                half3 body = lerp(half3(0.055, 0.075, 0.06), half3(0.006, 0.022, 0.028), saturate(depth * 0.7));
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                body *= 0.45 + sun.color * sun.shadowAttenuation * 0.35;
                half3 c = lerp(body, min(sky, 6), fresnel);

                // Lines of foam rolling in, broken up by noise, plus crests further out.
                half4 lace = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, p * 0.09 + slope * 0.1 + float2(0, -0.01) * t);
                half4 broad = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, p * 0.013);
                float run = frac(depth * 1.15 + t * 0.13 + broad.r * 1.4);
                half roller = smoothstep(0.72, 0.97, run) * smoothstep(1.0, 0.985, run) * saturate(1.5 - depth) * 1.2;
                half edge = smoothstep(0.16, 0.0, depth);
                half crest = smoothstep(0.42, 0.75, i.waveDepth.x) * 0.5;
                half foam = saturate((roller + edge * 0.9 + crest) * smoothstep(0.25, 0.75, lace.r * 0.6 + lace.b * 0.6));
                half3 foamLight = SampleSH(half3(0, 1, 0)) + sun.color * sun.shadowAttenuation * 0.22;
                c = lerp(c, foamLight * 0.75, foam * 0.85);

                half alpha = saturate(max(smoothstep(0.0, 0.7, depth) * 0.95 + fresnel * 0.4 * saturate(depth * 8), foam * saturate(depth * 30 + 0.2)));
                return half4(MixHaze(c, i.positionWS), alpha);
            }
            ENDHLSL
        }
    }
}
