Shader "StarQuest/Scale Transition"
{
    Properties
    {
        _Travel ("Travel", Range(0, 1)) = 0
        _Energy ("Energy", Range(0, 1)) = 0
        _Direction ("Direction", Float) = 1
        _Reduced ("Reduced motion", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Overlay" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZTest Always
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Travel, _Energy, _Direction, _Reduced;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = float4(input.uv * 2 - 1, UNITY_NEAR_CLIP_VALUE, 1);
                output.uv = input.uv;
                return output;
            }

            float Hash(float value)
            {
                return frac(sin(value * 117.13 + 43.7) * 4571.31);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 offsetFromCenter = (input.uv - 0.5) * 2;
                offsetFromCenter.x *= lerp(_ScreenParams.x / _ScreenParams.y, 1, _Reduced);
                float radius = length(offsetFromCenter);
                float angle = atan2(offsetFromCenter.y, offsetFromCenter.x + 0.00001) * 0.15915494 + 0.5;
                float sector = angle * 76;
                float seed = Hash(floor(sector));
                float offset = frac(sector) - lerp(0.22, 0.78, seed);
                float ray = 1 - smoothstep(0.025, lerp(0.10, 0.24, seed), abs(offset));
                float run = frac(radius * lerp(0.85, 1.65, seed) - _Travel * _Direction * 1.75 + seed * 6);
                float dash = smoothstep(0.18, 0.42, run) * (1 - smoothstep(0.53, 0.89, run));
                float streak = ray * dash * smoothstep(0.30, 1.02, radius) * lerp(0.32, 1, seed) * (1 - _Reduced);
                float veil = smoothstep(0.42, 1.38, radius) * lerp(0.36, 0.60, _Reduced);
                float centerFade = 1 - smoothstep(0.12, 0.43, abs(_Travel - 0.5));
                float alpha = saturate(_Energy * (veil + streak * 0.82) + _Reduced * centerFade * 0.47);
                half3 ink = lerp(half3(0.055, 0.12, 0.17), half3(0.20, 0.32, 0.35), _Travel);
                half3 gold = lerp(half3(0.50, 0.86, 0.86), half3(1, 0.73, 0.36), saturate(0.85 - offsetFromCenter.y * 0.36));
                return half4(lerp(ink, gold, saturate(streak * 1.8)), alpha);
            }
            ENDHLSL
        }
    }
}
