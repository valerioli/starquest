using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarQuest
{
    public sealed partial class GearTownCampaign
    {
        sealed partial class SpeakerFace
        {
            SkinnedMeshRenderer whiskers;
            Mesh chin;
            Material beard;
            Texture2D stubble;

            partial void BuildChin()
            {
                var bones=skin.bones;
                int head=Array.FindIndex(bones,k=>k&&k.name=="Head");
                int neck=Array.FindIndex(bones,k=>k&&k.name=="Neck");
                if(head<0)return;
                if(neck<0)neck=head;
                const int nx=20,ny=16;
                int count=(nx+1)*(ny+1);
                var vertices=new Vector3[count];
                var delta=new Vector3[count];
                var uv=new Vector2[count];
                var weight=new BoneWeight[count];
                var faces=new int[nx*ny*6];
                int f=0;
                // Round the chin back into the cheeks. The dark seam under the
                // original moustache opens along this surface as the jaw lowers.
                for(int j=0;j<=ny;j++)
                for(int i=0;i<=nx;i++)
                {
                    int k=j*(nx+1)+i;
                    float u=i/(float)nx, v=j/(float)ny;
                    float a=u*2-1, edge=a*a;
                    float x=.584f*a*(1-.48f*Smooth(.53f,1,v));
                    float y=.544f+.958f*v + edge*(.03f-.194f*v);
                    float z=.424f-.665f*x*x+.079f*Mathf.Sin(v*Mathf.PI)
                        -.296f*Smooth(.65f,1,v)-.157f*(1-Smooth(0,.125f,v))-.084f*edge*edge;
                    float gap=v-.158f-.038f*edge;
                    float tail=Smooth(.45f,.93f,v);
                    float facial=Mathf.Max(0,1-edge)*Mathf.Max(0,1-edge);
                    float seam=Mathf.Exp(-gap*gap*382);
                    z-=.038f*seam*facial;
                    y+=Mathf.Sin(37*a+4)*.014f*tail;
                    vertices[k]=At(x,y,z);
                    float move=Smooth(-.032f,.035f,gap)*(1-Smooth(.42f,.94f,v))*facial;
                    delta[k]=(-Vector3.up*.134f*move-front*(.023f*move+.029f*seam*facial))*span;
                    uv[k]=new Vector2(u,v);
                    float n=.037f+.119f*tail;
                    weight[k]=new BoneWeight{boneIndex0=head,weight0=1-n,boneIndex1=neck,weight1=n};
                    if(i==0||j==0)continue;
                    faces[f++]=k;faces[f++]=k-1;faces[f++]=k-nx-2;
                    faces[f++]=k;faces[f++]=k-nx-2;faces[f++]=k-nx-1;
                }
                chin=new Mesh{name="Wu • jaw and whiskers"};
                chin.vertices=vertices;chin.uv=uv;chin.triangles=faces;chin.bindposes=copy.bindposes;
                chin.boneWeights=weight;chin.RecalculateNormals();
                chin.AddBlendShapeFrame("Opening",100,delta,null,null);
                const int sz=48;
                stubble=new Texture2D(sz,sz,TextureFormat.RGBA32,true){name="Wu • soft charcoal",wrapMode=TextureWrapMode.Clamp};
                for(int i=0;i<sz;i++)for(int j=0;j<sz;j++)
                {
                    float a=i*2f/(sz-1)-1,v=j/(sz-1f),s=a*(1-.36f*v)+.007f*Mathf.Sin(11*v+6*a);
                    float light=.4f+.075f*Mathf.Sin(48*s)+.06f*Mathf.Sin(71*s+3)+.04f*Mathf.Cos(19*v+34*s);
                    var hair=Color.Lerp(new Color(.104f,.07f,.069f),new Color(.335f,.223f,.18f),light);
                    float d=v-.158f-.038f*a*a;
                    var dark=Color.Lerp(new Color(.073f,.021f,.018f),new Color(.41f,.153f,.121f),Smooth(.014f,.058f,d));
                    float lip=(1-Smooth(.029f,.067f,Mathf.Abs(d)))*(1-Smooth(.292f,.564f,Mathf.Abs(a)));
                    stubble.SetPixel(i,j,Color.Lerp(hair,dark,lip));
                }
                stubble.Apply(true,true);
                var shader=Shader.Find("Universal Render Pipeline/Unlit")??Shader.Find("Unlit/Texture");
                if(!shader)return;
                beard=new Material(shader){name="Wu • ink whiskers",mainTexture=stubble};
                if(beard.HasProperty("_BaseMap"))beard.SetTexture("_BaseMap",stubble);
                if(beard.HasProperty("_Cull"))beard.SetFloat("_Cull",(float)CullMode.Off);
                var piece=new GameObject("Wu • lower jaw");piece.transform.SetParent(skin.transform,false);
                whiskers=piece.AddComponent<SkinnedMeshRenderer>();
                whiskers.sharedMesh=chin;whiskers.bones=bones;whiskers.rootBone=skin.rootBone;
                whiskers.localBounds=skin.localBounds;whiskers.sharedMaterial=beard;
                whiskers.shadowCastingMode=ShadowCastingMode.Off;
            }
            partial void MoveChin(float amount)
            {
                if(whiskers)whiskers.SetBlendShapeWeight(0,amount);
            }
            partial void ReleaseChin()
            {
                if(whiskers)Destroy(whiskers.gameObject);
                if(chin)Destroy(chin);
                if(beard)Destroy(beard);
                if(stubble)Destroy(stubble);
            }
        }
    }
}
