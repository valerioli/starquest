using System;
using System.Linq;
using UnityEngine;
using static UnityEngine.Mathf;
using static StarQuest.Finishes;
namespace StarQuest {
public sealed partial class GearTownCampaign {
 void Optics(Beat beat){
   {
      if(beat==Beat.Lens||beat==Beat.Focus)LensRack();
      Quiet(lens);
      var m=Stock(lens,lens.position,Face(-BeamForward()),"Achromat / distance correction");
      m.Band(O,F,64,43,48,Iron,64);
      m.Band(-F*23,F,65,41,7,Brass,56);
      m.Band(F*21,F,65,41,7,Brass,56);
      m.Band(-F*27,F,58,44,4,Sea,56);
      m.Rule(-F*30,-F,U,57,1.6f,48,Paper,6);
      m.Revolve(O,-F,Glass,52,(44,1),(43,11),(41,12),(36,14),(30,15),(0,16));
      m.Band(-F*12,F,42,40,2,Copper,56);
      m.Band(-F*14,-F,39,37,1,Gold,52);
      m.Band(-F*15,-F,28,26,1,Jade,52);
      m.Tube(-F*14,-F*17,22,Night,40);
      m.Tube(V(-13,12,-17),V(-13,12,-18),5,Blue,18);
      for(int i=0;i<42;i++){
         var d=Quaternion.AngleAxis(i*360f/42,F)*U;
         m.Tube(d*63-F*17,d*63+F*17,2.1f,i%7==0?Gold:Brass,7);
      }
      m.Bake(false,lens.gameObject.layer);
      var glint=Stock(lens,lens.position,Face(-BeamForward()),"Chromatic aberration");
      for(int j=0;j<12;j++){
        Vector3 spark=Quaternion.AngleAxis(-15-j*4,F)*U*32-F*16;
        Vector3 b=Quaternion.AngleAxis(-19-j*4,F)*U*32-F*16;
        glint.Tube(spark,b,1.35f-.08f*j,Blue);
      }
      glint.Tube(V(8,6,-19),V(8,6,-20),2.2f,Paper,12);
      glint.Bake(true,lens.gameObject.layer);
   }
 }
 void Meteor(){
   var target=Stock(asteroid,OrbitBounds().center,BenchFacing,"Meteor / solar traces");
   var r=new System.Random(921);
   for(int i=0;i<100;i++){
     var d=Quaternion.Euler(r.Next(360),r.Next(360),0)*F;
     var a=d*r.Next(49,84);
     target.Tube(a,a+d*r.Next(1,5),.26f+(float)r.NextDouble()*.56f,i%4==1?Orange:Paper,5);
   }
   target.Bake(true);
 }
}
}
