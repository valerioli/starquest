Shader "StarQuest/Earth"
{
    // Earth seen from orbit, lit by the scene's main light (the sun): NASA day surface with a soft terminator and a
    // warm dusk band, city lights only on the night side, sun glint restricted to the oceans, and a blue
    // scattering rim on the lit limb. Set _Mode to 1 for the cloud shell (alpha from the cloud map, lit the same way).
    Properties
    {
        _DayMap ("Day surface", 2D) = "white" {}
        _NightMap ("City lights", 2D) = "black" {}
        _WaterMask ("Water mask (alpha = land)", 2D) = "black" {}
        _CloudMap ("Clouds", 2D) = "black" {}
        _NightStrength ("City light strength", Float) = 2.2
        _Glint ("Ocean glint", Float) = 1.4
        _Rim ("Rim colour", Color) = (0.35, 0.62, 1.0, 1)
        _Exposure ("Day exposure", Float) = 1.25
        [Toggle] _Mode ("Cloud shell", Float) = 0
        [HideInInspector] _SrcBlend ("Src", Float) = 1
        [HideInInspector] _DstBlend ("Dst", Float) = 0
        [HideInInspector] _ZWrite ("ZWrite", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_DayMap); SAMPLER(sampler_DayMap);
            TEXTURE2D(_NightMap); SAMPLER(sampler_NightMap);
            TEXTURE2D(_WaterMask); SAMPLER(sampler_WaterMask);
            TEXTURE2D(_CloudMap); SAMPLER(sampler_CloudMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _DayMap_ST;
                half _NightStrength, _Glint, _Exposure, _Mode, _SrcBlend, _DstBlend, _ZWrite;
                half4 _Rim;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 viewWS : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv = input.uv;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.viewWS = GetWorldSpaceViewDir(positionWS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 n = normalize(input.normalWS), v = normalize(input.viewWS);
                Light sun = GetMainLight();
                float3 l = sun.direction;
                float ndl = dot(n, l);
                float lit = saturate(ndl * 1.15 + .08);
                float dusk = saturate(1 - abs(ndl) * 4.0);                 // band along the terminator
                half3 sunColour = sun.color;
                if (_Mode > .5)
                {
                    half cloud = SAMPLE_TEXTURE2D(_CloudMap, sampler_CloudMap, input.uv).r;
                    half3 tint = lerp(half3(1, .62, .4), half3(1, 1, 1), saturate(ndl * 3));
                    half3 colour = tint * (lit * 1.05 + .015) * sunColour;
                    return half4(colour, cloud * saturate(lit * 1.4 + .25) * .92);
                }
                half3 day = SAMPLE_TEXTURE2D(_DayMap, sampler_DayMap, input.uv).rgb * _Exposure;
                half land = SAMPLE_TEXTURE2D(_WaterMask, sampler_WaterMask, input.uv).a;
                half water = 1 - land;
                // City lights: the NASA night map tints land blue; keep only the warm, bright lights.
                half3 night = SAMPLE_TEXTURE2D(_NightMap, sampler_NightMap, input.uv).rgb;
                half lights = pow(saturate((night.r + night.g * .6 - night.b * .9) * 1.8 - .05), 1.6);
                half3 cities = half3(1, .72, .38) * lights * _NightStrength * saturate(-ndl * 2.5 + .3);
                half3 colour = day * lit * sunColour + day * dusk * half3(.35, .12, .04) * .6;
                // Sun glint on water.
                float3 h = normalize(l + v);
                colour += sunColour * pow(saturate(dot(n, h)), 220) * water * _Glint * saturate(ndl * 4);
                // Scattering rim on the lit limb, fading round the night side.
                float rim = pow(1 - saturate(dot(n, v)), 3.0);
                colour += _Rim.rgb * rim * saturate(ndl * 1.5 + .2) * .7;
                colour += cities;
                return half4(colour, 1);
            }
            ENDHLSL
        }
    }
}
