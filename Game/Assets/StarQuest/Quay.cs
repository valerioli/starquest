using UnityEngine;
using System.Collections.Generic;
using static StarQuest.Finishes;
using static UnityEngine.Mathf;
namespace StarQuest {
public sealed partial class GearTownCampaign {
  void LensRack(){
     var start=Anchor(-.22f,-.40f,.48f);
     var t=Stock(city,start,BenchFacing,"Observatory / removable lens stand");
     t.Plate(-U*49+F*8,V(162,7,81),Iron,7);
     t.Plate(-U*44+F*8,V(155,4,76),Old,6);
     t.Plate(-U*43+F*8,V(150,3,70),Sea,4);
     foreach(int j in new[]{-1,1}){
       foreach(int k in new[]{-1,1}){
          var p=V(68*j,-50,25*k+8);
          t.Tube(p-U*14,p,5,Old,9,7);
       }
       t.Tube(V(67*j,-42,7),V(67*j,0,7),6.6f,Brass,12,9.3f);
       t.Tube(V(67*j,0,7),V(57*j,0,7),7.5f,Brass,12);
       t.Tube(V(67*j,0,0),V(67*j,0,-14),5.4f,Old,12);
       t.Pin(V(67*j,0,-14),-F,4.3f,Gold);
     }
     t.Bake();
  }
}
}
