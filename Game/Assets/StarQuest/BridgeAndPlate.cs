using System;
using System.Linq;
using UnityEngine;
using static UnityEngine.Mathf;
using static StarQuest.Finishes;
namespace StarQuest {
public sealed partial class GearTownCampaign {
 static void Crosshead(Work v,Vector3 a,Vector3 b,float rad,int col){
   v.Tube(a,b,rad,col,9);
   Vector3 d=(b-a).normalized;
   v.Tube(a,a+d*rad*1.8f,rad*1.36f,Brass,9);
   v.Tube(b,b-d*rad*1.8f,rad*1.36f,Brass,9);
 }
 static void Trellis(Work v,float z){
   Vector3 ArcAt(int j){float x=j*14f;return V(x,8+14*(1-x*x/(56f*56f)),z);}
   v.Tube(V(-60,1,z),V(60,1,z),1.8f,Iron);
   for(int i=-4;i<=4;i++){
     var b=ArcAt(i);var a=V(b.x,2,z);
     v.Tube(a,b,1.35f,Jade,8);v.Pin(b,U,1.5f);
     if(i<4){
       Vector3 n=ArcAt(i+1);
       v.Tube(b,n,1.85f,Sea,9);
       v.Tube(b+U*1.5f,n+U*1.5f,.64f,Gold,8);
       v.Tube(i>=0?b:a,i>=0?V(n.x,2,z):n,.95f,Copper,7);
     }
   }
 }
 void CanalSpan(){
    Quiet(bridge);Quiet(bridgeCradle);
    var rot=bridge.rotation*Q(180);
    var b=Stock(bridge,bridge.position,rot,"Riveted bowstring / span");
    b.Plate(V(0,-3,0),V(127,5,66),Iron,2);
    for(int k=-7;k<=7;k++){
      b.Plate(V(k*8,0,0),V(7.55f,2.25f,60),k%3==0?Hide:Oak,.66f);
      foreach(int sign in new[]{-1,1})b.Pin(V(k*8,1.1f,sign*23),U,.76f,Brass);
    }
    foreach(int sign in new[]{-1,1}){
      Trellis(b,sign*31);
      b.Plate(V(0,.8f,sign*26),V(118,1.2f,1.5f),Gold,.38f);
      b.Plate(V(61*sign,.1f,0),V(7,3.1f,62),Brass,1.1f);
      foreach(int z in new[]{-1,1}){
         var foot=V(sign*60,2,z*30);
         b.Tube(foot,foot+U*11,2.4f,Sea,8);
         b.Tube(foot+U*10,foot+U*12,3,Gold,10);
         b.Tube(foot+U*12,foot+U*17,2.05f,Paper,8);
         b.Tube(foot+U*17,foot+U*20,.65f,Brass,8,3);
      }
    }
    if(current!=Beat.FitBridge){b.Bake();return;}
    var bar=b.Point(bridgeGrip.position);
    foreach(int sign in new[]{-1,1}){
      var p=bar+X*sign*18;
      b.Tube(new Vector3(p.x,1,p.z),p,2.3f,Old,12,3.2f);
      b.Band(V(p.x,2,p.z),U,5,2,2,Gold,14);
    }
    Batten(b,bar,X,21,4.7f,Hide);
    b.Tube(bar-X*4,bar+X*4,5.1f,Gold,12);
    b.Bake();
    var g=Stock(bridgeCradle,bridgeCradle.position,rot,"Rivet rack");
    var top=g.Point(bridge.position);
    g.Plate(U*4,V(170,10,97),Hide,8);
    g.Plate(U*9,V(166,3,93),Brass,6);
    g.Plate(U*11,V(162,3,88),Sea,5);
    g.Plate(U*13,V(118,1,66),Iron,4);
    foreach(int j in new[]{-1,1}){
      float x=j*49;
      g.Plate(V(x,top.y-9,0),V(15,7,70),Oak,2);
      foreach(int k in new[]{-1,1}){
        var p=V(x,12,k*27);
        Crosshead(g,p,V(x,top.y-10,k*27),5.4f,Iron);
        g.Pin(V(j*73,13,k*35),U,3);
        g.Tube(p,V(j*30,top.y-10,k*27),2.3f,Brass);
        g.Tube(V(x,top.y-10,k*27),V(j*30,top.y-10,k*27),2.8f,Iron);
      }
    }
    g.Bake();
    foreach(var seat in bridgeSockets){
       var s=Stock(seat,seat.position,rot,"Mortise / seat");
       s.Plate(U*3,V(16,5,67),Old,3);
       s.Plate(U*6,V(14,2,63),Sea,2);
       for(int k=-1;k<=1;k+=2){
         s.Plate(V(k*6,7,0),V(2,5,57),Gold,1);
         s.Pin(V(0,7,k*27),U,2.9f,Brass);
       }
       s.Bake();
    }
 }
 void Observatory(){
   // Keep the existing translucent pane shader, with a darker tint and the actual star anchors.
   var mid=(plate.position+referencePlate.position)*.5f;
   foreach(var r in city.GetComponentsInChildren<MeshRenderer>(true))if(r.name=="Negative_ComparisonTable")Quiet(r);
   var box=Stock(plate.parent,mid,BenchFacing,"Negative frame / split sapphire desk");
   box.Plate(V(-68,-76,5),V(1060,70,700),Oak,21);
   box.Plate(V(-68,-42,5),V(1055,13,694),Old,18);
   box.Plate(V(-68,-36,5),V(1045,10,684),Hide,16);
   box.Plate(V(-68,-32,5),V(1029,4,667),Iron,14);
   for(int k=-1;k<=1;k+=2){
      box.Plate(V(-68,-29,310*k),V(980,2,2),Gold,1);
      box.Plate(V(-68+490*k,-29,5),V(2,2,610),Gold,1);
      for(int sign=-1;sign<=1;sign+=2)box.Tube(V(-68+452*k,-790,280*sign),V(-68+452*k,-108,280*sign),34,Oak,14,20);
   }
   box.Plate(V(0,-21,0),V(488,31,231),Hide,18);
   box.Plate(V(0,-7,0),V(482,5,227),Brass,15);
   box.Plate(V(0,-5,0),V(474,4,220),Sea,12);
   foreach(int i in new[]{-1,1}){
     foreach(int k in new[]{-1,1})box.Pin(V(i*226,-2,k*96),U,4);
     var c=X*120*i;
     box.Plate(c-4*U,V(205,3,178),Brass,7);
     box.Plate(c-2.4f*U,V(197,2,172),Ink,6);
     box.Plate(c-1.8f*U,V(173,2,154),Night,5);
     for(int j=-10;j<=10;j++)box.Plate(c+V(j*9,-2,-97),V(1.25f,1.8f,j%5==0?11:6),Gold,.45f);
   }
   Rim(box,V(0,0,0),U,11,Sea);
   box.Bake();
   foreach(var neg in new[]{referencePlate,plate}){
     bool today=neg==plate;
     var original=neg.GetComponent<Renderer>();
     if(original){
       var tint=new Material(original.sharedMaterial);
       var c=today?new Color(.08f,.26f,.37f,.31f):new Color(.055f,.16f,.27f,.60f);
       if(tint.HasProperty("_BaseColor"))tint.SetColor("_BaseColor",c);
       if(tint.HasProperty("_Color"))tint.SetColor("_Color",c);
       negatives.Add((original,original.sharedMaterial,tint));original.sharedMaterial=tint;
     }
     var stars=neg.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.transform!=neg).ToArray();
     foreach(var star in stars)Quiet(star);
     var f=Stock(neg,neg.position,BenchFacing,today?"Photoplate / dusk":"Photoplate / morning");
     int accent=today?Copper:Brass;
     for(int k=-1;k<=1;k+=2){
       f.Plate(V(k*86,2,0),V(9,7.4f,160),accent,2);
       f.Plate(V(0,2,k*76),V(168,7.4f,9),accent,2);
       f.Plate(V(k*85,6,0),V(3,1.2f,134),Ink,1);
       f.Plate(V(0,6,k*75),V(164,1.2f,2),Gold,.7f);
       for(int j=-1;j<=1;j+=2){
          f.Plate(V(k*80,6,j*69),V(21,2,21),accent,5);
          f.Pin(V(k*82,7,j*71),U,3.25f);
       }
       for(int j=-5;j<=5;j++)f.Plate(V(k*85,7,j*10),V(5,.9f,2.4f),Paper,.4f);
     }
     f.Plate(V(0,5,-75),V(46,4,12),today?Red:Sea,3);
     for(int k=0;k<(today?2:1);k++)f.Plate(V(k*7-(today?3.5f:0),7.3f,-75),V(2,1,7),Gold,.3f);
     f.Bake();
     var glow=Stock(neg,neg.position,BenchFacing,"Glass emulsion / original marks");
     Vector3 screen=U*5.15f;
     var rand=new System.Random(872);
     for(int j=0;j<155;j++){
        var p=screen+X*(float)(rand.NextDouble()*147-73.5)+F*(float)(rand.NextDouble()*124-62);
        float r=(float)rand.NextDouble()*1.1f+.3f;
        glow.Star(p,U,X,r,j%9==0?Finishes.Light:Steel);
     }
     Vector3[] constellation={V(-56,0,19),V(-31,0,33),V(-16,0,26),V(12,0,48),V(28,0,26),V(64,0,7)};
     for(int j=0;j<constellation.Length;j++){
       var p=screen+constellation[j];
       if(j>0)glow.Tube(p,screen+constellation[j-1],.51f,Indigo,4);
       glow.Star(p+.2f*U,U,X,3,Paper);
     }
     glow.Band(screen,U,57,56.38f,.18f,Indigo,72);glow.Band(screen,U,32,31.46f,.16f,Indigo,56);
     glow.Rule(screen,U,X,57,1.0f,48,Steel,6);
     foreach(var star in stars){
       var pt=glow.Point(star.transform.position);pt.y=5.8f;
       bool trace=star.sharedMaterial.name.Contains("trace");
       int tone=trace?Orange:today?Blue:Finishes.Light;
       glow.Band(pt,U,trace?8:10,trace?6.6f:8.7f,.35f,tone,32);
       glow.Star(pt+U*.2f,U,X,trace?6:13,tone);
       glow.Star(pt+U*.3f,U,Q(45)*X,trace?3:7,Finishes.Light);
       if(trace)for(int j=0;j<6;j++)glow.Tube(pt+V(-j*3-10,0,j*1.2f),pt+V(-j*3-11,.05f,j*1.2f+.44f),1.35f-j*.15f,Gold,6);
     }
     glow.Bake(true);
   }
 }
}
}
