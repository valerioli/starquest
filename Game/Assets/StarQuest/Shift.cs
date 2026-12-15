using UnityEngine;
using V=UnityEngine.Vector3;
namespace StarQuest {
 internal sealed partial class SteamQuarter {
  V gauge;Quaternion gaugeFrame;bool fitted;
  Transform pointer,porter;
  Mesh uniform;V[] pose,rest;
  int boots,otherBoot;
  // The smaller valve feeds this dial. It sits behind the serving shelf, on the jamb.
  void Galley(Transform booth,Transform city){
   if(!booth)return;
   gauge=city.InverseTransformPoint(booth.position);
   gaugeFrame=Quaternion.Inverse(city.rotation)*booth.rotation;
   rot=gaugeFrame;origin=gauge;fitted=true;
   Box(-.326f,1.109f,-.787f,.338f,.674f,.048f,Teal);
   Box(-.317f,1.36f,-.755f,.39f,.045f,.058f,Brass);
   Box(-.316f,.8f,-.755f,.369f,.03f,.069f,Iron);
   for(int i=-1;i<=1;i+=2){
    float x=-.326f+.148f*i;
    Box(x,1.059f,-.75f,.011f,.492f,.019f,Brass);
    for(int j=0;j<3;j++)Box(x,.844f+j*.213f,-.735f,.026f,.026f,.015f,Iron,45);
   }
   Drum(-.336f,.542f,-.699f,.021f,.021f,.453f,Copper);
   for(int j=0;j<3;j++)Drum(-.336f,.729f+j*.082f,-.699f,.031f,.031f,.025f,Brass,8);
   for(int i=0;i<2;i++){
    float x=.12f+i*.116f;
    Drum(x,.818f,-.71f,.024f,.024f,.983f,Copper,10);
    for(int j=0;j<4;j++)Drum(x,.91f+j*.224f,-.71f,.032f,.032f,.026f,Brass,8);
   }
   // Enamel service ledge and earthenware jars.
   Box(.25f,1.32f,-.81f,.90f,.039f,.26f,Timber);
   Box(.25f,1.328f,-.679f,.901f,.019f,.015f,Brass);
   for(int j=0;j<3;j++){
    float x=.327f+.126f*j,h=.104f+.022f*j;
    Drum(x,1.34f,-.782f,.054f,.058f,h,j==1?Sage:Cream);
    Drum(x,1.34f+h,-.782f,.057f,.042f,.024f,Red);
    Drum(x,1.364f+h,-.782f,.012f,.012f,.014f,Brass,8);
   }
   gauge=origin+rot*new V(-.336f,1.041f,-.702f);
   origin=gauge;rot=gaugeFrame*Quaternion.Euler(90,0,0);
   Drum(0,-.062f,0,.126f,.126f,.071f,Iron,24);
   Drum(0,.009f,0,.125f,.121f,.013f,Brass,24);
   Drum(0,.022f,0,.104f,.104f,.004f,Cream,24);
   rot=gaugeFrame;
   for(int j=0;j<=20;j++){
    float a=(j*12-120)*Mathf.Deg2Rad;
    Box(.086f*Mathf.Sin(a),.086f*Mathf.Cos(a),.029f,j%5==0?.009f:.005f,j%5==0?.025f:.012f,.003f,j>16?Red:Black,120-j*12);
   }
   Box(0,-.054f,.029f,.06f,.012f,.003f,Teal);
   for(int i=-1;i<2;i++)Box(i*.012f,-.039f,.029f,.007f,.01f,.003f,Iron);
   At(0,0,0);
  }
  void Platform(){
   At(-18,0,24.505f);
   Box(0,.216f,0,17.5f,.413f,2.93f,Stone);
   Box(0,.426f,-1.27f,17.51f,.049f,.189f,Cream);
   Box(0,.431f,.12f,17.49f,.043f,2.48f,Slate);
   Box(-3.41f,1.668f,1.28f,7.02f,2.5f,.11f,Teal);
   Box(-3.41f,2.21f,1.19f,6.91f,.988f,.108f,Glass);
   for(int i=0;i<4;i++){
    float x=-6.85f+2.28f*i;
    Box(x,2.06f,1.13f,.148f,3.28f,.15f,Iron);
    Box(x,3.15f,.464f,.105f,.119f,1.56f,Iron,0,32);
    Box(x,3.72f,.24f,.167f,.15f,2.75f,Brass,0,9);
    if(i<3)Box(x+1.14f,3.51f,-.67f,1.61f,.18f,.31f,Gold);
   }
   Box(-3.39f,3.86f,.24f,7.44f,.19f,2.87f,Teal,0,9);
   Box(-3.39f,4.09f,-1.21f,7.51f,.21f,.132f,Brass);
   Box(-3.94f,.89f,.78f,4.36f,.136f,.46f,Timber);
   for(int s=-1;s<=1;s+=2)Box(-3.94f+s*1.84f,.62f,.78f,.16f,.47f,.39f,Iron);
   Box(6.53f,2.02f,1.03f,.112f,3.18f,.125f,Iron);
   Box(6.53f,3.34f,1.03f,.63f,.71f,.54f,Gold);
   Box(6.53f,3.76f,1.03f,.76f,.17f,.78f,Teal);
   for(int j=0;j<3;j++)Box(8.88f+j*.39f,.173f-j*.062f,0,.4f,.34f-j*.124f,2.9f,Stone);
  }
  void Goods(float x,float y,float z,int n){
   for(int j=0;j<n;j++){
    float u=x+j*1.55f,h=j%3==1?1.94f:1.22f;
    Box(u,y+h/2,z,1.41f,h,1.51f,j%2==1?Timber:Copper);
    Box(u,y+h+.021f,z,.18f,.057f,1.55f,Stone);
    Box(u,y+.5f*h,z+.78f,.18f,h,.06f,Stone);
   }
  }
  void Depot(){
   Platform();
   for(int i=-1;i<=1;i+=2){
    // Glazed shift office on each return, connected to the raised public walkway.
    At(i*10.19f,0,-10.9f,-i*90);
    Box(0,3.289f,.334f,4.75f,.32f,1.89f,Timber);
    for(int j=-1;j<=1;j+=2){
     Box(2.02f*j,1.605f,.196f,.256f,3.195f,.28f,Iron);
     Box(2.02f*j,4.941f,.896f,.128f,2.96f,.138f,Teal);
     Box(2.02f*j,6.03f,.602f,.196f,.13f,1.61f,Iron,0,28);
    }
    Box(0,4.837f,-.43f,4.78f,2.865f,.24f,Brick);
    Box(0,4.724f,-.246f,1.79f,2.679f,.199f,Teal);
    for(int j=-1;j<=1;j+=2){
     Box(j*.397f,5.029f,-.105f,.663f,1.638f,.098f,Gold);
     Box(j*1.623f,5.101f,-.253f,1.108f,1.57f,.19f,Glass);
     Box(j*1.623f,4.29f,-.186f,1.26f,.117f,.227f,Stone);
     Box(j*1.98f,5.93f,1.12f,.231f,.38f,.26f,Gold);
    }
    Box(0,6.402f,.319f,4.91f,.18f,2,Teal,0,7);
    Box(0,6.273f,1.344f,5.01f,.214f,.106f,Brass);
    // River-facing end walls near the tram stop. Break up the blank brick returns.
    At(i*11.888f,0,i>0?14.8f:14.5f,-i*90);
    Box(0,4.37f,0,5.395f,8.56f,.21f,Brick);
    Box(0,.365f,.144f,5.435f,.753f,.151f,Slate);
    Box(0,3.47f,.136f,5.398f,.179f,.198f,Stone);
    for(int j=-1;j<=1;j++){
     float w=1.594f*j;
     Box(w,2.01f,.153f,1.36f,2.12f,.13f,Teal);
     Box(w,2.04f,.241f,1.154f,1.686f,.06f,j==1?Glass:Gold);
     Box(w,2.07f,.29f,.07f,1.92f,.063f,Iron);
     Box(w,2.43f,.29f,1.19f,.072f,.067f,Iron);
     Box(w,5.343f,.164f,1.047f,2.27f,.172f,j==0?Glass:Gold);
     Box(w,6.004f,.304f,1.073f,.11f,.115f,Iron);
     Box(w,5.343f,.301f,.122f,2.35f,.126f,Iron);
     Box(w,4.109f,.196f,1.288f,.136f,.244f,Stone);
    }
    Box(0,7.162f,.174f,5.481f,.295f,.268f,Stone);
    Box(0,3.17f,.762f,5.341f,.173f,1.543f,i>0?Teal:Red,0,17);
    for(int j=-1;j<=1;j+=2)Box(j*2.343f,1.426f,1.358f,.113f,2.837f,.125f,Iron);
    Box(0,.126f,.853f,5.86f,.242f,1.694f,Stone);
   }
   for(int i=-1;i<=1;i+=2){
    At(i*34,0,18.52f);
    Box(0,.133f,0,45,.26f,1.89f,Slate);
    Box(0,.139f,.983f,45,.31f,.21f,Stone);
    for(int j=-5;j<=5;j++)Box(j*4f,.27f,0,.054f,.026f,1.86f,Iron);
    At(i*59,0,-23);
    Box(0,.058f,0,10,.092f,83,Slate);
    Box(i*4.84f,.135f,0,.34f,.23f,83,Stone);
    Box(-i*4.74f,.135f,0,.34f,.23f,83,Stone);
    for(int j=-1;j<=1;j+=2)Box(j*1.04f,.123f,0,.12f,.087f,82,Iron);
    At(i*46,0,-68);
    Box(0,.09f,0,25,.13f,13.5f,Slate);
    Box(0,.21f,5.88f,25,.38f,.23f,Stone);
    Box(0,3.11f,-4.22f,22.4f,6.2f,8.45f,Brick);
    for(int s=-1;s<=1;s+=2)Box(0,7.38f,-4.22f+s*2.38f,22.86f,.31f,5.57f,Blue,0,s*25);
    for(int j=-2;j<=2;j++){
      float u=j*4.31f;
      Box(u,2.54f,0,3.77f,5.01f,.316f,j==0?Black:Timber);
      Box(u,4.76f,.16f,3.62f,.93f,.15f,j==2?Glass:Gold);
      Box(u,5.44f,1.51f,4.34f,.23f,3.28f,Teal,0,12);
      Box(u+2.09f,2.56f,2.84f,.165f,5.08f,.16f,Iron);
    }
    Goods(-8,.16f,2,3);Goods(4,.16f,3.5f,4);
    At(i*60,0,-38,i*90);
    Box(0,.42f,2.13f,17.4f,.79f,3.24f,Stone);
    Goods(-6,.82f,2.05f,4);Goods(2,.82f,2,3);
    for(int j=-1;j<=1;j++)Box(5*j,2.83f,3.42f,.27f,5.38f,.25f,Iron);
    Box(0,5.61f,1.87f,14.77f,.265f,4.31f,Blue,0,-8);
   }
   // A short chain of landings follows the towpath, leaving a lane to the bridge.
   for(int i=-1;i<=1;i+=2){
    At(i*10.8f,0,-10);
    Box(0,.147f,0,.33f,.248f,36.6f,Stone);
    Box(-i*.67f,.107f,0,1.04f,.133f,36.6f,Slate);
    At(i*37,0,-45);
    Box(0,.11f,0,30,.2f,5.7f,Slate);
    for(int j=-1;j<=1;j+=2)Box(0,.19f,j*2.8f,30,.32f,.33f,Stone);
   }
   At(0,0,0);
  }
 }
}
