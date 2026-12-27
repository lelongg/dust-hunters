Shader "DustHunters/Floor"
{
    Properties
    {
        [NoScaleOffset] _Grid ("Coverage", 2D) = "black" {}
        _GridSize ("Grid size", Vector) = (1, 1, 1, 1)
        _Inspection ("Inspection", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-20" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_instancing
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Grid);
            SAMPLER(sampler_Grid);

            CBUFFER_START(UnityPerMaterial)
                float4 _GridSize;
                float _Inspection;
            CBUFFER_END

            struct Attributes
            {
                float3 position : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.position = TransformObjectToHClip(input.position);
                output.uv = input.uv;
                return output;
            }

            float Noise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float4 corners = float4(dot(cell, float2(127.1, 311.7)), dot(cell + float2(1, 0), float2(127.1, 311.7)),
                    dot(cell + float2(0, 1), float2(127.1, 311.7)), dot(cell + 1.0, float2(127.1, 311.7)));
                corners = frac(sin(corners) * 43758.5453);
                return lerp(lerp(corners.x, corners.y, f.x), lerp(corners.z, corners.w, f.x), f.y);
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half4 cell = (half4)SAMPLE_TEXTURE2D(_Grid, sampler_Grid, input.uv);
                float2 position = input.uv * _GridSize.xy;
                half grain = (half)(Noise(position * 0.9) * 0.6 + Noise(position * 3.7) * 0.4);
                half accessible = smoothstep(0.3h, 0.7h, cell.b);
                half cleaned = smoothstep(0.35h, 0.65h, cell.g + (grain - 0.5h) * 0.25h);

                half dustAlpha = (0.16h + 0.34h * cell.r) * (0.45h + 0.9h * grain);
                half3 dustColor = lerp(half3(0.40h, 0.35h, 0.47h), half3(0.62h, 0.54h, 0.60h), grain);
                half pulse = (half)(0.75 + 0.25 * sin(_Time.y * 3.0));
                dustColor = lerp(dustColor, half3(1.0h, 0.62h, 0.16h), (half)_Inspection);
                dustAlpha = lerp(dustAlpha, 0.55h * pulse, (half)_Inspection);

                half edge = saturate(1.0h - abs(cleaned - 0.5h) * 2.0h);
                half3 cleanColor = half3(0.36h, 0.95h, 0.42h);
                half cleanAlpha = 0.07h + edge * 0.30h;

                half alpha = lerp(dustAlpha, cleanAlpha, cleaned) * accessible;
                half3 color = lerp(dustColor, cleanColor, cleaned) * alpha;
                half glow = cell.a * accessible;
                color += half3(0.10h, 0.72h, 0.60h) * glow * (0.35h + 0.35h * grain);
                return half4(color, saturate(alpha + glow * 0.12h));
            }
            ENDHLSL
        }
    }
}
