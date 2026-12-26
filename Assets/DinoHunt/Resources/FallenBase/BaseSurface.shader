// Every solid surface of the fallen base. Colour comes from the vertices, detail from a tiling noise
// texture made in code (see SurfaceNoise.cs) and laid on in world space, so no mesh needs unwrapping.
Shader "DinoHunt/BaseSurface"
{
    Properties
    {
        [NoScaleOffset] _NoiseTex ("Noise (broad, grain, cracks, streaks)", 2D) = "gray" {}
        [NoScaleOffset] _SlopeTex ("Slopes of broad and grain", 2D) = "gray" {}
        [NoScaleOffset] _SkinTex ("Picture of an unwrapped thing", 2D) = "white" {}
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        [HideInInspector] _Carried ("Carried", Float) = 0
        [HideInInspector] _Sky ("Sky", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Cull [_Cull]

        HLSLINCLUDE
        #include "BaseCommon.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _NoiseTex_ST;
            float _Carried; // 1 = held in front of the camera: the grain stays with the thing instead of the world
            float _Sky;     // for a carried thing, how much daylight there is where it is now
        CBUFFER_END

        // A carried thing is drawn in front of everything else, so a gun never pokes into the wall ahead.
        float4 InFront(float4 clip)
        {
            clip.z = lerp(clip.z, clip.z * 0.1 + UNITY_NEAR_CLIP_VALUE * clip.w * 0.9, _Carried);
            return clip;
        }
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);
            TEXTURE2D(_SlopeTex); SAMPLER(sampler_SlopeTex);
            TEXTURE2D(_SkinTex); SAMPLER(sampler_SkinTex);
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
                float3 place : TEXCOORD3;  // where the grain is taken from, and which way the face points there
                float3 faces : TEXCOORD4;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = InFront(TransformWorldToHClip(o.positionWS));
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                o.color.a *= lerp(1, _Sky, _Carried);
                o.place = lerp(o.positionWS, v.positionOS.xyz, _Carried);
                o.faces = lerp(o.normalWS, v.normalOS, _Carried);
                o.uvSurface = float4(v.uv, v.surface);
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
                float3 p = i.place * 0.5; // metres
                float3 a = abs(i.faces);
                float2 plane = a.y > a.x && a.y > a.z ? p.xz : a.x > a.z ? p.zy : p.xy;
                plane *= lerp(1, 6, _Carried); // a finer grain for things in the hand
                float2 uv = i.uvSurface.xy;
                int kind = (int)round(i.uvSurface.z);
                half smoothness = i.uvSurface.w, metallic = 0;

                half4 broad = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, plane * 0.045);
                half4 fine = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, plane * 0.31 + 0.37);
                half4 grain = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, plane * 1.7);
                half3 albedo = i.color.rgb;
                float height = 0, rough = 0.5; // sharp features in metres; overall unevenness

                if (kind == 1) // concrete: stains running down, hairline cracks
                {
                    half drip = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(plane.x * 0.09, plane.y * 0.03)).a;
                    albedo *= lerp(0.62, 1.12, fine.r) * lerp(1, 0.72, a.y < 0.5 ? drip : 0) * lerp(0.86, 1.05, grain.g);
                    half crack = smoothstep(0.72, 0.98, fine.b) * smoothstep(0.52, 0.72, broad.g * 0.5 + broad.r * 0.6); // only in worn patches
                    albedo *= 1 - crack * 0.55;
                }
                else if (kind == 2) // corrugated sheet: ridges along v, rust from the edges
                {
                    float ridge = sin(uv.x * 36.0);
                    height = ridge * 0.012 * saturate(1.5 - fwidth(uv.x) * 18.0); rough = 0.2;
                    half rust = smoothstep(0.52, 0.86, broad.r * 0.55 + SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(plane.x * 0.5, plane.y * 0.05)).a * 0.6);
                    albedo = lerp(albedo * lerp(0.75, 1.05, fine.r), half3(0.175, 0.085, 0.045) * lerp(0.6, 1.3, grain.g), rust);
                    metallic = 0.5 * (1 - rust); smoothness *= 1 - rust * 0.7;
                }
                else if (kind == 3) // sand and earth
                {
                    float ripple = sin((p.x * 0.35 + p.z * 1.9 + broad.r * 7.0) * 2.4) * 0.5 + 0.5;
                    height = ripple * 0.012 * saturate(i.color.r * 4 - 0.6); rough = 1; // ripples on pale sand only
                    albedo *= lerp(0.7, 1.15, fine.r) * lerp(0.82, 1.1, grain.g);
                }
                else if (kind == 4) // asphalt: grit, crack network, tar seams
                {
                    half worn = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, plane * 0.021 + 0.6).r;
                    half crack = smoothstep(0.8, 0.97, SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, plane * 0.11 + (fine.r - 0.5) * 0.05).b) * smoothstep(0.42, 0.62, worn);
                    crack = max(crack, smoothstep(0.7, 0.95, fine.b) * smoothstep(0.62, 0.78, worn));
                    albedo *= lerp(0.7, 1.18, broad.r) * lerp(0.72, 1.2, grain.g);
                    // Runway paint, worn thin. World zero is the middle of the runway.
                    float across = abs(p.z);
                    half paint = across < 0.22 && frac(p.x / 9.0 + 0.27) < 0.55 ? 1 : 0;
                    paint = max(paint, abs(across - 6.2) < 0.11 ? 1 : 0);
                    paint = max(paint, abs(abs(p.x) - 74) < 3.2 && across < 5.6 && frac(across / 1.2) > 0.45 ? 1 : 0);
                    paint *= smoothstep(0.25, 0.62, fine.r * 0.6 + worn * 0.25 + grain.g * 0.3) * 0.8;
                    albedo = lerp(albedo, half3(0.36, 0.35, 0.31), paint);
                    albedo = lerp(albedo, half3(0.035, 0.04, 0.03), crack * 0.85);
                    rough = 0.7;
                }
                else if (kind == 5) // painted steel, flaking to rust
                {
                    half rust = smoothstep(0.56, 0.74, fine.r * 0.6 + broad.g * 0.25 + fine.a * 0.25);
                    albedo = lerp(albedo * lerp(0.8, 1.08, broad.r), half3(0.155, 0.075, 0.04) * lerp(0.6, 1.35, grain.g), rust);
                    rough = 0.15 + rust * 0.5;
                    metallic = 0.35 * (1 - rust); smoothness *= 1 - rust * 0.6;
                }
                else if (kind == 6) // planks along u
                {
                    float board = abs(frac(uv.y * 5.0) - 0.5) * 2;
                    half gap = smoothstep(0.9, 0.98, board);
                    half vein = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(uv.y * 1.6 + floor(uv.y * 5.0) * 0.37, uv.x * 0.12)).a;
                    albedo *= lerp(0.65, 1.15, vein) * (1 - gap * 0.8);
                    height = -gap * 0.03; rough = 0.35;
                }
                else if (kind == 7) // cloth and canvas
                {
                    albedo *= lerp(0.72, 1.1, fine.r) * lerp(0.9, 1.06, grain.g);
                    rough = 0.6;
                }
                else if (kind == 10) // it has a picture of its own
                {
                    albedo *= SAMPLE_TEXTURE2D(_SkinTex, sampler_SkinTex, uv).rgb; rough = 0.3;
                }
                else
                {
                    albedo *= lerp(0.8, 1.08, fine.r) * lerp(0.92, 1.05, grain.g);
                }

                float far = saturate(1 - distance(i.positionWS, _WorldSpaceCameraPos) / 110.0);
                n = Bump(n, i.positionWS * 0.5, height, far);
                half4 s1 = SAMPLE_TEXTURE2D(_SlopeTex, sampler_SlopeTex, plane * 0.31 + 0.37), s2 = SAMPLE_TEXTURE2D(_SlopeTex, sampler_SlopeTex, plane * 1.7);
                float2 slope = ((s1.rg - 0.5) * 1.1 + (s2.ba - 0.5) * 0.9) * rough * lerp(0.25, 1, far) * lerp(1, 0.3, _Carried);
                float3 lift = a.y > a.x && a.y > a.z ? float3(slope.x, 0, slope.y) : a.x > a.z ? float3(0, slope.y, slope.x) : float3(slope, 0);
                n = normalize(n - lift);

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
                // Roofed rooms get far less sky light. There is no baked lighting to say so.
                d.bakedGI = SampleSH(n) * lerp(0.3, 1.0, i.color.a);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                d.shadowMask = 1;

                SurfaceData s = (SurfaceData)0;
                s.albedo = saturate(albedo);
                s.metallic = metallic;
                s.smoothness = smoothness;
                s.occlusion = lerp(0.55, 1, i.color.a);
                s.alpha = 1;
                if (kind == 9) { s.emission = i.color.rgb * 6; }

                half4 c = UniversalFragmentPBR(d, s);
                c.rgb = MixHaze(c.rgb, i.positionWS);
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
            float4 Vert(float4 p : POSITION) : SV_POSITION { return InFront(TransformObjectToHClip(p.xyz)); }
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
                o.positionCS = InFront(TransformObjectToHClip(p.xyz));
                o.normalWS = TransformObjectToWorldNormal(n);
                return o;
            }
            half4 Frag(V i) : SV_Target { return half4(NormalizeNormalPerPixel(i.normalWS), 0); }
            ENDHLSL
        }
    }
}
