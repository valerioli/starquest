using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using static StarQuest.Finishes;
using static UnityEngine.Mathf;
namespace StarQuest {
public sealed partial class GearTownCampaign {
 List<Renderer> covered=new();
 List<Transform> tools=new();
 List<Transform> cues=new();
 Transform graspSite;
 Quaternion west;
 Work Stock(Transform host,Vector3 point,Quaternion orientation,string name,bool overlay=false,float unit=.001f){
   var g=new Work(host,point,orientation,name,unit);
   (overlay?cues:tools).Add(g.root);return g;
 }
 void Quiet(Renderer r){if(r&&!r.forceRenderingOff){covered.Add(r);r.forceRenderingOff=true;}}
 void Quiet(Transform root){if(root)foreach(var r in root.GetComponentsInChildren<Renderer>(true))Quiet(r);}
 void BeginInstruments(){
   if(lit&&flat)return;
   var iron=bridgeCradle.GetComponentsInChildren<MeshRenderer>(true).First(r=>r.sharedMaterial && r.sharedMaterial.shader && r.sharedMaterial.shader.name=="Universal Render Pipeline/Lit");
   Prepare(iron.sharedMaterial,markerMaterial);
 }
 void Retire(List<Transform> parts){
   foreach(var r in parts)if(r){
      r.gameObject.SetActive(false);
      if(r.TryGetComponent<MeshFilter>(out var mf)&&mf.sharedMesh)Destroy(mf.sharedMesh);
      Destroy(r.gameObject);
   }
   parts.Clear();
 }
 void ExitStation(){
   Retire(tools);Retire(cues);
   foreach(var r in covered)if(r)r.forceRenderingOff=false;
   covered.Clear();
 }
 void DressStation(Beat b){

   west=Face(-city.right);
   if(Vector3.Dot(city.right,view.transform.position-benchWheel.position)>0)west=Face(city.right);
   switch(b){
     case Beat.ReturnA:case Beat.Inspect: SouthLock();break;
     case Beat.ReturnB:case Beat.Align:case Beat.Key:case Beat.Flag: WestWorks();break;
     case Beat.EnterB:case Beat.FitBridge: CanalSpan();break;
     case Beat.ReturnD:case Beat.Photo: Observatory();break;
     case Beat.EnterC:case Beat.OpenHatch:case Beat.CloseHatch:case Beat.Wedge: ServiceStation(b);break;
     case Beat.Lens:case Beat.Focus:case Beat.Launch: Optics(b);break;
     case Beat.Asteroid: Meteor();break;
   }
 }
 static void Batten(Work g,Vector3 o,Vector3 right,float w,float r,int material){
    var q=o-right*w;
    g.Tube(q,o+right*w,r*.73f,Old);
    g.Revolve(q,right,material,24,(0,0),(r*.88f,0),(r,3),(r*.97f,w*.5f),(r*.94f,w),(r*.97f,w*1.5f),(r,w*2-3),(r*.88f,w*2),(0,w*2));
    foreach(int k in new[]{-1,1}){
      Vector3 d=right*k,c=o+d*w;
      g.Tube(c-d*(r*.31f),c+d*(r*.12f),r*1.035f,Brass,24);
      g.Tube(c-d*(r*.13f),c-d*(r*.02f),r*1.086f,Gold,24);
      g.Tube(c+d*(r*.12f),c+d*(r*.20f),r*.78f,Old,20);
      g.Pin(c+d*(r*.22f),d,r*.36f);
      for(int j=0;j<3;j++){
        var e=c-d*r*(.55f+.21f*j);
        g.Tube(e-d*.5f,e+d*.5f,r*(1.005f-.01f*j),j==0?Gold:Ink,22);
      }
    }
 }
 static void Rim(Work g,Vector3 c,Vector3 n,float r,int field,int metal=Brass){
    var t=r*.08f;
    g.Tube(c-n*t,c,r,Old,40);
    g.Band(c,n,r,r*.81f,t,metal);
    g.Band(c+n*t*.5f,n,r*.96f,r*.93f,t*.42f,Gold);
    g.Tube(c,c+n*.12f*t,r*.822f,field,40);
    g.Band(c+n*t*.28f,n,r*.771f,r*.737f,t*.18f,Gold);
    Vector3 side=Vector3.Cross(n,Abs(n.y)<.9f?U:F).normalized;
    g.Star(c+n*t*.33f,n,side,r*.63f,Gold);
    g.Star(c+n*t*.4f,n,Quaternion.AngleAxis(45,n)*side,r*.38f,Ivory);
 }
 static void Escutcheon(Work g,Vector3 at,float w,float h,int field,int trim=Brass){
   g.Plate(at-U*4,V(w,9,h),Ink,Min(10,w*.11f));
   g.Plate(at+U,V(w-3,2,h-3),trim,Min(8,w*.09f));
   g.Plate(at+U*2,V(w-7,1.4f,h-7),field,Min(6,w*.08f));
   foreach(int i in new[]{-1,1})foreach(int k in new[]{-1,1})g.Pin(at+V(i*(w*.5f-8),2.9f,k*(h*.5f-8)),U,2.35f);
 }
 void SouthLock(){
    Quiet(repair);Quiet(repairSeat);
    var a=repair.position;
    var valve=city.GetComponentsInChildren<Transform>(true).FirstOrDefault(r=>r.name=="Steam stop valve pivot");
    foreach(var r in city.GetComponentsInChildren<Renderer>(true))
       if(r.name=="Steam stop valve bonnet"||r.name=="Forged lever and stem"||r.name=="Grab · glazed knob")Quiet(r);
    if(valve){
       var knob=Stock(valve,valve.position,BenchFacing,"Steam tap");
       knob.Tube(-U*16,U*17,26,Old,18,37);
       knob.Tube(U*14,U*22,28,Brass,20);knob.Tube(U*22,U*65,10,Steel,16);
       knob.Band(U*65,U,40,30,10,Red);
       for(int w=0;w<6;w++)knob.Tube(U*65,U*65+Q(w*60)*X*35,3,Copper,12);
       knob.Pin(U*68,U,10);knob.Bake();
    }
    foreach(var r in city.GetComponentsInChildren<Renderer>(true)){
       if(r.name=="Workstation_BenchBody"||r.name=="Machined groove side")Quiet(r);
    }
    var desk=Stock(repair.parent,a,BenchFacing,"South lock / draughtsman desk");
    desk.Plate(V(25,-52,62),V(1080,85,805),Oak,28);
    desk.Plate(V(25,-13,62),V(1073,10,796),Brass,25);
    desk.Plate(V(25,-8,62),V(1057,8,780),Hide,22);
    desk.Plate(V(17,-4,4),V(665,4,381),Old,18);
    desk.Plate(V(17,-2,4),V(658,3,374),Iron,14);
    foreach(int k in new[]{-1,1}){
      desk.Plate(V(15,-.3f,178*k),V(617,1,1.5f),Brass,.2f);
      for(int j=0;j<4;j++)desk.Pin(V(-299+j*210,0,165*k),U,3);
      desk.Tube(V(143*k,0,122),V(143*k,64,122),8,Copper);
      desk.Tube(V(143*k,64,122),V(0,64,122),8,Copper);
      desk.Tube(V(143*k,0,122),V(143*k,16,122),13,Brass);
    }
    desk.Bake();
    var baseplate=Stock(repair.parent,a,BenchFacing,"Bridge engine / twin runners");
    Escutcheon(baseplate,V(30,0,0),226,132,Sea);
    baseplate.Plate(V(30,3,0),V(152,3,74),Old,12);
    baseplate.Plate(V(30,4,0),V(146,4,69),Ink,11);
    foreach(int i in new[]{-1,1}){
      var c=V(30,7,i*28);
      baseplate.Tube(c-X*62,c+X*62,4.8f,Steel);
      foreach(int j in new[]{-1,1}){
        baseplate.Plate(c+j*X*62,V(12,17,17),Brass,4);baseplate.Pin(c+j*X*62+U*9,U,3);
      }
      for(int j=0;j<=24;j++)baseplate.Plate(V(-30+j*5,3.6f,i*46),V(j%4==0?2.3f:1,1,j%4==0?12:5),j%4==0?Gold:Paper,.15f);
      Rim(baseplate,V(30+87*i,4,0),U,12,i<0?Red:Jade);
    }
    for(int k=0;k<3;k++)foreach(int sign in new[]{-1,1})baseplate.Tube(V(36+8*k,7,0),V(28+8*k,7,sign*9),1.65f,Gold,8);
    baseplate.Bake();
    var g=Stock(repair,a,BenchFacing,"Twin-column thumb slide");
    g.Plate(V(0,14,0),V(39,12,76),Brass,7);
    g.Plate(V(0,20,0),V(33,3,71),Old,6);
    foreach(int i in new[]{-1,1}){
      g.Tube(V(0,20,29*i),V(0,49,29*i),7,Brass,18,10);
      g.Tube(V(0,25,29*i),V(0,29,29*i),10,Gold);
      g.Tube(V(0,46,26*i),V(0,46,34*i),16,Brass,26);
    }
    Batten(g,V(0,46,0),F,34,14,Brass);
    for(int i=-5;i<=5;i++)g.Band(V(0,46,3*i),F,14.45f,12.9f,.72f,i%5==0?Gold:Old,22);
    Rim(g,V(0,46,-37.5f),-F,10,Sea);
    g.Bake();
    // Visible side of the original clock housing.
    var dial=Stock(repair.parent,a+BenchFacing*V(116,68,109)*.001f,BenchFacing,"Pressure dial");
    dial.Tube(O,F*18,57,Iron,44); dial.Tube(O,-F*3,52,Paper,44);
    dial.Band(-F*3,-F,56,49,5,Brass,48);dial.Band(-F*6,-F,49,47,1.8f,Old);
    dial.Rule(-F*4,-F,-U,43,2,37,Ink,4,45,322);
    dial.Tube(-F*6+V(-4,-6,0),V(22,27,-6),2.4f,Red);dial.Pin(-F*6,-F,5);
    dial.Tube(V(0,-68,8),V(0,-46,8),10,Old);
    dial.Plate(V(0,-62,7),V(51,10,40),Brass,5);dial.Bake();
 }
 void WestWorks(){
   Quiet(flag);Quiet(key);
   // Cast iron foot, brass scale, real vertical lift and enamel cross grip.
   var at=flag.position;
   foreach(var r in city.GetComponentsInChildren<Renderer>(true))if(r.name=="StationB_SeatedConsole_And_Linkages")Quiet(r);
   foreach(var r in city.GetComponentsInChildren<Renderer>(true)) if(r.name=="Machined groove side")Quiet(r);
   var desk=Stock(flag.parent,at-U*.058f,west,"West station / inlaid ash");
   desk.Plate(V(236,-44,58),V(850,83,515),Oak,25);
   desk.Plate(V(236,-2,58),V(845,6,507),Brass,17);
   desk.Plate(V(236,0,58),V(835,4,497),Sea,14);
   foreach(int i in new[]{-1,1}){
     desk.Plate(V(236,3,58+219*i),V(795,1,3),Brass,1);
     desk.Plate(V(236+397*i,3,58),V(3,1,438),Brass,1);
     foreach(int j in new[]{-1,1})desk.Tube(V(236+i*360,-820,58+183*j),V(236+i*360,-70,58+183*j),44,Iron,12);
   }
   Vector3 axle=desk.Point(benchWheel.position);axle.z+=53;
   desk.Plate(new Vector3(axle.x,15,axle.z),V(134,25,123),Old,10);
   desk.Tube(new Vector3(axle.x,15,axle.z),axle,32,Iron,16,64);
   desk.Tube(axle-F*105,axle+F*48,37,Old,24);
   desk.Tube(axle-F*48,axle-F*32,48,Brass,24);
   foreach(int i in new[]{-1,1})for(int j=0;j<=7;j++)desk.Pin(V(-117+95*j,3,58+182*i),U,3);
   desk.Bake();
   var p=Stock(flag.parent,at,west,"Semaphore gate");
   Escutcheon(p,V(0,-53,33),150,119,Sea);
   p.Plate(V(0,39,54),V(72,176,12),Iron,6);
   p.Plate(V(0,41,47),V(51,167,3),Old,1);
   p.Plate(V(0,41,45),V(44,161,3),Ink,1);
   for(int i=0;i<=16;i++)p.Tube(V(-17,-30+i*9,43),V(i%4==0?7:-5,-30+i*9,43),1.2f,Gold,6);
   foreach(int i in new[]{-1,1}){
     Vector3 c=V(i*45,-41,51);
     p.Tube(c,c+U*186,7,Steel,20);
     p.Tube(c,c+U*22,13,Old);p.Tube(c+U*15,c+U*23,14,Gold);
     p.Tube(c+U*173,c+U*188,11,Brass);p.Pin(c+U*188,U,7);
   }
   p.Plate(V(0,135,52),V(118,14,26),Brass,8);p.Plate(V(0,142,52),V(98,4,23),Old,5);
   Rim(p,V(0,139,34),-F,18,Red);p.Bake();
   var red=Stock(flag,at,west,"Crimson signal pull");
   foreach(int i in new[]{-1,1}){
     var c=V(i*45,0,51);
     red.Tube(c-U*14,c+U*14,13,Brass);red.Tube(c-U*4,c+U*4,14,Old);
     red.Tube(c,V(i*45,0,0),9,Brass,16,12);
   }
   Batten(red,O,X,58,17,Red);red.Tube(X*-11,X*11,17.6f,Red,32);
   Rim(red,-F*17,-F,12,Red);red.Bake();
   var k=key.position;
   var bed=Stock(key.parent,k,west,"Sliding keyway");
   var pad=bed.Point(k+city.right*(Vector3.Dot(city.right,seatedForward)>0?.075f:-.075f));
   Escutcheon(bed,V(0,-24,35),115,176,Iron);
   for(int i=-1;i<=1;i+=2){
     bed.Tube(V(33*i,-17,-24),V(33*i,-17,108),6,Brass);
     bed.Tube(V(33*i,-15,-24),V(33*i,-15,-15),8,Gold);
     for(int j=0;j<12;j++)bed.Plate(V(43*i,-21,j*9-6),V(j%3==0?10:5,1,2),Paper,.3f);
   }
   bed.Plate(V(0,-13,101),V(58,24,14),Sea,4);bed.Bake();
   var l=Stock(key,key.position,west,"Locking plunger");
   l.Plate(V(0,-7,0),V(79,16,40),Brass,5);
   l.Tube(V(0,-7,0),V(0,9,0),13,Old,22,23);
   l.Tube(V(0,5,0),V(0,13,0),20,Gold,20);
   l.Revolve(-U*10,U,Sea,32,(20,20),(26,24),(27,31),(24,39),(19,43),(0,43));
   Rim(l,U*33,U,20,Jade);l.Bake();
   var wheel=Stock(benchWheel,benchWheel.position,west,"Engraved governor");
   wheel.Band(-F*54,-F,175,167,4,Old,72);
   wheel.Band(-F*57,-F,173,171,2,Gold,72);
   wheel.Rule(-F*58,-F,X,170,2.4f,72,Paper,6);
   Rim(wheel,-F*79,-F,48,Sea);
   for(int j=0;j<6;j++){
     var d=Quaternion.AngleAxis(60*j,F)*U;
     wheel.Pin(d*43-F*82,-F,3.3f);
   }
   wheel.Bake();
 }
}
}
