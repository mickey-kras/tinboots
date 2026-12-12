// Unlit ink blots for particles and lines: ragged-edged drops (blood, snow, muzzle flash) or,
// with _Shape = 1, a soft-edged stroke across a line renderer's width (bullet tracers).
Shader "Tinboots/InkParticle"
{
    Properties
    {
        _Color ("Color", Color) = (1, 1, 1, 1)
        _Shape ("Shape (0 drop, 1 stroke)", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Shape;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };

            float hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float vnoise(float2 p)
            {
                float2 i = floor(p), f = frac(p); float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash21(i), hash21(i + float2(1, 0)), u.x), lerp(hash21(i + float2(0, 1)), hash21(i + 1), u.x), u.y);
            }

            Varyings vert(Attributes v)
            {
                Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.color = v.color * _Color; o.uv = v.uv; return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half a;
                if (_Shape > 0.5)
                    a = 1.0 - smoothstep(0.55, 1.0, abs(i.uv.y * 2.0 - 1.0));
                else
                {
                    float2 d = i.uv * 2.0 - 1.0;
                    float r = length(d) + (vnoise(i.uv * 5.0 + i.color.a * 17.0) - 0.5) * 0.45;
                    a = 1.0 - smoothstep(0.7, 0.8, r);
                }
                return half4(i.color.rgb, a * i.color.a);
            }
            ENDHLSL
        }
    }
}
