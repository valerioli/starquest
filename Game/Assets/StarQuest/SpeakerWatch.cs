using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace StarQuest
{
    public sealed partial class GearTownCampaign
    {
        sealed partial class SpeakerFace
        {
            GameObject workshopEyes;
            Material amber;
            Texture2D glazeEye;
            Mesh cornea;
            partial void BrassWatch(Transform actor)
            {
                var bones=skin.bones;
                int index=Array.FindIndex(bones,k=>k && k.name=="Head");
                if(index<0)return;
                var head=bones[index];var basis=local;
                const int W=40;
                glazeEye=new Texture2D(W,W,TextureFormat.RGBA32,true){name="Iris • umber and amber",wrapMode=TextureWrapMode.Clamp};
                for(int i=0;i<W;i++)for(int j=0;j<W;j++)
                {
                    float x=i*2f/(W-1)-1,y=j*2f/(W-1)-1;
                    float r=Mathf.Sqrt(x*x+y*y),a=Mathf.Atan2(y,x);
                    float strand=.072f*Mathf.Sin(47*a+6*r)+.045f*Mathf.Sin(91*a+8*r);
                    var chestnut=Color.Lerp(new Color(.14f,.071f,.052f),new Color(.537f,.293f,.127f),Mathf.Clamp01(.46f-y*.83f+strand));
                    var iris=Color.Lerp(new Color(.034f,.019f,.017f),chestnut,Smooth(.345f,.395f,r));
                    iris=Color.Lerp(iris,new Color(.074f,.044f,.035f),Smooth(.518f,.656f,r));
                    var colour=Color.Lerp(iris,new Color(.68f,.559f,.415f),Smooth(.655f,.747f,r));
                    colour*=1f-.49f*Smooth(.27f,.88f,y)-.26f*Smooth(.68f,.99f,r);
                    float Dot(float cx,float cy,float amount)=>Mathf.Exp(-amount*((x-cx)*(x-cx)+(y-cy)*(y-cy)));
                    colour=Color.Lerp(colour,new Color(.713f,.832f,.92f),.21f*Dot(-.12f,.38f,5));
                    colour=Color.Lerp(colour,new Color(1f,.958f,.788f),Mathf.Clamp01(1.42f*Dot(-.235f,.261f,61)+.75f*Dot(-.063f,.33f,397)+.31f*Dot(.331f,-.205f,171)));
                    colour.a=1;glazeEye.SetPixel(i,j,colour);
                }
                glazeEye.Apply(true,true);
                var shader=Shader.Find("Universal Render Pipeline/Unlit")??Shader.Find("Unlit/Texture");
                if(!shader)return;
                amber=new Material(shader){name="Iris • clockwork highlights"};
                if(amber.HasProperty("_BaseMap"))amber.SetTexture("_BaseMap",glazeEye);
                amber.mainTexture=glazeEye;
                if(amber.HasProperty("_Cull"))amber.SetFloat("_Cull",(float)CullMode.Off);
                const int sides=16,bands=4;
                var v=new List<Vector3>();var uv=new List<Vector2>();var tri=new List<int>();
                void Eye(float center,float yMid)
                {
                    int first=v.Count;
                    for(int j=0;j<=bands;j++)for(int i=0;i<sides;i++)
                    {
                        float r=(float)j/bands,theta=i*(Mathf.PI*2/sides);
                        float x=r*Mathf.Cos(theta), y=r*Mathf.Sin(theta);
                        float lift=.502f-.106f*r*r - .026f*x*Mathf.Sign(center);
                        v.Add(basis.MultiplyPoint3x4(At(center+.186f*x,yMid-.173f*y,lift)));
                        uv.Add(new Vector2(.5f+x*.5f,.5f+y*.5f));
                        if(j==0)continue;
                        int k=first+(j-1)*sides+i,l=first+(j-1)*sides+(i+1)%sides;
                        tri.Add(k);tri.Add(l);tri.Add(k+sides);tri.Add(l);tri.Add(l+sides);tri.Add(k+sides);
                    }
                }
                Eye(-.432f,.169f);Eye(.354f,.176f);
                cornea=new Mesh{name="Watchmaker • optical surfaces"};
                cornea.SetVertices(v);cornea.SetUVs(0,uv);cornea.SetTriangles(tri,0);cornea.RecalculateNormals();
                workshopEyes=new GameObject("Warm reflection",typeof(MeshFilter),typeof(MeshRenderer));
                workshopEyes.transform.SetParent(head,false);
                workshopEyes.GetComponent<MeshFilter>().sharedMesh=cornea;
                var render=workshopEyes.GetComponent<MeshRenderer>();render.sharedMaterial=amber;
                render.shadowCastingMode=ShadowCastingMode.Off;render.receiveShadows=false;
            }
            partial void ReleaseWatch()
            {
                if(workshopEyes)Destroy(workshopEyes);
                if(glazeEye)Destroy(glazeEye);
                if(cornea)Destroy(cornea);
                if(amber)Destroy(amber);
            }
        }
    }
}
