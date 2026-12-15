using UnityEngine;
using System;
using System.Collections.Generic;
using System.Linq;
using V=UnityEngine.Vector3;
using O=UnityEngine.Object;
namespace StarQuest {
 // A single opaque atlas batch, parented to the moving city. No collision or input components.
 internal sealed partial class SteamQuarter:IDisposable {
  readonly List<V> points=new List<V>(40000);
  readonly List<Vector2> uv=new List<Vector2>(40000);
  readonly List<int> indices=new List<int>(60000);
  readonly List<O> owned=new List<O>();
  const int Iron=0,Blue=1,Brass=2,Copper=3,Stone=4,Slate=5,Teal=6,Red=7,Glass=8,Gold=9,Brick=10,Timber=11,Cream=12,Sage=13,Oxide=14,Black=15;
  static readonly string[] palette={"243039","385363","c28a4a","995231","a6977b","404453","29625c","823331","60828b","ffca70","703b2e","795838","e4c794","899278","327775","211f23"};
  V origin;Quaternion rot;
  void At(float x,float y,float z,float yaw=0){origin=new V(x,y,z);rot=Quaternion.Euler(0,yaw,0);}
  void Quad(V a,V b,V c,V d,int mat){
   int n=points.Count; points.Add(origin+rot*a);points.Add(origin+rot*b);points.Add(origin+rot*c);points.Add(origin+rot*d);
   indices.Add(n);indices.Add(n+1);indices.Add(n+2);indices.Add(n);indices.Add(n+2);indices.Add(n+3);
   float u=(mat%4)*.25f+.015f,v=(mat/4)*.25f+.015f;
   uv.Add(new Vector2(u,v));uv.Add(new Vector2(u+.22f,v));uv.Add(new Vector2(u+.22f,v+.22f));uv.Add(new Vector2(u,v+.22f));
  }
  void Box(float x,float y,float z,float w,float h,float d,int mat,float theta=0,float pitch=0){
   var q=Quaternion.Euler(pitch,0,theta);V a=q*V.right*w*.5f,b=q*V.up*h*.5f,c=q*V.forward*d*.5f,p=new V(x,y,z);
   for(int i=0;i<2;i++){
    Quad(p-a-b+c,p+a-b+c,p+a+b+c,p-a+b+c,mat);
    Quad(p+a-b+c,p+a-b-c,p+a+b-c,p+a+b+c,mat);
    V t=i==0?b:-b;
    if(i==0)Quad(p-a+t-c,p-a+t+c,p+a+t+c,p+a+t-c,mat);
    else Quad(p-a+t-c,p+a+t-c,p+a+t+c,p-a+t+c,mat);
    a=-a;c=-c;
   }
  }
  void Drum(float x,float y,float z,float a,float b,float h,int mat,int sides=12){
   V center=new V(x,y,z),up=V.up*h;
   V u=V.right;
   for(int i=1;i<=sides;i++){
    float f=i*2*Mathf.PI/sides; V v=new V(Mathf.Cos(f),0,Mathf.Sin(f));
    Quad(center+a*v,center+a*u,center+b*u+up,center+b*v+up,mat);
    if(i%2==0){float g=(i-2)*2*Mathf.PI/sides;Quad(center+up,center+up+b*v,center+up+b*u,center+up+b*new V(Mathf.Cos(g),0,Mathf.Sin(g)),mat);}
    u=v;
   }
  }
  void Stack(float x,float z,float h){
   At(x,.15f,z);
   Box(0,1.9f,0,3.6f,3.8f,3.6f,Brick);
   Box(0,3.8f,0,3.95f,.42f,3.95f,Stone);
   Drum(0,4,0,1.54f,.91f,h-4,Brick,16);
   for(int i=1;i<6;i++){float y=4+(h-4)*i/6,r=1.61f-.63f*i/6;Drum(0,y,0,r,r,.16f,Iron);}
   Drum(0,h-.95f,0,1,1.21f,.44f,Stone);Drum(0,h-.5f,0,1.24f,1.24f,.46f,Iron);
   Drum(0,h,0,.88f,.88f,.02f,Black);
  }
  void Tower(float x,float z){
   At(x,0,z);
   for(int i=0;i<4;i++){
    At(x,0,z,i*90);
    Box(-2.2f,6.2f,2.2f,.38f,12,.38f,Iron);
    for(int j=0;j<2;j++){Box(0,3.25f+5.7f*j,2.2f,7.16f,.19f,.16f,Blue,52);
     Box(0,3.25f+5.7f*j,2.2f,7.16f,.19f,.16f,Blue,-52);Box(0,6+j*5.7f,2.2f,4.65f,.32f,.31f,Iron);}
   }
   Drum(0,11.9f,0,3.9f,3.9f,.41f,Iron,20);
   Drum(0,12.3f,0,3.13f,3.13f,4.6f,Oxide,20);
   for(int i=0;i<4;i++)Drum(0,12.5f+i*1.4f,0,3.2f,3.2f,.17f,i==2?Brass:Iron,20);
   Drum(0,16.88f,0,3.58f,.38f,1.83f,Blue,20);Drum(0,18.7f,0,.28f,.11f,1.1f,Brass);
   for(int i=0;i<16;i++){At(x,0,z,i*22.5f);Box(0,12.86f,3.72f,.075f,1.2f,.075f,Iron);Box(0,13.46f,3.72f,1.56f,.09f,.09f,Iron);}
  }
  void Exchange(float x,float z){
   At(x,.16f,z);
   for(int side=-1;side<=1;side+=2){
    for(int i=0;i<6;i++){
     float q=-9+i*3.6f;
     Box(side*2.6f,2.55f,q,.28f,5,.28f,Iron);
     Box(side*2.6f,.5f,q,.46f,1,.46f,Stone);
     Box(side*2.6f,4.6f,q,.45f,.58f,.45f,Brass);
     Box(side*1.45f,5.64f,q,3.5f,.18f,.18f,Iron,-side*25);
     if(i<5)Box(side*1.47f,5.61f,q+1.8f,3.2f,.10f,3.46f,i%2==0?Glass:Blue,-side*25);
    }
    Box(side*2.79f,4.93f,0,.34f,.38f,18.8f,Teal);
    Box(side*1.42f,5.76f,0,.13f,.13f,18.8f,Iron);
    Box(side*1.6f,1.12f,0,1.1f,1.7f,15.7f,Timber);
    for(int j=0;j<9;j++)Box(side*1.6f,2.22f,j*1.75f-7,1.04f,.51f,1.56f,j%3==0?Red:Brass);
   }
   Box(0,6.36f,0,.36f,.35f,18.85f,Brass);
  }
  void Order(float x,float y,float z,int id){
   float s=x>0?1:-1;
   At(x,y,z,0);
   if(id%3!=0){
    Box(0,1.56f,0,1.7f,.92f,2.85f,Blue);
    Box(0,2.08f,0,1.9f,.17f,3.14f,Iron);
    for(int i=0;i<3;i++)Box(0,1.64f,(i-1)*.85f,1.74f,.52f,.72f,i==1?Gold:Glass);
   }else{
    Drum(.98f,1.3f,0,.62f,.56f,1.39f,Copper,8);
    Drum(.98f,2.69f,0,.78f,.35f,.31f,Teal,8);
   }
   At(x-s*2.79f,0,z,-90*s);
   int paint=id%3==0?Teal:id%3==1?Red:Blue;
   Box(0,1.65f,.03f,4.37f,3.1f,.36f,paint);
   Box(0,2.91f,.26f,4.5f,.62f,.24f,Iron);
   Box(0,3.27f,.3f,4.58f,.13f,.35f,Brass);
   Box(-1.42f,1.30f,.26f,.87f,2.39f,.18f,Timber);
   for(int i=0;i<3;i++)Box(-.45f+i*.92f,1.55f,.27f,.78f,1.62f,.16f,(id+i)%4==0?Glass:Gold);
   Box(.44f,.75f,.4f,2.93f,.16f,.22f,Stone);
   for(int i=0;i<7;i++)Box(-1.87f+i*.62f,2.74f,1.02f,.62f,.10f,1.55f,i%2==0?paint:Cream,0,19);
   for(int i=0;i<2;i++)Box(-2+i*4,1.27f,1.6f,.10f,2.4f,.10f,Iron);
   if(id%2==0)for(int i=0;i<3;i++){
     float w=.34f+i*.66f;
     Box(w,.53f,1.04f,.62f,.78f,.79f,Timber);
     Box(w,.97f,1.04f,.56f,.13f,.71f,i==1?Red:Brass);
   }
  }
  public SteamQuarter(Transform city){
   var borough=city.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(r=>r.name=="Borough_66_BritishBuildings");
   if(!borough)return;
   var skins=borough.sharedMaterials;
   for(int i=0;i<skins.Length;i++){
    if(i!=0&&i!=1&&i!=3&&i!=4)continue;
    var s=new Material(skins[i]);skins[i]=s;owned.Add(s);
    s.color=i==4?new Color(.92f,.72f,.42f):i==3?new Color(.55f,.69f,.8f):i==0?new Color(.71f,.64f,.58f):new Color(.55f,.53f,.46f);
   }
   borough.sharedMaterials=skins;
   foreach(var l in O.FindObjectsByType<Light>(FindObjectsSortMode.None)){
     if(l.name=="Amber workbench lamp")l.intensity=1.45f;
     if(l.name=="Soft amber light"){l.intensity=1.06f;l.color=new Color(1,.86f,.70f);}
     if(l.name=="Cool skylight"){l.intensity=.45f;l.color=new Color(.44f,.65f,.94f);}
   }
   // R4e ridge lines and arcades in native CityRoot coordinates.
   float[] ridge={.08f,-4.56f,-9.2f,-13.84f,-20.08f,-24.72f,-29.36f,-34f};
   for(int i=0;i<8;i++){
    Order(26.4f,i==4?8.63f:6.33f,ridge[i],i);
    Order(-26.4f,i==0?8.63f:6.33f,ridge[i],i+1);
   }
   Tower(-36.6f,-25);Tower(39,-6);
   Stack(-33.5f,-6,17.7f);Stack(-38,-7,13.4f);Stack(32,-30,20.3f);
   Exchange(-36.5f,5.1f);Exchange(36,-18.9f);
   for(int i=0;i<2;i++){
    float side=i==0?1:-1;
    At(side*39,0,4);
    for(int j=0;j<6;j++){
     float x=j*4-10;
     Box(x,2.8f,0,.26f,5.5f,.26f,Iron);
     Box(x,5.64f,0,.46f,.32f,1.85f,Blue);
     if(j<5)Box(x+2,4.88f,0,4.25f,.14f,.15f,Blue,j%2==0?18:-18);
    }
    for(int j=0;j<2;j++)Box(0,6,j-.5f,20.3f,.45f,.44f,Copper);
   }
   var atlas=new Texture2D(256,256,TextureFormat.RGBA32,true);owned.Add(atlas);
   var pixels=new Color32[65536];var rand=new System.Random(46);
   for(int i=0;i<16;i++){
    ColorUtility.TryParseHtmlString("#"+palette[i],out var tint);
    for(int y=0;y<64;y++)for(int x=0;x<64;x++){
      int edge=Math.Min(Math.Min(x,63-x),Math.Min(y,63-y));
      float k=.73f+.23f*Mathf.SmoothStep(0,1,edge/12f)+(float)rand.NextDouble()*.105f;
      if(i==Brick&&(y%5==0||(x+(y/5%2)*7)%14==0))k+=.18f;
      if(i==Gold){k=y>28?1.12f:.86f;if(Math.Abs(x-32)<2||Math.Abs(y-36)<2)k=.28f;}
      var c=tint*k;c.a=1;pixels[(i/4*64+y)*256+i%4*64+x]=c;
    }
   }
   atlas.SetPixels32(pixels);atlas.Apply(true,true);
   var surface=new Material(skins[0]);owned.Add(surface);surface.mainTexture=atlas;surface.mainTextureScale=Vector2.one;surface.mainTextureOffset=Vector2.zero;surface.color=Color.white;
   if(surface.HasProperty("_Smoothness"))surface.SetFloat("_Smoothness",.21f);
   surface.DisableKeyword("_NORMALMAP");surface.DisableKeyword("_METALLICSPECGLOSSMAP");
   Wharf();Patina(city);Parade();Depot();
   var mesh=new Mesh{name="Riveted waterworks, market and arcades"};owned.Add(mesh);
   mesh.SetVertices(points);mesh.SetUVs(0,uv);mesh.SetTriangles(indices,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
   var go=new GameObject("Engine quarter",typeof(MeshRenderer),typeof(MeshFilter));go.transform.SetParent(city,false);
   go.GetComponent<MeshFilter>().sharedMesh=mesh;go.GetComponent<MeshRenderer>().sharedMaterial=surface;
   Debug.Log($"QUARTER {mesh.vertexCount} vertices {indices.Count/3} triangles");
   points.Clear();uv.Clear();indices.Clear();Bridge(city,surface);Boats(city,surface);
  }
  public void Dispose(){foreach(var item in owned)if(item)O.Destroy(item);}
 }
}
