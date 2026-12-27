Shader "DustHunters/Creature"
{
    Properties
    {
        _Tint ("Tint", Vector) = (1, 1, 1, 1)
        _Animation ("Phase, flash, unused, speed", Vector) = (0, 0, 0, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_instancing
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Tint)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Animation)
            UNITY_INSTANCING_BUFFER_END(Props)

            struct Attributes
            {
                float3 position : POSITION;
                float3 normal : NORMAL;
                float4 color : COLOR;
                float2 motion : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                half4 color : COLOR;
                half3 normal : TEXCOORD0;
                half3 view : TEXCOORD1;
                half flash : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float4 animation = UNITY_ACCESS_INSTANCED_PROP(Props, _Animation);
                float4 tint = UNITY_ACCESS_INSTANCED_PROP(Props, _Tint);
                float wave = _Time.y * (1.6 + animation.w) + input.motion.y + animation.x;
                float3 local = input.position + float3(sin(wave), 0.35 * sin(wave * 1.3), cos(wave * 0.8)) * input.motion.x;
                float3 world = TransformObjectToWorld(local);
                output.position = TransformWorldToHClip(world);
                output.normal = (half3)TransformObjectToWorldNormal(input.normal);
                output.view = (half3)GetWorldSpaceNormalizeViewDir(world);
                output.color = (half4)(input.color * float4(tint.rgb, 1));
                output.flash = (half)animation.y;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half3 normal = normalize(input.normal);
                half3 view = normalize(input.view);
                half sky = normal.y * 0.5h + 0.5h;
                half key = saturate(dot(normal, normalize(half3(0.35h, 0.8h, -0.45h))));
                half rim = pow(1.0h - saturate(dot(normal, view)), 3.0h);
                half3 lit = input.color.rgb * (lerp(half3(0.34h, 0.32h, 0.38h), half3(0.86h, 0.88h, 0.9h), sky) + key * 0.38h);
                half3 color = lerp(lit, input.color.rgb * 1.25h, input.color.a) + rim * half3(0.10h, 0.26h, 0.25h);
                color = lerp(color, half3(0.75h, 1.0h, 0.95h), input.flash * 0.6h);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }
    }
}
