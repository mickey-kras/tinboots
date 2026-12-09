// Draws one terrain chunk from its cell texture.
// R: solid (0 or 1), filtered so edges come out smooth instead of blocky.
// G: material id. B: wear marks. A: remaining hit points.
// Colours are placeholders until the painted terrain art exists.
Shader "Tinboots/TerrainCells"
{
    Properties
    {
        _MainTex ("Cells", 2D) = "black" {}
        _InkColor ("Ink Colour", Color) = (0.14, 0.08, 0.05, 1)
        _InkWidth ("Ink Width (cells)", Float) = 0.8
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Tags { "LightMode" = "Universal2D" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _InkColor;
                float _InkWidth;
            CBUFFER_END

            float4 _CellTexSize; // xy: size in texels, zw: 1 / size

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 world : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(world);
                o.uv = input.uv;
                o.world = world.xy;
                return o;
            }

            float Hash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x),
                            lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), u.x), u.y);
            }

            float3 MaterialColour(int id, float2 w)
            {
                float n = ValueNoise(w * 3.0);
                float fine = ValueNoise(w * 11.0);
                if (id == 1) // Dirt: slanted strata with pebbles.
                {
                    float band = ValueNoise(float2(w.x * 0.35 + w.y * 1.1, w.y * 2.2));
                    float3 c = lerp(float3(0.50, 0.32, 0.18), float3(0.66, 0.45, 0.26), smoothstep(0.35, 0.65, band));
                    c = lerp(c, float3(0.80, 0.70, 0.52), step(0.93, fine) * 0.6);
                    return c * (0.9 + 0.2 * n);
                }
                if (id == 2) // Clay
                    return lerp(float3(0.58, 0.30, 0.20), float3(0.68, 0.40, 0.27), n);
                if (id == 3) // Rock: grey with cracks.
                {
                    float crack = smoothstep(0.03, 0.0, abs(ValueNoise(w * 2.5) - 0.5));
                    return lerp(float3(0.42, 0.41, 0.40), float3(0.55, 0.53, 0.50), n) * (1.0 - crack * 0.45);
                }
                if (id == 4) // Concrete: pale with pour seams every metre.
                {
                    float2 g = frac(w);
                    float seam = max(step(g.x, 0.03), step(g.y, 0.03));
                    return lerp(float3(0.72, 0.70, 0.64), float3(0.80, 0.78, 0.72), fine) * (1.0 - seam * 0.25);
                }
                return lerp(float3(0.14, 0.17, 0.24), float3(0.22, 0.26, 0.34), n); // Bedrock
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 texSize = _CellTexSize.xy;
                float4 cell = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);

                // Distance to the outline in screen pixels, from the filtered solid channel.
                float solid = cell.r;
                float gradient = max(length(float2(ddx(solid), ddy(solid))), 1e-5);
                float distPx = (solid - 0.5) / gradient;
                float alpha = saturate(distPx + 0.5);
                if (alpha <= 0.0)
                    discard;

                float cellsPerPx = max(length(ddx(input.uv * texSize)), 1e-5);
                float inkPx = _InkWidth / cellsPerPx * 0.5 + 0.75;
                float ink = 1.0 - saturate(distPx - inkPx);

                // Material: the hardest of the four texels around this point, so edges never read as air.
                float2 t = input.uv * texSize - 0.5;
                int2 b = (int2)floor(t);
                int id = 0;
                [unroll] for (int k = 0; k < 4; k++)
                {
                    int2 o = clamp(b + int2(k & 1, k >> 1), int2(0, 0), (int2)texSize - 1);
                    float4 p = LOAD_TEXTURE2D(_MainTex, o);
                    id = max(id, (int)round(p.g * 255.0));
                }

                float3 colour = MaterialColour(id, input.world);
                #if !defined(UNITY_COLORSPACE_GAMMA)
                colour = pow(colour, 2.2); // The palette above is authored in sRGB.
                #endif
                float speck = ValueNoise(input.world * 24.0);
                colour *= 1.0 - saturate(cell.b * (0.55 + 0.45 * speck));
                colour = lerp(colour, _InkColor.rgb, ink);
                return half4(colour, alpha);
            }
            ENDHLSL
        }
    }
}
