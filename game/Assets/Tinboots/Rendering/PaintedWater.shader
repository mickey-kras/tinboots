// Stylised painted water for the 3D quarry: no textures, two drifting noise layers give
// glints and foam streaks. Pools flow slowly along _Flow; waterfalls (_Fall = 1) stream down
// their V axis with white foam at the top and bottom lips.
Shader "Tinboots/PaintedWater"
{
    Properties
    {
        _Deep ("Deep Color", Color) = (0.55, 0.32, 0.08, 0.85)
        _Shallow ("Shallow Color", Color) = (0.98, 0.7, 0.25, 0.75)
        _Foam ("Foam Color", Color) = (1, 0.95, 0.82, 1)
        _Flow ("Flow (xy) speed", Vector) = (0.05, 0.12, 0, 0)
        _Scale ("Noise Scale", Float) = 1.6
        _Glint ("Glint Amount", Range(0, 1)) = 0.45
        _Fall ("Waterfall", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Deep, _Shallow, _Foam;
                float4 _Flow;
                float _Scale, _Glint, _Fall;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float fog : TEXCOORD1; };

            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), u.x), lerp(hash(i + float2(0, 1)), hash(i + 1), u.x), u.y);
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS; o.uv = v.uv;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float2 uv = i.uv * _Scale;
                // falls stretch the noise along the drop so it reads as streaks
                float2 stretch = lerp(float2(1, 1), float2(3.0, 0.35), _Fall);
                float a = noise(uv * stretch + _Flow.xy * t * 4.0);
                float b = noise(uv * stretch * 2.3 - _Flow.xy * t * 6.0 + 7.3);
                float n = a * 0.6 + b * 0.4;
                half3 col = lerp(_Deep.rgb, _Shallow.rgb, smoothstep(0.3, 0.8, n));
                float glint = smoothstep(0.78, 0.9, b) * _Glint;
                col = lerp(col, _Foam.rgb, glint);
                half alpha = lerp(_Deep.a, _Shallow.a, n);
                if (_Fall > 0.5)
                {
                    float lip = smoothstep(0.12, 0.0, i.uv.y) + smoothstep(0.85, 1.0, i.uv.y);
                    float streak = smoothstep(0.55, 0.85, a);
                    col = lerp(col, _Foam.rgb, saturate(streak * 0.6 + lip));
                    alpha = saturate(alpha + lip * 0.3);
                }
                col = MixFog(col, i.fog);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
