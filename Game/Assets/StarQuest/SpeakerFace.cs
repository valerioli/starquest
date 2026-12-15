using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarQuest
{
    public sealed partial class GearTownCampaign
    {
        // Resident surfaces remain on the head in both eyes. Only the 91 point
        // aperture changes during speech. The 300-500k source meshes are never
        // duplicated or traversed. Wu's existing serving pass uses a tiny rig.
        sealed partial class SpeakerFace
        {
            readonly SkinnedMeshRenderer skin;
            readonly Mesh source;
            readonly Vector3 eyes, side, front;
            readonly float span;
            readonly Matrix4x4 local;
            Mesh copy, mouth;
            int shape=-1;
            float last;
            MeshRenderer rim;
            Vector3[] points;
            static Material material;
            static Texture2D gradient;
            (float y,float arc,float half,float lower,float upper,short[] depths) table;
            internal bool Valid => shape>=0 || rim;
            Vector3 At(float x,float y,float z) => eyes+(side*x-Vector3.up*y+front*z)*span;
            static float Smooth(float lo,float hi,float v)
            {
                v=Mathf.Clamp01((v-lo)/(hi-lo));
                return v*v*(3-2*v);
            }

            internal SpeakerFace(Transform actor,string key)
            {
                skin=actor.GetComponentInChildren<SkinnedMeshRenderer>(true);
                if(!skin || !(source=skin.sharedMesh) || !source.isReadable)return;
                var bones=skin.bones;var bind=source.bindposes;
                int Find(string name)=>Array.FindIndex(bones,t=>t&&t.name==name);
                int left=Find("Left_Eye"),right=Find("Right_Eye"),head=Find("Head");
                if(left<0||right<0||head<0||bind.Length!=bones.Length)return;
                var l=bind[left].inverse.MultiplyPoint3x4(Vector3.zero);
                var r=bind[right].inverse.MultiplyPoint3x4(Vector3.zero);
                var h=bind[head].inverse.MultiplyPoint3x4(Vector3.zero);
                local=bind[head];
                span=(l-r).magnitude;
                if(span<.00001f)return;
                eyes=(l+r)*.5f;
                side=Vector3.ProjectOnPlane(r-l,Vector3.up).normalized;
                front=Vector3.Cross(side,Vector3.up).normalized;
                if(Vector3.Dot(eyes-h,front)<0)front=-front;
                if(key=="QuietNoodleCook"){if(Surface())PrepareCook();return;}
                table=Model(key);
                if(table.depths==null || !Surface())return;
                var mount=new GameObject("Voice • "+key,typeof(MeshFilter),typeof(MeshRenderer));
                mount.transform.SetParent(bones[head],false);
                mount.layer=skin.gameObject.layer;
                rim=mount.GetComponent<MeshRenderer>();
                rim.enabled=false;rim.sharedMaterial=material;
                rim.shadowCastingMode=ShadowCastingMode.Off;rim.receiveShadows=false;
                points=new Vector3[91];
                var uv=new Vector2[91];
                var tri=new int[12*6*6];int n=0;
                for(int j=0;j<7;j++) for(int i=0;i<13;i++)
                {
                    int k=j*13+i;
                    uv[k]=new Vector2(i/12f,j/6f);
                    if(i==0||j==0)continue;
                    tri[n++]=k;tri[n++]=k-1;tri[n++]=k-14;
                    tri[n++]=k;tri[n++]=k-14;tri[n++]=k-13;
                }
                mouth=new Mesh{name="Head-local speech surface"};
                mouth.MarkDynamic();UpdateLip(1);
                mouth.uv=uv;mouth.triangles=tri;
                mount.GetComponent<MeshFilter>().sharedMesh=mouth;
                if(key=="WeatherClerk")BrassWatch(actor);
            }

            static bool Surface()
            {
                if(material)return true;
                var shader=Shader.Find("Universal Render Pipeline/Unlit")??Shader.Find("Unlit/Texture");
                if(!shader)return false;
                gradient=new Texture2D(24,16,TextureFormat.RGBA32,true){wrapMode=TextureWrapMode.Clamp};
                for(int j=0;j<16;j++)for(int i=0;i<24;i++)
                {
                    float x=i/11.5f-1,t=j/15f;
                    float warm=Mathf.Exp(-4*x*x-28*(t-.77f)*(t-.77f));
                    gradient.SetPixel(i,j,Color.Lerp(new Color(.082f,.028f,.023f),new Color(.31f,.10f,.086f),warm));
                }
                gradient.Apply(true,true);
                material=new Material(shader){name="Speech • umber",mainTexture=gradient};
                if(material.HasProperty("_BaseMap"))material.SetTexture("_BaseMap",gradient);
                if(material.HasProperty("_Cull"))material.SetFloat("_Cull",(float)CullMode.Off);
                return true;
            }
            internal static void ReleaseSurface()
            {
                if(material)Destroy(material);
                if(gradient)Destroy(gradient);
                material=null;gradient=null;
            }
            void UpdateLip(float value)
            {
                var depth=table.depths;
                float width=.74f+.26f*value;
                for(int i=0;i<=12;i++)
                {
                    float s=(i-6)*width/6,x=s*table.half;
                    float w=Mathf.Sqrt(Mathf.Max(0,1-(i-6)*(i-6)/36f));
                    float xf=s*6+6;
                    int a=Mathf.Clamp((int)xf,0,11);
                    for(int j=0;j<=6;j++)
                    {
                        float d=Mathf.Lerp(table.upper,table.lower,j/6f)*value*w;
                        float yf=6*(d-table.upper)/(table.lower-table.upper);
                        int b=Mathf.Clamp((int)yf,0,5),k=b*13+a;
                        float z=Mathf.Lerp(Mathf.Lerp(depth[k],depth[k+1],xf-a),
                            Mathf.Lerp(depth[k+13],depth[k+14],xf-a),yf-b);
                        var p=At(x,table.y+table.arc*x*x+d,z*.001f+.018f);
                        points[j*13+i]=local.MultiplyPoint3x4(p);
                    }
                }
                mouth.SetVertices(points);
            }

            // Only the original 5,341-point cook requires a copy. Fold the
            // painted noodle strand under his beard before the first ladle pass.
            void PrepareCook()
            {
                if(source.vertexCount!=5341)return;
                copy=Instantiate(source);
                var v=copy.vertices;var deltas=new Vector3[v.Length];
                for(int i=0;i<v.Length;i++)
                {
                    var t=(v[i]-eyes)/span;
                    float x=Vector3.Dot(t,side),y=-t.y,z=Vector3.Dot(t,front),a=Mathf.Abs(x);
                    if(y<.4f||y>2.12f||a>.76f||z<.01f)continue;
                    float tuck=Smooth(.315f,.44f,z)*Smooth(.545f,.595f,y)
                        *(1-Smooth(.47f,.68f,a))*(1-Smooth(1.53f,2.12f,y));
                    v[i]=Vector3.Lerp(v[i],At(x,y,.23f-.31f*x*x),tuck);
                    float gap=y-.823f-.14f*x*x;
                    float lip=(Smooth(-.033f,.04f,gap)-.185f)*(1-Smooth(.17f,.56f,a))
                        *(1-Smooth(.14f,.78f,Mathf.Abs(gap)))*(1-Smooth(.505f,.70f,z));
                    deltas[i]=-Vector3.up*(span*.17f*lip);
                }
                copy.vertices=v;shape=copy.blendShapeCount;
                copy.AddBlendShapeFrame("Speech • mandarin",100,deltas,null,null);
                skin.sharedMesh=copy;skin.SetBlendShapeWeight(shape,0);
                BuildChin();
            }
            internal void Play(float amount)
            {
                float value=Mathf.Clamp01(amount);
                if(value==last || value>.045f && last>.045f && Mathf.Abs(last-value)<.008f)return;
                last=value;
                if(shape>=0 && skin && skin.sharedMesh==copy)
                {
                    skin.SetBlendShapeWeight(shape,value*100);
                    MoveChin(value*100);
                }
                if(!rim)return;
                rim.enabled=value>.045f;
                if(rim.enabled)UpdateLip(value);
            }
            internal void Dispose()
            {
                ReleaseWatch();ReleaseChin();
                if(rim)Destroy(rim.gameObject);
                if(mouth)Destroy(mouth);
                if(skin && copy && skin.sharedMesh==copy)skin.sharedMesh=source;
                if(copy)Destroy(copy);
            }
            partial void BrassWatch(Transform actor);
            partial void ReleaseWatch();
            partial void BuildChin();
            partial void MoveChin(float amount);
            partial void ReleaseChin();
        }
    }
}
