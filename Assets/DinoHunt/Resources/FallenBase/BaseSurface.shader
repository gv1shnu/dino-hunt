// Every solid surface of the fallen base. Colour comes from the vertices, detail from a tiling noise
// texture made in code (see SurfaceNoise.cs) and laid on in world space, so no mesh needs unwrapping.
Shader "DinoHunt/BaseSurface"
{
    Properties
    {
        [NoScaleOffset] _NoiseTex ("Noise (broad, grain, cracks, streaks)", 2D) = "gray" {}
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Cull [_Cull]

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _NoiseTex_ST;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);
            float _BaseWetness; // 0 dry .. 1 soaked, set by the weather

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;      // rgb albedo, a how open to the sky (rain and daylight)
                float2 uv : TEXCOORD0;     // metres along the face
                float2 surface : TEXCOORD1; // x kind (SurfaceKind), y smoothness
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 color : COLOR;
                float4 uvSurface : TEXCOORD2;
                half fog : TEXCOORD3;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                o.uvSurface = float4(v.uv, v.surface);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            // Tilt the normal by the slope of a height, measured from neighbouring pixels.
            float3 Bump(float3 n, float3 p, float height, float strength)
            {
                float3 dx = ddx(p), dy = ddy(p);
                float3 r1 = cross(dy, n), r2 = cross(n, dx);
                float det = dot(dx, r1);
                float3 slope = sign(det) * (ddx(height) * r1 + ddy(height) * r2) * strength;
                return normalize(max(abs(det), 1e-6) * n - slope);
            }

            half4 Frag(Varyings i, half face : VFACE) : SV_Target
            {
                float3 n = normalize(i.normalWS) * (face >= 0 ? 1 : -1);
                float3 p = i.positionWS * 0.5; // metres
                float3 a = abs(n);
                float2 plane = a.y > a.x && a.y > a.z ? p.xz : a.x > a.z ? p.zy : p.xy;
                float2 uv = i.uvSurface.xy;
                int kind = (int)round(i.uvSurface.z);
                half smoothness = i.uvSurface.w, metallic = 0;

                half4 broad = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, plane * 0.045);
                half4 fine = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, plane * 0.31 + 0.37);
                half4 grain = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, plane * 1.7);
                half3 albedo = i.color.rgb;
                float height = grain.g * 0.012 + fine.r * 0.02;

                if (kind == 1) // concrete: stains running down, hairline cracks
                {
                    half drip = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(plane.x * 0.35, plane.y * 0.03)).a;
                    albedo *= lerp(0.62, 1.12, fine.r) * lerp(1, 0.72, a.y < 0.5 ? drip : 0) * lerp(0.86, 1.05, grain.g);
                    half crack = smoothstep(0.72, 0.98, fine.b) * smoothstep(0.52, 0.72, broad.g * 0.5 + broad.r * 0.6); // only in worn patches
                    albedo *= 1 - crack * 0.55; height -= crack * 0.02;
                }
                else if (kind == 2) // corrugated sheet: ridges along v, rust from the edges
                {
                    float ridge = sin(uv.x * 36.0);
                    height = ridge * 0.012 + fine.g * 0.004;
                    half rust = smoothstep(0.42, 0.72, broad.r * 0.55 + SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(plane.x * 0.5, plane.y * 0.05)).a * 0.6);
                    albedo = lerp(albedo * lerp(0.75, 1.05, fine.r), half3(0.27, 0.115, 0.05) * lerp(0.6, 1.3, grain.g), rust);
                    metallic = 0.5 * (1 - rust); smoothness *= 1 - rust * 0.7;
                }
                else if (kind == 3) // sand and earth
                {
                    float ripple = sin((p.x * 0.35 + p.z * 1.9 + broad.r * 7.0) * 2.4) * 0.5 + 0.5;
                    height = grain.g * 0.02 + fine.r * 0.05 + ripple * 0.02 * i.color.a;
                    albedo *= lerp(0.7, 1.15, fine.r) * lerp(0.82, 1.1, grain.g);
                }
                else if (kind == 4) // asphalt: grit, crack network, tar seams
                {
                    half worn = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, plane * 0.021 + 0.6).r;
                    half crack = smoothstep(0.8, 0.97, SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, plane * 0.11 + (fine.r - 0.5) * 0.05).b) * smoothstep(0.42, 0.62, worn);
                    crack = max(crack, smoothstep(0.7, 0.95, fine.b) * smoothstep(0.62, 0.78, worn));
                    albedo *= lerp(0.7, 1.18, broad.r) * lerp(0.72, 1.2, grain.g);
                    albedo = lerp(albedo, half3(0.035, 0.04, 0.03), crack * 0.85);
                    height = grain.g * 0.008 - crack * 0.03;
                }
                else if (kind == 5) // painted steel, flaking to rust
                {
                    half rust = smoothstep(0.5, 0.66, fine.r * 0.6 + broad.g * 0.25 + fine.a * 0.25);
                    albedo = lerp(albedo * lerp(0.8, 1.08, broad.r), half3(0.24, 0.10, 0.045) * lerp(0.6, 1.35, grain.g), rust);
                    height = -rust * 0.006 + grain.g * 0.003;
                    metallic = 0.35 * (1 - rust); smoothness *= 1 - rust * 0.6;
                }
                else if (kind == 6) // planks along u
                {
                    float board = abs(frac(uv.y * 5.0) - 0.5) * 2;
                    half gap = smoothstep(0.9, 0.98, board);
                    half vein = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(uv.y * 1.6 + floor(uv.y * 5.0) * 0.37, uv.x * 0.12)).a;
                    albedo *= lerp(0.65, 1.15, vein) * (1 - gap * 0.8);
                    height = -gap * 0.03 + vein * 0.006;
                }
                else if (kind == 7) // cloth and canvas
                {
                    albedo *= lerp(0.72, 1.1, fine.r) * lerp(0.9, 1.06, grain.g);
                    height = (sin(uv.x * 90.0) + sin(uv.y * 90.0)) * 0.0015 + fine.r * 0.03;
                }
                else
                {
                    albedo *= lerp(0.8, 1.08, fine.r) * lerp(0.92, 1.05, grain.g);
                }

                float far = saturate(1 - distance(i.positionWS, _WorldSpaceCameraPos) / 110.0);
                n = Bump(n, p, height, far);

                // Rain darkens whatever is open to the sky and pools on level ground.
                half wet = _BaseWetness * i.color.a;
                half pool = wet * smoothstep(0.93, 0.99, n.y) * smoothstep(0.5, 0.62, 1 - broad.r) * (kind == 1 || kind == 4 ? 1 : 0.25);
                albedo *= 1 - wet * 0.32;
                smoothness = lerp(lerp(smoothness, max(smoothness, 0.55), wet * 0.8), 0.94, pool);
                n = normalize(lerp(n, float3(0, 1, 0), pool * 0.9));

                InputData d = (InputData)0;
                d.positionWS = i.positionWS;
                d.positionCS = i.positionCS;
                d.normalWS = n;
                d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                d.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                d.fogCoord = InitializeInputDataFog(float4(i.positionWS, 1), i.fog);
                // Roofed rooms get far less sky light. There is no baked lighting to say so.
                d.bakedGI = SampleSH(n) * lerp(0.14, 1.0, i.color.a);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                d.shadowMask = 1;

                SurfaceData s = (SurfaceData)0;
                s.albedo = saturate(albedo);
                s.metallic = metallic;
                s.smoothness = smoothness;
                s.occlusion = lerp(0.35, 1, i.color.a);
                s.alpha = 1;
                if (kind == 9) { s.emission = i.color.rgb * 6; }

                half4 c = UniversalFragmentPBR(d, s);
                c.rgb = MixFog(c.rgb, d.fogCoord);
                return half4(c.rgb, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Vert(float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); }
            half Frag(float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            struct V { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            V Vert(float4 p : POSITION, float3 n : NORMAL)
            {
                V o;
                o.positionCS = TransformObjectToHClip(p.xyz);
                o.normalWS = TransformObjectToWorldNormal(n);
                return o;
            }
            half4 Frag(V i) : SV_Target { return half4(NormalizeNormalPerPixel(i.normalWS), 0); }
            ENDHLSL
        }
    }
}
