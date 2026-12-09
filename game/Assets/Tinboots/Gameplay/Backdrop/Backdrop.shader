// Placeholder cave depths behind the arena, after the gameplay sketches: misty blue-teal
// distance with two layers of rock pillars that drift with parallax, inked edges and
// halftone haze. Replaced by painted parallax layers once that art exists.
Shader "Tinboots/Backdrop"
{
    Properties
    {
        _Top ("Top", Color) = (0.16, 0.27, 0.36, 1)
        _Middle ("Middle", Color) = (0.42, 0.62, 0.66, 1)
        _Bottom ("Bottom", Color) = (0.14, 0.17, 0.22, 1)
        _FarRock ("Far Rock", Color) = (0.30, 0.45, 0.50, 1)
        _NearRock ("Near Rock", Color) = (0.20, 0.30, 0.35, 1)
        _Ink ("Ink", Color) = (0.06, 0.08, 0.10, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Background" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off
        Cull Off

        Pass
        {
            Tags { "LightMode" = "Universal2D" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Top, _Middle, _Bottom, _FarRock, _NearRock, _Ink;
            CBUFFER_END

            float4 _ArenaBounds; // x: bottom y, y: top y of the playable map

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 world : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(world);
                o.world = world.xy;
                return o;
            }

            float Hash(float x) { return frac(sin(x * 127.1) * 43758.5453); }

            float Noise(float x)
            {
                float i = floor(x);
                float f = frac(x);
                return lerp(Hash(i), Hash(i + 1.0), f * f * (3.0 - 2.0 * f));
            }

            // Columns of rock hanging down and rising up, as a 0..1 coverage at height y.
            float Pillars(float x, float y, float seed, float scale)
            {
                float u = x / scale + seed;
                float column = Noise(u) * 0.6 + Noise(u * 2.7) * 0.3 + Noise(u * 7.3) * 0.1;
                float fromTop = 1.0 - smoothstep(0.0, 1.0, (y - (1.0 - column * 1.1)) * -6.0);
                float fromBottom = smoothstep(0.0, 1.0, (column * 0.9 - y) * 6.0);
                return saturate(max(1.0 - fromTop, fromBottom));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 cam = _WorldSpaceCameraPos;
                float height = max(_ArenaBounds.y - _ArenaBounds.x, 1.0);
                float y = saturate((input.world.y - _ArenaBounds.x) / height);

                float3 colour = y > 0.5 ? lerp(_Middle.rgb, _Top.rgb, (y - 0.5) * 2.0)
                                        : lerp(_Bottom.rgb, _Middle.rgb, y * 2.0);

                // Far pillars drift slowly, near ones faster, for depth.
                float farX = input.world.x - cam.x * 0.8;
                float nearX = input.world.x - cam.x * 0.55;
                float far = Pillars(farX, y, 3.1, 9.0);
                float nearCover = Pillars(nearX, y, 11.7, 14.0);
                float edge = fwidth(far) * 2.0 + fwidth(nearCover) * 2.0;

                colour = lerp(colour, _FarRock.rgb, step(0.5, far) * 0.85);
                colour = lerp(colour, _NearRock.rgb, step(0.5, nearCover));
                float ink = (1.0 - smoothstep(0.0, edge + 1e-4, abs(far - 0.5))) * 0.4
                          + (1.0 - smoothstep(0.0, edge + 1e-4, abs(nearCover - 0.5)));
                colour = lerp(colour, _Ink.rgb, saturate(ink));

                // Halftone haze, thicker toward the misty middle.
                float2 p = float2(input.world.x - cam.x * 0.7 + input.world.y, input.world.y - input.world.x) * 0.7071 / 0.22;
                float dots = 1.0 - smoothstep(0.18, 0.22, length(frac(p) - 0.5));
                colour = lerp(colour, colour * 1.25 + 0.03, dots * (1.0 - abs(y - 0.5) * 2.0) * 0.25);

                return half4(colour, 1.0); // Colour properties already arrive in linear space.
            }
            ENDHLSL
        }
    }
}
