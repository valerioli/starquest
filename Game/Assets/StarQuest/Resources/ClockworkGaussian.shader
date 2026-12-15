Shader "StarQuest/Clockwork World Gaussian"
{
    Properties { _MainTex ("Registered idle plate", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Cull Off
            ZTest LEqual
            ZWrite On
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            struct Attributes
            {
                float3 center : POSITION;
                float4 uvCorner : TEXCOORD0;
                float3 major : TEXCOORD1;
                float3 minor : TEXCOORD2;
                float3 thickness : TEXCOORD3;
                float4 uvGradient : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 pos : SV_POSITION;
                float3 center : TEXCOORD0;
                float3 proxy : TEXCOORD1;
                float3 ix : TEXCOORD2;
                float3 iy : TEXCOORD3;
                float3 iz : TEXCOORD4;
                float2 uv : TEXCOORD5;
                float4 uvGradient : TEXCOORD6;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            float3 dualAxis(float3 a) { return a / max(dot(a,a),1e-12); }
            Varyings Vert(Attributes i)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 center=TransformObjectToWorld(i.center);
                float3 a=mul((float3x3)unity_ObjectToWorld,i.major);
                float3 b=mul((float3x3)unity_ObjectToWorld,i.minor);
                float3 c=mul((float3x3)unity_ObjectToWorld,i.thickness);
                float3 cv=TransformWorldToView(center);
                float3 av=mul((float3x3)UNITY_MATRIX_V,a), bv=mul((float3x3)UNITY_MATRIX_V,b), nv=mul((float3x3)UNITY_MATRIX_V,c);
                float2 slope=cv.xy/cv.z;
                float2 da=av.xy-slope*av.z, db=bv.xy-slope*bv.z, dc=nv.xy-slope*nv.z;
                float dz=3*length(float3(av.z,bv.z,nv.z));
                float2 box=3*sqrt(da*da+db*db+dc*dc)*abs(cv.z)/max(abs(cv.z)-dz,.01);
                float3 proxyVS=cv+float3(i.uvCorner.zw*box,0);
                o.proxy=mul(UNITY_MATRIX_I_V,float4(proxyVS,1)).xyz;
                o.pos=TransformWorldToHClip(o.proxy);
                o.center=center; o.ix=dualAxis(a); o.iy=dualAxis(b); o.iz=dualAxis(c); o.uv=i.uvCorner.xy; o.uvGradient=i.uvGradient;
                return o;
            }
            struct Pixel { half4 color : SV_Target; float depth : SV_Depth; };
            Pixel Frag(Varyings i)
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 eye=GetCameraPositionWS(), ray=normalize(i.proxy-eye), origin=eye-i.center;
                float3 ro=float3(dot(origin,i.ix),dot(origin,i.iy),dot(origin,i.iz));
                float3 rd=float3(dot(ray,i.ix),dot(ray,i.iy),dot(ray,i.iz));
                float invA=rcp(max(dot(rd,rd),1e-8));
                float t=-dot(ro,rd)*invA;
                float3 residual=ro+t*rd;
                float q=dot(residual,residual);
                clip(min(t,9-q));
                // Peak density lies at t along this eye ray, not on the proxy quad.
                float alpha=.985*exp(-.5*q);
                float4 hit=TransformWorldToHClip(eye+t*ray);
                Pixel o;
                o.depth=hit.z/hit.w;
                #if defined(SHADER_API_GLCORE) || defined(SHADER_API_GLES3)
                    o.depth=o.depth*.5+.5;
                #endif
                // Intersect the registered source tangent plane. At grazing angles use the closest-density point.
                float2 plane=residual.xy;
                if(abs(rd.z)>1e-5) plane-=rd.xy*clamp(residual.z/rd.z,-.02,.02);
                float2 uv=i.uv+plane.x*i.uvGradient.xy+plane.y*i.uvGradient.zw;
                o.color=half4(SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv).rgb,alpha);
                return o;
            }
            ENDHLSL
        }
    }
}
