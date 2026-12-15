Shader "StarQuest/Desktop hand skin"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct Varyings { float4 clip:SV_POSITION; half3 normal:TEXCOORD0; };
            Varyings Vert(float4 position:POSITION,float3 normal:NORMAL)
            {
                Varyings o;
                o.clip=TransformObjectToHClip(position.xyz);
                o.normal=TransformObjectToWorldNormal(normal);
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                half3 n=normalize(i.normal);
                Light sun=GetMainLight();
                half key=saturate(dot(n,sun.direction)*.70h+.30h);
                half bounce=saturate(n.y*.5h+.5h);
                half3 skin=half3(.44h,.205h,.134h)*(.39h+.48h*key+.13h*bounce);
                return half4(skin,1);
            }
            ENDHLSL
        }
    }
}
