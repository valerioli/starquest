using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;
namespace StarQuest {
 // One UI mesh. The stroke tip and transparent tail occupy distinct radii.
 // A fixed binocular plane keeps a clear central area for the player's hands.
 internal sealed class RushField:MaskableGraphic {
    const int Count=336;
    struct Line {
       internal Vector2 direction;
       internal float phase,speed,length,width,gain;
       internal Color colour;
    }
    readonly Line[] lines=new Line[Count];
    float age,power;
    int sign;
    bool prepared;
    void Prepare(){
       var r=new System.Random(1877);
       float Rand()=> (float)r.NextDouble();
       for(int i=0;i<Count;i++){
          float angle=(i+Rand())*PI*2/Count;
          float k=Rand();bool hero=k>.89f;
          lines[i]=new Line{
             direction=new Vector2(Cos(angle),Sin(angle)),
             phase=Rand(),speed=.94f+Rand()*1.18f,
             length=hero?.36f+Rand()*.30f:.065f+Rand()*.26f,
             gain=hero?.95f:.4f+Rand()*.47f,
             width=hero?2.3f+Rand()*2.3f:.7f+Rand()*1.5f,
             colour=i%7<2?new Color(.5f,.89f,1f):i%7<4?new Color(1f,.69f,.29f):new Color(1,.959f,.78f)
          };
       }
       prepared=true;
    }
    internal void Step(float time,float intensity,int direction){
        age=time;sign=direction;power=intensity;
        SetVerticesDirty();
    }
    protected override void OnPopulateMesh(VertexHelper vh){
        vh.Clear();
        if(power<=.001f||sign==0)return;
        if(!prepared)Prepare();
        float w=rectTransform.rect.width,h=rectTransform.rect.height;
        float units=h/900f;
        foreach(var l in lines){
            Vector2 d=l.direction;
            float reach=.512f*Min(w/Max(.0001f,Abs(d.x)),h/Max(.0001f,Abs(d.y)));
            float u=Repeat(l.phase+age*l.speed,1f);
            float t=sign>0?u:1f-u;
            float r0=.112f*h;
            float r=r0+(reach-r0)*(.15f*t+.85f*t*t);
            float speed=.6f+.4f*power;
            float length=reach*l.length*(.72f+.5f*t)*speed;
            float lo=Max(r0,r-length*(sign>0?.78f:.16f));
            float hi=Min(reach,r+length*(sign>0?.16f:.78f));
            if(hi-lo<1)continue;
            float tail=sign>0?lo:hi,tip=sign>0?hi:lo;
            var side=new Vector2(-d.y,d.x)*l.width*Max(.6f,units)*(.20f+.65f*t);
            float strength=power*Clamp01(Min(1-u,u)*10f)*l.gain*Clamp01((r-r0)/(h*.13f));
            int start=vh.currentVertCount;
            Color col=l.colour;col.a=0;
            vh.AddVert(d*tail,col,Vector2.zero);
            var c=d*Lerp(tail,tip,.68f);
            col.a=strength*.67f;
            vh.AddVert(c-side*.67f,col,Vector2.zero);
            vh.AddVert(c+side*.67f,col,Vector2.zero);
            c=d*Lerp(tail,tip,.93f);
            col.a=strength;
            vh.AddVert(c-side,col,Vector2.zero);
            vh.AddVert(c+side,col,Vector2.zero);
            col.a=0;
            vh.AddVert(d*tip,col,Vector2.zero);
            vh.AddTriangle(start,start+1,start+2);
            vh.AddTriangle(start+1,start+3,start+2);
            vh.AddTriangle(start+2,start+3,start+4);
            vh.AddTriangle(start+3,start+5,start+4);
        }
    }
 }
}
