Shader "StarQuest/Glow"
{
    // Soft unlit sprite for light shafts, dust, smoke and sparkles. Additive by default; set _SrcBlend/_DstBlend
    // to SrcAlpha/OneMinusSrcAlpha for smoke. Fades out near the camera so a shaft never fills the view.
    Properties
    {
        _MainTex ("Shape", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _Strength ("Strength", Range(0, 8)) = 1
        _NearFade ("Near fade distance", Float) = 0
        _EdgeFade ("Fade at grazing angles", Range(0, 1)) = 0
        [HideInInspector] _SrcBlend ("Src", Float) = 1
        [HideInInspector] _DstBlend ("Dst", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend [_SrcBlend] [_DstBlend]
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                half _Strength, _NearFade, _EdgeFade, _SrcBlend, _DstBlend;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                half fade : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                output.color = input.color;
                float3 toView = GetWorldSpaceViewDir(positionWS);
                half near = _NearFade > 0 ? saturate(length(toView) / _NearFade - .35) : 1;
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                half facing = abs(dot(normalize(normalWS), normalize(toView)));
                output.fade = near * lerp(1, saturate(facing * 1.6), _EdgeFade);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half4 shape = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                half4 tint = _Color * input.color;
                half alpha = shape.a * tint.a * input.fade;
                // Additive output premultiplies; alpha blending keeps colour and uses alpha.
                bool additive = _DstBlend > .5 && _SrcBlend > .5 && _DstBlend < 1.5;
                return additive ? half4(shape.rgb * tint.rgb * alpha * _Strength, 1)
                                : half4(shape.rgb * tint.rgb * _Strength, alpha);
            }
            ENDHLSL
        }
    }
}
