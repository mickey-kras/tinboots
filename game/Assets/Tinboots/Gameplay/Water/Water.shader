// Water drawn from the cell grid: a smooth translucent body with an inked, rippling surface
// line. Blood in the water (second channel) tints it toward the player's chosen blood colour.
Shader "Tinboots/Water"
{
    Properties
    {
        _Shallow ("Shallow", Color) = (0.30, 0.66, 0.72, 0.62)
        _Deep ("Deep", Color) = (0.10, 0.30, 0.42, 0.78)
        _Foam ("Foam", Color) = (0.86, 0.96, 0.94, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off
        Cull Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Tags { "LightMode" = "Universal2D" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_WaterTex);
            SAMPLER(sampler_WaterTex);
            float4 _TinbootsBlood; // Global: the player's blood colour, alpha 0 for soot.

            CBUFFER_START(UnityPerMaterial)
                float4 _Shallow, _Deep, _Foam;
                float4 _TexelSize; // xy: one cell in uv, zw: cells across.
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float2 world : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(world);
                o.uv = input.uv;
                o.world = world.xy;
                return o;
            }

            float2 Sample(float2 uv)
            {
                return SAMPLE_TEXTURE2D(_WaterTex, sampler_WaterTex, uv).rg;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // The surface ripples: sample slightly up and down as the waves pass.
                float wave = sin(input.world.x * 5.0 + _Time.y * 2.2) * 0.35 + sin(input.world.x * 12.0 - _Time.y * 3.1) * 0.15;
                float2 uv = input.uv + float2(0.0, wave * _TexelSize.y * 0.45);

                float2 here = Sample(uv);
                float body = smoothstep(0.30, 0.46, here.x);
                if (body <= 0.001)
                    discard;

                // The row above decides whether this is the surface.
                float above = smoothstep(0.30, 0.46, Sample(uv + float2(0.0, _TexelSize.y * 1.2)).x);
                float surface = body * (1.0 - above);
                float edge = body * (1.0 - smoothstep(0.30, 0.46, Sample(uv + float2(0.0, _TexelSize.y * 3.0)).x));

                float4 colour = lerp(_Shallow, _Deep, saturate((1.0 - edge) * 0.8));
                colour.a *= body;

                // Blood or soot in the water.
                float tint = saturate(here.y * 1.1);
                float3 stain = _TinbootsBlood.a > 0.5 ? _TinbootsBlood.rgb : float3(0.05, 0.05, 0.06);
                colour.rgb = lerp(colour.rgb, stain, tint * 0.85);
                colour.a = max(colour.a, tint * 0.8 * body);

                // Light bands and halftone dots, like the cel-shaded terrain.
                float dots = 1.0 - smoothstep(0.18, 0.26, length(frac(input.world * 4.0) - 0.5));
                colour.rgb += dots * 0.05 * edge;
                colour.rgb = lerp(colour.rgb, _Foam.rgb, surface * 0.55);
                colour.a = max(colour.a, surface * 0.9);
                return colour;
            }
            ENDHLSL
        }
    }
}
