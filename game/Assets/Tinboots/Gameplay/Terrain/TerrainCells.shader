// Draws one terrain chunk from its cell texture, in the game's comic style: flat cel colour
// with a warm lit rim on top surfaces, darker interiors shaded with halftone dots, and a bold
// ink outline. Dug-out space inside the ground shows a dark back wall with soft shadows
// where it meets solid ground.
// R: solid (softened, so edges are smooth). G: material id. B: wear marks. A: back wall.
// Colours are placeholders tuned to the character art until painted terrain art exists.
Shader "Tinboots/TerrainCells"
{
    Properties
    {
        _MainTex ("Cells", 2D) = "black" {}
        _InkColor ("Ink Colour", Color) = (0.08, 0.05, 0.04, 1)
        _InkPixels ("Ink Width (pixels)", Float) = 3
        _DotSpacing ("Halftone Spacing (m)", Float) = 0.075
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
            TEXTURE2D(_StainTex);
            SAMPLER(sampler_StainTex);
            float4 _TinbootsBlood; // Global: the player's chosen blood colour, alpha 0 for soot.

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _InkColor;
                float _InkPixels;
                float _DotSpacing;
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

            // Printed halftone: dots on a 45-degree grid that grow with the shade amount (0..1).
            float Halftone(float2 world, float shade)
            {
                float2 p = float2(world.x + world.y, world.y - world.x) * 0.7071 / _DotSpacing;
                float2 cell = frac(p) - 0.5;
                float radius = sqrt(saturate(shade)) * 0.55;
                float d = length(cell);
                float aa = fwidth(d);
                return 1.0 - smoothstep(radius - aa, radius + aa, d);
            }

            // Lit and shadow tones per material, picked to sit with the character palette.
            void Palette(int id, float2 w, out float3 lit, out float3 shadow)
            {
                float n = ValueNoise(w * 1.7);
                if (id == 1) // Dirt: warm orange-brown with slanted strata.
                {
                    float band = smoothstep(0.42, 0.58, ValueNoise(float2(w.x * 0.32 + w.y * 1.05, w.y * 1.9)));
                    lit = lerp(float3(0.78, 0.46, 0.24), float3(0.86, 0.56, 0.30), band);
                    shadow = lerp(float3(0.52, 0.28, 0.15), float3(0.58, 0.33, 0.18), band);
                }
                else if (id == 2) // Clay: brick red.
                {
                    lit = float3(0.80, 0.38, 0.24) * (0.95 + 0.1 * n);
                    shadow = float3(0.52, 0.22, 0.15);
                }
                else if (id == 3) // Rock: cool slate grey.
                {
                    lit = float3(0.62, 0.62, 0.64) * (0.92 + 0.12 * n);
                    shadow = float3(0.38, 0.39, 0.44);
                }
                else if (id == 4) // Concrete: pale with pour seams every metre.
                {
                    float2 g = frac(w);
                    float seam = max(step(g.x, 0.025), step(g.y, 0.025));
                    lit = float3(0.84, 0.82, 0.76) * (1.0 - seam * 0.35);
                    shadow = float3(0.60, 0.58, 0.54);
                }
                else // Bedrock: deep blue-grey.
                {
                    lit = float3(0.30, 0.34, 0.44) * (0.9 + 0.15 * n);
                    shadow = float3(0.16, 0.18, 0.26);
                }
            }

            float SolidAt(float2 uv) { return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).r; }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 texSize = _CellTexSize.xy;
                float2 texel = _CellTexSize.zw;
                float4 cell = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);

                // Distance to the outline in screen pixels, from the filtered solid channel.
                float solid = cell.r;
                float gradient = max(length(float2(ddx(solid), ddy(solid))), 1e-5);
                float distPx = (solid - 0.5) / gradient;
                float alpha = saturate(distPx + 0.5);
                float backAlpha = saturate((cell.a - 0.5) / max(length(float2(ddx(cell.a), ddy(cell.a))), 1e-5) + 0.5);
                if (alpha <= 0.0 && backAlpha <= 0.0)
                    discard;

                // How close solid ground is, from a ring of samples three cells out.
                float around = 0.0;
                [unroll] for (int k = 0; k < 8; k++)
                {
                    float a = k * 0.7854;
                    around += SolidAt(input.uv + float2(cos(a), sin(a)) * texel * 3.0);
                }
                around /= 8.0;

                // ----- Solid ground -----
                float2 t = input.uv * texSize - 0.5;
                int2 b = (int2)floor(t);
                int id = 0;
                [unroll] for (int j = 0; j < 4; j++)
                {
                    int2 o = clamp(b + int2(j & 1, j >> 1), int2(0, 0), (int2)texSize - 1);
                    id = max(id, (int)round(LOAD_TEXTURE2D(_MainTex, o).g * 255.0));
                }
                float3 lit, shadow;
                Palette(id, input.world, lit, shadow);

                // A lit crust along surfaces that face up, like lamplight catching the rim.
                float airAbove = 1.0 - min(SolidAt(input.uv + float2(0, texel.y * 2.0)), SolidAt(input.uv + float2(0, texel.y * 3.5)));
                float rim = smoothstep(0.35, 0.85, airAbove);
                // Deeper inside the ground reads darker; the interior gets halftone shading.
                float depth = smoothstep(0.75, 1.0, around);
                float3 ground = lerp(lit, shadow, depth * 0.85);
                ground = lerp(ground, shadow * 0.8, Halftone(input.world, depth * 0.55) * 0.6);
                ground = lerp(ground, lit * 1.08 + float3(0.04, 0.03, 0.01), rim * 0.6);

                // Pebbles and grit drawn as small inked flecks.
                float fleck = step(0.965, ValueNoise(input.world * 9.0));
                ground = lerp(ground, _InkColor.rgb, fleck * 0.55 * (id == 1 || id == 2 ? 1.0 : 0.4));

                // Blood stains: splats with ragged, ink-darkened edges in the chosen colour.
                float stain = SAMPLE_TEXTURE2D(_StainTex, sampler_StainTex, input.uv).r;
                float splat = smoothstep(0.08, 0.3, stain * (0.75 + 0.5 * ValueNoise(input.world * 18.0)));
                float3 blood = _TinbootsBlood.a > 0.5 ? _TinbootsBlood.rgb : float3(0.08, 0.07, 0.07);
                ground = lerp(ground, blood * (0.7 + 0.3 * saturate(1.0 - stain)), splat * 0.92);

                // Wear: scorch and chips darken the surface with speckle.
                float speck = ValueNoise(input.world * 24.0);
                ground *= 1.0 - saturate(cell.b * (0.55 + 0.45 * speck));

                float cellsPerPx = max(length(ddx(input.uv * texSize)), 1e-5);
                float inkPx = max(_InkPixels, 0.35 / cellsPerPx);
                float ink = 1.0 - saturate(distPx - inkPx);
                ground = lerp(ground, _InkColor.rgb, ink);

                // ----- Back wall behind dug space -----
                float shade = saturate(around * 1.6); // Shadow cast by nearby solid ground.
                float3 wall = lerp(float3(0.34, 0.20, 0.13), float3(0.22, 0.12, 0.08), ValueNoise(input.world * 0.9) * 0.5 + shade * 0.5);
                wall = lerp(wall, float3(0.12, 0.07, 0.05), Halftone(input.world + 0.03, 0.25 + shade * 0.5) * 0.7);

                float3 colour = lerp(wall, ground, alpha);
                #if !defined(UNITY_COLORSPACE_GAMMA)
                colour = pow(colour, 2.2); // The palette above is authored in sRGB.
                #endif
                return half4(colour, max(alpha, backAlpha));
            }
            ENDHLSL
        }
    }
}
