using UnityEngine;
using V=UnityEngine.Vector3;
namespace StarQuest {
 internal sealed partial class SteamQuarter {
  Transform tram,launch;
  float elapsed,pressure;
  // Short terminus either side of the basin. Rail stops well clear of the water.
  void Parade(){
   for(int half=-1;half<=1;half+=2){
    At(half*34,0,21.4f);
    Box(0,.045f,0,54,.14f,3.27f,Slate);
    for(int i=0;i<36;i++)Box(-26.25f+1.5f*i,.118f,0,.23f,.046f,2.65f,Timber);
    for(int s=-1;s<=1;s+=2){
     Box(0,.158f,s*.92f,54,.09f,.13f,Iron);
     Box(0,.213f,s*.92f,54,.032f,.074f,Stone);
     Box(0,.132f,s*1.88f,54,.22f,.45f,Stone);
    }
    for(int i=0;i<4;i++){
     float x=-23+i*15.6f;
     Box(x,2.74f,-2.15f,.15f,5.48f,.15f,Iron);
     Box(x,.77f,-2.15f,.33f,1.54f,.33f,Teal);
     Box(x,5.27f,-.86f,.12f,.16f,3.34f,Iron);
     Box(x,4.76f,-1.32f,.11f,.11f,2.17f,Brass,0,-32);
     Box(x,5.03f,.49f,.54f,.36f,.54f,Gold);
     Box(x,5.23f,.49f,.77f,.113f,.72f,Blue);
    }
    Box(0,5.33f,0,54,.045f,.045f,Black);
    for(int i=0;i<2;i++){
     float x=(i==0?-25.6f:25.6f);
     Box(x,.69f,0,.34f,.32f,2.43f,Red);
     for(int s=-1;s<=1;s+=2)Box(x,.51f,s*.91f,.25f,.91f,.22f,Iron);
    }
    for(int i=0;i<6;i++){
     float x=half*(i*5.7f+(i>2?16.15f:14.8f)),z=half>0?14.8f:14.5f;
     int id=i+(half>0?0:6);
     At(x,0,z+2.94f);
     int enamel=id%4==1?Teal:id%4==3?Red:id%4==0?Blue:Timber;
     if(i!=3){
      Box(0,1.53f,0,5.45f,3.05f,.23f,enamel);
      Box(-1.78f,1.28f,.157f,1.19f,2.44f,.17f,Timber);
      Box(-1.78f,1.79f,.25f,.74f,1.04f,.062f,Glass);
      Box(.75f,1.41f,.135f,3.49f,1.89f,.15f,id%3==2?Glass:Gold);
      for(int j=-1;j<=2;j++)Box(j*.86f+.26f,1.52f,.225f,.087f,1.92f,.113f,Iron);
      Box(.75f,1.99f,.24f,3.6f,.1f,.12f,Iron);
      Box(.75f,.48f,.285f,3.84f,.18f,.42f,Stone);
      Box(0,2.93f,.35f,5.46f,.35f,.89f,Iron);
      Box(0,2.71f,.68f,5.45f,.09f,.29f,Brass);
      if(i%2==0)for(int j=-3;j<=3;j++)Box(j*.721f,2.65f,.809f,.71f,.135f,1.23f,j%2==0?enamel:Cream,0,21f);
     }else{
      Box(0,1.71f,.009f,4.1f,3.42f,.108f,Timber);
      for(int s=-1;s<=1;s+=2)Box(s,1.7f,.09f,3.68f,.18f,.1f,Iron,s*56);
     }
    }
   }
   // Reading room, factory saw teeth and brick drying lofts break the repeated eaves.
   Clerestory(-17.65f,9.8f,14.5f,11.3f,Teal);
   Clerestory(38.97f,9.9f,14.8f,16.76f,Red);
   Clerestory(-16.47f,9.92f,-47.1f,18.02f,Blue);
   Clerestory(18.94f,9.94f,-64f,25.3f,Teal);
   for(int side=-1;side<=1;side+=2){
    for(int i=0;i<4;i++){
     float x=50*side,z=-2.26f-i*9.27f-(i>=2?1.65f:0);
     if((i+side+1)%3==0){At(x,0,z);Box(0,8.88f,0,5.79f,3.06f,8.6f,Brick);
       for(int s=-1;s<=1;s+=2)Box(s*1.42f,11.56f,0,3.84f,.25f,9.15f,Blue,-s*38);
       Box(0,10.6f,0,5.94f,.26f,9,Stone);Box(0,11.17f,0,3.68f,1.17f,8.73f,Oxide);}
     else{
      At(x,8.06f,z);
      Box(0,1.3f,0,4.23f,2.52f,7.03f,Slate);
      for(int j=-1;j<=1;j++){
       Box(0,3.26f,j*2.34f,4.48f,.21f,2.77f,Glass,0,32);
       Box(0,3.25f,j*2.34f-1.13f,4.47f,1.54f,.19f,Blue);
      }
     }
    }
    At(side*14,0,-75);
    Box(0,2.2f,0,19,4.4f,7.3f,Brick);
    for(int j=-6;j<=6;j++){Box(j*1.37f,2.42f,3.73f,1.07f,2.61f,.145f,j%4==1?Gold:Glass);}
    for(int j=-2;j<=2;j++){
      Box(j*3.79f,5.44f,0,4.52f,.24f,7.96f,j%2==0?Blue:Slate,33);
      Box(j*3.79f+1.84f,5.45f,0,.17f,2.29f,7.76f,Glass);
    }
   }
   Stack(27,-76,24.4f);Stack(32,-76,19.6f);
   Stack(-28,-69,15.8f);
   At(0,0,0);
  }
  void Clerestory(float x,float y,float z,float width,int paint){
   At(x,y,z);Box(0,.01f,0,width,1.09f,4.47f,Brick);
   Box(0,.61f,0,width+.23f,.17f,4.65f,Stone);
   int n=(int)(width/1.48f);
   for(int j=0;j<n;j++)Box(((j+.5f)/n-.5f)*width,1.36f,0,width/n-.14f,1.4f,4.14f,(j+1)%4==0?Gold:Glass);
   for(int s=-1;s<=1;s+=2)Box(0,2.66f,s*1.34f,width+.24f,.22f,3.13f,paint,0,s*27f);
   for(int s=-1;s<=1;s+=2){
    Box(s*(width*.5f-.31f),1.525f,0,.8f,3.06f,4.584f,Brick);
    Box(s*(width*.5f+.133f),1.357f,0,.17f,1.832f,3.325f,Glass);
    Box(s*(width*.5f+.232f),1.359f,0,.071f,.162f,3.366f,Iron);
    Box(s*(width*.5f+.232f),1.359f,0,.072f,1.906f,.132f,Iron);
    for(int j=-1;j<=1;j+=2)Box(s*(width*.5f+.156f),2.743f,j*1.295f,.217f,.246f,3.113f,Iron,0,j*27);
   }
   Box(0,3.39f,0,width+.27f,.19f,.33f,Iron);
   for(int i=-1;i<=1;i+=2){Box(i*(width*.5f-.39f),1.41f,0,.47f,3.5f,4.9f,Brick);Box(i*(width*.5f-.39f),2.156f,0,.65f,.24f,5.24f,Stone);}
  }
  void Boats(Transform city,Material skin){
   At(0,0,0);
   // Planked mail launch, bow toward +z, moored downstream of the 7.9 m ground crossing.
   Box(0,.178f,0,2.24f,.76f,4.82f,Teal);
   Box(0,.596f,0,2.39f,.17f,4.99f,Timber);
   for(int i=-1;i<=1;i+=2){
    V a=new V(1.12f,-.18f,2.4f*i),b=new V(0,-.18f,3.6f*i),c=new V(0,.68f,3.95f*i),d=new V(1.21f,.68f,2.4f*i);
    V left=new V(-a.x,a.y,a.z),gunwale=new V(-d.x,d.y,d.z);
    if(i>0){Quad(d,c,b,a,Teal);Quad(b,c,gunwale,left,Teal);}
    else {Quad(a,b,c,d,Teal);Quad(left,gunwale,c,b,Teal);}
    if(i>0)Quad(new V(-1.2f,.68f,2.38f),c,c,d,Timber);else Quad(d,c,c,new V(-1.2f,.68f,-2.38f),Timber);
    Box(i*1.12f,.53f,0,.108f,.17f,4.8f,Brass);
    Box(i*1.02f,.89f,0,.12f,.42f,4.67f,Red);
    for(int j=0;j<3;j++)Box(i*.925f,1.51f,-1.63f+j*.635f,.113f,.68f,.49f,Gold);
   }
   Box(0,1.31f,-1.02f,1.81f,1.3f,2.04f,Teal);
   Box(0,1.55f,-2.07f,1.49f,.62f,.11f,Gold);
   Box(0,1.55f,-2.14f,.15f,.63f,.09f,Iron);
   Box(0,2.04f,-1,2.28f,.22f,2.53f,Cream);
   Drum(0,.68f,.46f,.4f,.35f,1.76f,Black);Drum(0,2.24f,.46f,.4f,.4f,.18f,Brass);
   Drum(0,2.41f,.46f,.295f,.29f,.043f,Black);
   for(int i=-1;i<=1;i+=2){Box(i*.466f,1.011f,1.51f,.815f,.76f,1.14f,Timber);Box(i*.466f,1.44f,1.51f,.12f,.076f,1.16f,Stone);}
   launch=Batch(city,"Packet boat",skin).transform;
   Box(0,.66f,0,7.83f,.64f,2.65f,Iron);
   Box(0,1.41f,0,7.98f,1.16f,2.79f,Red);
   Box(0,1.85f,0,8.11f,.135f,2.86f,Brass);
   Box(0,2.64f,0,7.91f,1.49f,2.68f,Timber);
   for(int j=-3;j<=3;j++)Box(j*1.04f,2.65f,0,.87f,1.29f,2.76f,j==-2?Glass:Gold);
   for(int s=-1;s<=1;s+=2){
    for(int j=-1;j<=1;j++)Box(s*3.99f,2.65f,j*.83f,.12f,1.17f,.655f,Glass);
    Box(s*4.15f,1.34f,0,.26f,.48f,.51f,Gold);
    for(int j=-1;j<=1;j+=2)Box(s*2.27f,.435f,j*1.19f,.99f,.52f,.25f,Black);
   }
   Box(0,3.46f,0,8.43f,.29f,3.11f,Cream);
   Box(0,3.79f,0,5.93f,.48f,1.75f,Teal);
   Box(0,4.06f,0,6.29f,.17f,1.88f,Blue);
   Box(-1.22f,4.734f,0,3.64f,.132f,.124f,Iron,-20);
   Box(0,1.79f,1.436f,1.24f,2.88f,.118f,Timber);
   Box(0,2.461f,1.509f,1,1.21f,.06f,Gold);
   Box(0,1.816f,1.564f,.061f,2.8f,.07f,Brass);
   Box(0,.589f,1.49f,1.44f,.176f,.209f,Iron);
   tram=Batch(city,"Shift tram",skin).transform;
   At(0,0,0);
   if(fitted){
    Box(0,.029f,0,.011f,.105f,.006f,Red);
    Box(0,0,.005f,.028f,.028f,.012f,Black,45);
    pointer=Batch(city,"Broth gauge",skin).transform;
    pointer.localPosition=gauge+gaugeFrame*V.forward*.037f;
   }
   // A porter leaves the shelter and carries the post to the incoming car.
   Box(0,1.065f,0,.414f,.554f,.342f,Teal);
   Box(0,1.299f,0,.501f,.143f,.35f,Blue);
   Box(0,1.411f,0,.326f,.09f,.37f,Red);
   Box(0,1.57f,0,.263f,.285f,.291f,Copper);
   Box(0,1.713f,.028f,.366f,.059f,.414f,Black);
   Box(0,1.774f,0,.332f,.115f,.314f,Teal);
   for(int j=-1;j<=1;j+=2){
    Box(.258f*j,1.069f,.013f,.12f,.482f,.152f,Teal);
    Box(.26f*j,.85f,.021f,.132f,.143f,.157f,Copper);
   }
   Box(-.35f,.733f,0,.07f,.18f,.16f,Iron);
   Box(-.35f,.557f,0,.25f,.35f,.552f,Timber);
   Box(-.35f,.557f,0,.265f,.362f,.071f,Brass);
   boots=points.Count;
   for(int j=-1;j<=1;j+=2){
    if(j>0)otherBoot=points.Count;
    Box(j*.108f,.434f,0,.174f,.766f,.18f,Iron);
    Box(j*.108f,.081f,.045f,.184f,.153f,.308f,Black);
   }
   rest=points.ToArray();pose=points.ToArray();
   porter=Batch(city,"Platform porter",skin).transform;
   uniform=porter.GetComponent<MeshFilter>().sharedMesh;
   uniform.bounds=new Bounds(V.up,new V(1.28f,2.5f,1.66f));
   ResetDock();
  }
  public void ResetDock(){
   elapsed=pressure=0;
   if(!launch||!tram||!porter)return;
   launch.localPosition=new V(-.56f,-1.214f,13.75f);launch.localRotation=Quaternion.identity;
   tram.localPosition=new V(-41,.031f,21.4f);if(pointer)pointer.localRotation=gaugeFrame*Quaternion.Euler(0,0,106);
   Delivery(0);
  }
  void Delivery(float t){
   float f=Mathf.Clamp01((t-1.86f)/6.66f),walk=Mathf.Clamp01(Mathf.Min(f,1-f)*10);
   float stride=walk*Mathf.Sin(f*12*Mathf.PI);
   porter.localPosition=new V(-21+6.96f*f,.46f+.038f*Mathf.Abs(stride),24.335f-.615f*f);
   porter.localRotation=Quaternion.Euler(0,94+86*Mathf.SmoothStep(0,1,(f-.81f)/.19f),0);
   for(int i=boots;i<pose.Length;i++){
    var p=rest[i];float a=i>=otherBoot?stride:-stride;
    float weight=Mathf.Clamp01(1-p.y/.82f);
    p.z+=.269f*a*weight;p.y+=.057f*weight*a*a;
    pose[i]=p;
   }
   uniform.vertices=pose;
  }
  public void Service(float dt,bool crossing,bool steam,bool quiet){
   if(!tram||!launch||!porter||quiet||dt<=0)return;
   if(crossing && elapsed<8.56f){
    elapsed+=dt;
    if(elapsed>1.86f && elapsed<8.52f+dt)Delivery(elapsed);
    float t=Mathf.Clamp01(elapsed/8.4f);
    tram.localPosition=new V(Mathf.Lerp(-41,-14,t*t*(3-2*t)),.031f,21.4f);
    float u=Mathf.Clamp01((elapsed-.35f)/7.7f);
    launch.localPosition=new V(-.56f+.64f*u,-1.214f+.027f*Mathf.Sin(2*elapsed),13.75f+7.42f*u*u*(3-2*u));
    launch.localRotation=Quaternion.Euler(.63f*Mathf.Sin(1.6f*elapsed),0,.97f*Mathf.Sin(2.3f*elapsed));
   }
   if(steam && pointer && pressure<1){
    pressure=Mathf.Min(1,pressure+dt*.55f);
    pointer.localRotation=gaugeFrame*Quaternion.Euler(0,0,106-166*Mathf.SmoothStep(0,1,pressure)-5*Mathf.Sin(pressure*6*Mathf.PI)*(1-pressure));
   }
  }
 }
}
