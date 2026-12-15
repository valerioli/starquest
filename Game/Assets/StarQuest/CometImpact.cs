#if !STARQUEST_LEGACY_METEORS
using UnityEngine;
using static UnityEngine.Mathf;
namespace StarQuest {
 public sealed partial class GearTownCampaign {
    Vector3? struckRock;
    partial void CometHit(Vector3 origin){struckRock=origin;}
    void StartEjecta(){
        var forward=Quaternion.Inverse(Quaternion.LookRotation(seatedForward));
        var earth=space.Find("Earth");
        Vector3 centre=earth?earth.position:space.TransformPoint(new Vector3(-4,-5.1f,12));
        float radius=earth?Abs(earth.lossyScale.x)*.5f:6.65f;
        rain.BurstFrom(forward*((struckRock??OrbitBounds().center)-seatedEye),forward*(centre-seatedEye),radius);
        struckRock=null;
    }

    sealed partial class CometStream {
        // One non-repeating flight for each chip. The orbit sequence is tied to
        // the struck mesh. The separate rooftop sky stream resumes after reel 10.
        struct Flight {
            public Vector3 c1,c2,c3;
            public float birth,rate,shutter;
            public bool visible;
            public Vector3 At(float t)=>((c3*t+c2)*t+c1)*t;
        }
        readonly Flight[] chips=new Flight[Count];
        Vector3 origin;
        public void BurstFrom(Vector3 source,Vector3 centre,float radius){
            origin=source;
            // The previous run may have ended on a full, luminous town sky.
            System.Array.Clear(points,0,(Quads-SkySides*SkyBands)*4);
            var random=new System.Random(982741);
            float U()=>(float)random.NextDouble();
            float Between(float a,float b)=>a+(b-a)*U();
            Vector3 planet=centre.normalized, east=Vector3.Cross(Vector3.up,planet).normalized;
            Vector3 north=Vector3.Cross(planet,east);
            float distance=Max(.001f,centre.magnitude);
            for(int i=0;i<Count;i++){
                // The endpoint is a tangent to the actual atmosphere as seen
                // from the seated eye, so the flight wraps along the bright limb.
                float rim=radius*Between(1.027f,1.134f);
                float sine=Clamp01(rim/distance),cosine=Sqrt(1-sine*sine);
                int lane=i%6;
                float angle=.044f+.48f*lane+Between(-.21f,.21f);
                Vector3 radial=east*Cos(angle)+north*Sin(angle);
                Vector3 target=(planet*cosine+radial*sine)*(cosine*distance);
                // Each splinter cloud inherits the direction of its parent chunk.
                // The six cones spread right-to-left along the limb, hottest at
                // the leading edge. The launch point remains identical for all.
                float dir=-.21f+lane*.39f+Between(-.16f,.16f);
                float drag=Between(.8f,1.18f);
                Vector3 a=new Vector3(Cos(dir)*1.43f*drag,Sin(dir)*.52f*drag-.19f,Between(1.31f,1.65f));
                Vector3 b=new Vector3((7.35f*Cos(dir-.26f)-.72f)*drag,
                    (3.45f*Sin(dir+.105f)-.19f)*drag,Between(4.48f,5.42f));
                bool early=i%71==0||i==Count-1;
                float birth=early?0:Between(.025f,1.78f)*Between(.44f,1);
                float finish=Max(birth+1.96f,Between(2.73f,5.82f));
                float shutter=i<Distant?Between(.017f,.042f):
                    i<Fine?Between(.042f,.091f):i<Count-Large?Between(.084f,.144f):Between(.15f,.222f);
                if(i>=Count-Large){
                    int k=Count-1-i;
                    birth=k/6*.57f+.055f*(k%6);
                    finish=3.27f+k*.14f;
                }
                chips[i]=new Flight{
                    birth=birth,rate=1/(finish-birth),shutter=shutter,
                    c1=3*(a-source),c2=3*(b-2*a+source),c3=target-3*b+3*a-source
                };
            }
            Debug.Log($"COMET split local origin={source:F4} earth={centre:F2} radius={radius:F2}");
        }

        void RenderEjecta(float elapsed,bool calm){
            at=0;
            // Clear a retired trail once. Avoid zeroing the entire dynamic buffer each frame.
            float age=Max(elapsed,.016f);
            for(int i=0;i<Count;i++){
                ref Flight flight=ref chips[i];
                float t=(age-flight.birth)*flight.rate;
                if(t<=0||t>=1){
                    int size=i<Fine?4:4*(2*Slices+1+Glints);
                    if (flight.visible)
                    {
                        System.Array.Clear(points,at,size);
                        flight.visible=false;
                    }
                    at+=size;
                    continue;
                }
                flight.visible=true;
                if(calm)t=Lerp(t,SmoothStep(0,1,t),.62f);
                Vector3 head=origin+flight.At(t);
                float expose=Min(.54f*t,flight.shutter);
                Vector3 tail=origin+flight.At(t-expose)-head;
                Vector3 side=Vector3.Cross(head,tail).normalized;
                // Town widths are world-space radii. Convert back to angular sizes
                // before projecting the plasma around these much closer chips.
                float distance=head.magnitude;
                float apparent=distance*(.49f+.25f/(.8f+distance));
                float width=paths[i].angleWidth*apparent;
                if(i>=Count-Large)width*=1.36f;
                float light=SmoothStep(0,1,Clamp01(t*36f))*SmoothStep(0,1,Clamp01((1-t)*9));
                if(flight.birth==0)light=SmoothStep(0,1,Clamp01((1-t)*9));
                float intensity=Clamp01(paths[i].brightness*light*(calm?.49f:.78f));
                var normal=i<Fine?Vector3.zero:Vector3.Cross(head,side)*(width/Max(.001f,distance));
                Vector3 bow=i<Fine?Vector3.zero:4*(origin+flight.At(t-.5f*expose)-head-tail*.5f);
                Trace(i,head,tail,side*width,normal,intensity,bow,i>=Count-Large);
            }
            mesh.SetVertexBufferData(points,0,0,points.Length,0,Fast);
        }
    }
 }
}
#endif
