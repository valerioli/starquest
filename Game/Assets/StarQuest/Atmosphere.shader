Shader "StarQuest/Atmosphere"
{
    // A thin additive limb glow for the Earth seen from orbit: bright at the edge, clear over the disc.
    Properties
    {
        _Color ("Glow colour", Color) = (0.36, 0.66, 1.0, 1)
        _Power ("Edge falloff", Range(0.5, 8)) = 3.2
        _Strength ("Strength", Range(0, 4)) = 1.6
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend One One
        ZWrite Off
        Cull Back

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Power, _Strength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 viewWS : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.viewWS = GetWorldSpaceViewDir(positionWS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float facing = saturate(dot(normalize(input.normalWS), normalize(input.viewWS)));
                half rim = pow(1 - facing, _Power) * _Strength;
                float day = dot(normalize(input.normalWS), GetMainLight().direction);
                half lit = saturate(day * 1.6 + .45);
                half3 dusk = lerp(half3(1, .45, .2), _Color.rgb, saturate(day * 3 + .4));
                return half4(dusk * rim * (lit * .95 + .05), 1);
            }
            ENDHLSL
        }
    }
}
