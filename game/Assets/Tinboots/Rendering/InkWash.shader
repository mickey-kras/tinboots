// Ink-and-wash look for the noir graphic-novel style test: grey washes and pen hatching on paper.
// Hatching is projected in world space so strokes stay pinned to surfaces when the camera moves;
// strokes and outlines "boil" (re-jitter) a few times a second like hand-redrawn frames.
// Colour comes from world-space ink maps (written by InkCanvas): G = colour wash that blooms in
// where violence happened and deepens with each layer, R = blood, B = blood freshness. Surfaces further back (by world z) fade to bare
// sketch lines on paper. _InkFill = 1 turns a surface into solid ink (characters).
Shader "Tinboots/InkWash"
{
    Properties
    {
        _WashColor ("Wash Color", Color) = (0.5, 0.66, 0.66, 1)
        _Tone ("Tone (1 = paper white)", Range(0, 1)) = 0.85
        _InkFill ("Solid Ink", Range(0, 1)) = 0
        _LineWidth ("Outline Width", Range(0, 0.01)) = 0.0022
        _HatchScale ("Hatch Lines per Metre", Float) = 9
        _UseMap ("Use Ink Map", Range(0, 1)) = 1
        _Blocks ("Stone Courses", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _WashColor;
            half _Tone, _InkFill, _LineWidth, _HatchScale, _UseMap, _Blocks;
        CBUFFER_END

        // globals, set by InkCanvas
        half4 _InkPaper, _InkColor, _InkBlood;
        float4 _InkMapRect, _InkFloorRect;
        float _InkFrontZ, _InkBackZ, _InkBoil;
        TEXTURE2D(_InkMap); SAMPLER(sampler_InkMap);
        TEXTURE2D(_InkFloorMap);

        float hash21(float2 p)
        {
            p = frac(p * float2(123.34, 456.21));
            p += dot(p, p + 45.32);
            return frac(p.x * p.y);
        }

        float vnoise(float2 p)
        {
            float2 i = floor(p), f = frac(p);
            float2 u = f * f * (3.0 - 2.0 * f);
            return lerp(lerp(hash21(i), hash21(i + float2(1, 0)), u.x),
                        lerp(hash21(i + float2(0, 1)), hash21(i + 1), u.x), u.y);
        }

        float LaneFade(float z) { return saturate((z - _InkFrontZ) / max(0.01, _InkBackZ - _InkFrontZ)); }
        float BoilStep() { return floor(_Time.y * _InkBoil); }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS; o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            // parallel pen strokes; amount 0..1 thickens them, 0 = none
            half Lines(float x, half amount)
            {
                float t = frac(x);
                float d = min(t, 1.0 - t);
                float aa = fwidth(x);
                float width = amount * 0.24;
                return (1.0 - smoothstep(width, width + aa, d)) * step(0.001, amount);
            }

            // up to three crossing layers of wobbly, broken pen strokes; angle varies per object
            half Hatch(float2 uv, half dark, float angle)
            {
                float s, c; sincos(angle, s, c);
                float2 p = mul(float2x2(c, -s, s, c), uv) * _HatchScale;
                float wob = vnoise(p * 0.08) * 1.4 + vnoise(p * 0.5) * 0.25;
                float gaps = smoothstep(0.18, 0.32, vnoise(p * float2(0.35, 2.5) + 5.3));
                half h = Lines(p.x + p.y * 0.35 + wob, saturate((dark - 0.3) * 2.4)) * gaps;
                h = max(h, Lines(p.x * 0.35 - p.y + wob * 1.3, saturate((dark - 0.5) * 2.4)) * gaps);
                h = max(h, Lines(p.x * 0.8 + p.y * 0.8 + wob * 0.7 + 0.5, saturate((dark - 0.68) * 2.6)));
                return h;
            }

            // drawn stone courses: thin broken horizontal lines with staggered joints
            half Courses(float2 uv)
            {
                float row = uv.y / 0.6 + vnoise(uv * 1.7) * 0.05;
                float dr = 0.5 - abs(frac(row) - 0.5);                  // distance to the course line, in rows
                half hz = 1.0 - smoothstep(0.02, 0.02 + fwidth(row) * 1.5, dr);
                float col = uv.x / 1.3 + floor(row) * 0.5;
                float dc = 0.5 - abs(frac(col) - 0.5);
                half vt = (1.0 - smoothstep(0.012, 0.012 + fwidth(col) * 1.5, dc)) * step(0.35, hash21(floor(float2(col, row))));
                half gaps = smoothstep(0.3, 0.5, vnoise(uv * float2(1.5, 5.0) + 11.0));
                return max(hz, vt) * gaps;
            }

            half4 SampleMaps(float3 pw, float3 n)
            {
                float2 wuv = (pw.xy - _InkMapRect.xy) / _InkMapRect.zw;
                float2 fuv = (pw.xz - _InkFloorRect.xy) / _InkFloorRect.zw;
                half4 mw = SAMPLE_TEXTURE2D(_InkMap, sampler_InkMap, wuv);
                half4 mf = SAMPLE_TEXTURE2D(_InkFloorMap, sampler_InkMap, fuv);
                mw *= (half)all(saturate(wuv) == wuv); mf *= (half)all(saturate(fuv) == fuv);   // nothing outside the maps
                return lerp(mw, mf, smoothstep(0.5, 0.8, abs(n.y)));
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float3 pw = i.positionWS;
                Light light = GetMainLight(TransformWorldToShadowCoord(pw));
                half ndl = dot(n, light.direction);
                half lit = smoothstep(-0.05, 0.35, ndl) * light.shadowAttenuation;
                half value = _Tone * lerp(0.28, 1.0, lit);
                half dark = 1.0 - value;
                float f = LaneFade(pw.z);

                // world-pinned hatching, projected along the dominant axis; jittered on each boil step
                float b = BoilStep();
                float2 jit = float2(hash21(float2(b, 1.3)), hash21(float2(b, 7.1))) * 0.5;
                float3 w = pow(abs(n), 4); w /= (w.x + w.y + w.z);
                float3 objPos = float3(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m13, UNITY_MATRIX_M._m23);
                float angle = 0.785 + (hash21(objPos.xz * 0.37 + objPos.y) - 0.5) * 0.9;
                half h = w.z * Hatch(pw.xy + jit, dark, angle) + w.y * Hatch(pw.xz + jit, dark, angle + 0.6)
                       + w.x * Hatch(pw.zy + jit, dark, angle - 0.4);

                half3 paper = _InkPaper.rgb;
                half3 fill = paper * lerp(1.0, 0.5, dark * dark);

                // colour wash and blood from the ink maps, with ragged watercolour edges
                half4 m = SampleMaps(pw, n) * _UseMap;
                float grain = vnoise(pw.xy * 2.5 + pw.z);
                half wash = smoothstep(0.12, 0.4, m.g + (grain - 0.5) * 0.4) * (1.0 - f);
                half depth = saturate((m.g - 0.45) / 0.5);              // more layers: richer, darker colour
                half3 pale = lerp(1.0, _WashColor.rgb * 1.25, 0.7);
                half3 rich = pow(_WashColor.rgb, 1.6) * 1.05;
                half3 tint = lerp(1.0, lerp(pale, rich, depth), wash);
                tint *= 1.0 - wash * (1.0 - wash) * 0.5;               // watercolour dries darker at its edge
                fill *= tint;

                fill = lerp(fill, paper, f * 0.85);                     // background dissolves to paper
                half courses = _Blocks * (w.z * Courses(pw.xy) + w.x * Courses(pw.zy)) * 0.55;
                half3 col = lerp(fill, _InkColor.rgb, max(h, courses) * lerp(0.9, 0.3, f));
                half pool = smoothstep(0.8, 0.92, dark) * (1.0 - f);    // deepest shadows go solid ink
                col = lerp(col, _InkColor.rgb * tint, pool);

                half3 inkBody = _InkColor.rgb * (1.0 + lit * 1.4);       // solid ink figures, slightly lifted in light
                col = lerp(col, inkBody, _InkFill);

                float bn = vnoise((abs(n.y) > 0.6 ? pw.xz : pw.xy) * 9.0) - 0.5;
                half bl = m.r + bn * 0.35;
                half blood = smoothstep(0.4, 0.48, bl) * (1.0 - _InkFill);
                half rim = blood * (1.0 - smoothstep(0.48, 0.6, bl));    // darker pooled edge
                // fresh red dries to maroon, then brown; deep pools are darker in the middle
                half fresh = m.b;
                half3 maroon = half3(0.16, 0.004, 0.006), brown = half3(0.075, 0.03, 0.012);
                half3 bc = fresh > 0.5 ? lerp(maroon, _InkBlood.rgb, (fresh - 0.5) * 2.0) : lerp(brown, maroon, fresh * 2.0);
                bc *= lerp(1.0, 0.7, smoothstep(0.75, 1.0, m.r));
                col = lerp(col, lerp(bc, bc * 0.5, rim), blood);

                // paper grain stays on the screen, like the sheet itself
                float2 sp = i.positionCS.xy;
                col *= 0.95 + 0.07 * (vnoise(sp * 0.35) * 0.6 + vnoise(sp * 1.7) * 0.4);
                return half4(col, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float z : TEXCOORD0; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
                float3 nWS = TransformObjectToWorldNormal(v.normalOS);
                float dist = length(GetCameraPositionWS() - posWS);
                float boil = 0.7 + 0.6 * hash21(v.positionOS.xy * 13.1 + v.positionOS.z + BoilStep());
                posWS += nWS * _LineWidth * dist * boil;
                o.positionCS = TransformWorldToHClip(posWS);
                o.z = posWS.z;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                return half4(lerp(_InkColor.rgb, _InkPaper.rgb, LaneFade(i.z) * 0.55), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            float3 _LightDirection;
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            float4 vert(Attributes v) : SV_POSITION
            {
                float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
                float3 nWS = TransformObjectToWorldNormal(v.normalOS);
                float4 cs = TransformWorldToHClip(ApplyShadowBias(posWS, nWS, _LightDirection));
                #if UNITY_REVERSED_Z
                    cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return cs;
            }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }
            half frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            Varyings vert(Attributes v)
            {
                Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS); return o;
            }
            half4 frag(Varyings i) : SV_Target { return half4(normalize(i.normalWS), 0); }
            ENDHLSL
        }
    }
}
