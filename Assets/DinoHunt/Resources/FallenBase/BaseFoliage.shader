// Grass and jungle: solid blades, and leaves cut out by a formula (no textures), moved by the wind in the
// vertex shader. Vertex colour alpha says how far a point may swing; uv.x is its own rhythm.
Shader "DinoHunt/BaseFoliage"
{
    Properties
    {
        [NoScaleOffset] _NoiseTex ("Noise", 2D) = "gray" {}
        _FadeStart ("Shrinks away from (units)", Float) = 100000
        _FadeEnd ("Gone at (units)", Float) = 100001
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+10" "RenderPipeline" = "UniversalPipeline" }
        Cull Off

        HLSLINCLUDE
        #include "BaseCommon.hlsl"
        TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);
        CBUFFER_START(UnityPerMaterial)
            float _FadeStart, _FadeEnd;
        CBUFFER_END

        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; float2 uv : TEXCOORD0; float2 card : TEXCOORD1; };

        // Cut leaves out of a card: x runs -1..1 across it, y 0..1 along the twig. y below 0 = a solid shape.
        // Returns a shade for the leaf, so neighbours differ. Worked out, not sampled: no texture to make or load.
        half CutLeaves(float2 card, float width)
        {
            if (card.y < -0.01) return 1;
            float x = abs(card.x), rows = 7;
            float y = card.y * rows - x * 1.5 + (card.x > 0 ? 0.5 : 0);
            float row = floor(y);
            float reach = sin(saturate((row + 1.2) / (rows + 0.6)) * 3.1416) * 0.75 + 0.25;
            float t = x / reach;
            float leaf = 0.95 * sqrt(saturate(t)) * saturate(1 - t) * 1.25 - abs(frac(y) - 0.5);
            leaf = min(leaf, min(row + 0.5, rows - row));
            leaf = max(leaf, (0.03 - x) * 4);
            // Far off a leaf is smaller than a pixel: close up the gaps instead of letting them glitter.
            leaf = lerp(leaf, (reach * 0.7 - x) * 0.5, saturate(width * 1.6 - 0.5));
            clip(leaf);
            return 0.72 + 0.5 * frac(sin(row * 12.99 + (card.x > 0 ? 4.1 : 0)) * 43.7) + 0.25 * t;
        }

        float3 Sway(Attributes v)
        {
            float3 p = TransformObjectToWorld(v.positionOS.xyz);
            float swing = v.color.a * v.color.a;
            float gust = SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, p.xz * 0.006 - float2(0.02, 0.05) * _Time.y, 0).r;
            float beat = sin(_Time.y * 2.3 + v.uv.x * 6.28 + p.x * 0.15) * 0.35 + sin(_Time.y * 5.1 + v.uv.x * 19) * 0.12;
            float2 push = float2(-0.25, -1) * (gust * 1.5 + beat * (0.4 + gust)); // the wind comes off the sea
            p.xz += push * swing;
            p.y -= dot(push, push) * swing * 0.22;
            return p;
        }

        // uv.y is the height of the point above its root, so a tuft can sink into the ground when far.
        // Not for shadows: while they are drawn the camera position is the light's, not the player's.
        float3 SwayAndSink(Attributes v)
        {
            float3 p = Sway(v);
            p.y -= v.uv.y * smoothstep(_FadeStart, _FadeEnd, distance(p.xz, _WorldSpaceCameraPos.xz));
            return p;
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
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct V { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; half4 color : COLOR; float2 card : TEXCOORD2; };
            V Vert(Attributes v)
            {
                V o;
                o.card = v.card;
                o.positionWS = SwayAndSink(v);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                return o;
            }
            half4 Frag(V i) : SV_Target
            {
                half leaf = CutLeaves(i.card, fwidth(i.card.y) * 7);
                half3 n = normalize(i.normalWS);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float3 toEye = normalize(_WorldSpaceCameraPos - i.positionWS);
                half wrap = saturate(abs(dot(n, sun.direction)) * 0.6 + 0.25);
                half through = pow(saturate(dot(-toEye, sun.direction)), 4) * 1.4; // lit from behind
                half3 c = i.color.rgb * leaf * (SampleSH(half3(n.x, 0.8, n.z)) + sun.color * sun.shadowAttenuation * (wrap * 0.75 + through) * 0.6);
                return half4(MixHaze(c, i.positionWS), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            struct C { float4 positionCS : SV_POSITION; float2 card : TEXCOORD0; };
            C Vert(Attributes v) { C o; o.positionCS = TransformWorldToHClip(Sway(v)); o.card = v.card; return o; }
            half4 Frag(C i) : SV_Target { CutLeaves(i.card, fwidth(i.card.y) * 7); return 0; }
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
            struct C { float4 positionCS : SV_POSITION; float2 card : TEXCOORD0; };
            C Vert(Attributes v) { C o; o.positionCS = TransformWorldToHClip(SwayAndSink(v)); o.card = v.card; return o; }
            half Frag(C i) : SV_Target { CutLeaves(i.card, fwidth(i.card.y) * 7); return i.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            struct C { float4 positionCS : SV_POSITION; float2 card : TEXCOORD0; };
            C Vert(Attributes v) { C o; o.positionCS = TransformWorldToHClip(SwayAndSink(v)); o.card = v.card; return o; }
            half4 Frag(C i) : SV_Target { CutLeaves(i.card, fwidth(i.card.y) * 7); return half4(0, 1, 0, 0); } // up, so blades do not darken each other
            ENDHLSL
        }
    }
}
