using UnityEngine;
using System.Linq;
using V=UnityEngine.Vector3;
namespace StarQuest {
 internal sealed partial class SteamQuarter {
   GameObject deck;
   Mesh signals;
   int[] all;
   int count=-1;
   public void Kindle(Transform city,Material marker){
     if(!deck)return;
     var lamp=new Material(marker);owned.Add(lamp);lamp.color=new Color(1,.67f,.25f);
     At(0,3.59f,-10.90f);
     for(int i=0;i<9;i++)for(int face=-1;face<=1;face+=2){
       float x=i*1.58f-6.32f;
       Box(x,1.02f,face*1.19f,.32f,.39f,.30f,Gold);
       Box(x,.87f,face*1.19f,1.49f,.114f,.125f,Gold);
     }
     var row=Batch(city,"Gaslight rail",lamp);row.transform.SetParent(deck.transform,false);
     signals=row.GetComponent<MeshFilter>().sharedMesh;all=signals.triangles;
     Rail(0);
   }
   public void Rail(int n){
     if(!signals||count==n)return;
     count=n;signals.SetIndices(all,0,n*all.Length/9,MeshTopology.Triangles,0,false);
   }
   public void Repaired(bool open){if(deck)deck.SetActive(open);if(!open)Rail(0);}
   void Wharf(){
    for(int side=-1;side<=1;side+=2){
     At(4.75f*side,-.25f,8.85f);
     for(int i=0;i<22;i++) Box(0,0,i*.54f-5.8f,3.18f,.19f,.51f,(i%4==2)?Copper:Timber);
     for(int i=0;i<5;i++){
      Drum(-1.47f*side,-1.34f,2.81f*i-5.61f,.245f,.214f,2,Iron,8);
      Drum(-1.47f*side,.55f,2.81f*i-5.61f,.24f,.24f,.15f,Brass,8);
     }
     for(int i=0;i<5;i++){
       float z=i*1.2f-4.3f;
       if((i==2)==(side>0)){
        Box(.54f,.54f,z,1.16f,1.1f,1.16f,Timber);Box(.54f,1.11f,z,1.36f,.11f,.13f,Stone,0,0);
       }else{
        Drum(0,-.04f,z,.56f,.52f,1.34f,Timber,8);Drum(0,.23f,z,.61f,.61f,.105f,Iron,8);Drum(0,1.04f,z,.59f,.59f,.105f,Iron,8);
       }
     }
     At(side*7,0,side>0?7:13.5f,side*90);
     Box(0,1,0,1.9f,2,1.9f,Blue);Drum(0,2,0,.68f,.68f,4.3f,Iron);
     Box(0,5.1f,-2.1f,.54f,.61f,7.9f,Oxide,0,20);
     Box(0,4.16f,-1.7f,.28f,.32f,5.25f,Iron,0,44);
     Box(0,4.3f,-5.71f,.06f,4.02f,.06f,Black);
     Drum(0,2.3f,-5.71f,.18f,.26f,.49f,Brass,8);
     At(0,0,0);
     for(int i=0;i<6;i++){
       float x=side*(i*5.7f+(i>2?16.15f:14.8f)),z=side>0?14.8f:14.5f;
       float y=(side>0?(i==1||i==4):(i==1||i==3))?6.33f:8.63f;
       At(x,y,z);
       if((i==1||i==2)==(side<0)){
        Box(0,1.45f,0,4.82f,1.95f,2.71f,Slate);
        Box(0,2.57f,0,5.14f,.25f,3.1f,Teal);
        for(int j=-2;j<=2;j++)Box(j*.88f,1.77f,-1.366f,.76f,1.14f,.09f,(j+i)%3==0?Gold:Glass);
       }else{
        for(int j=-1;j<=1;j++){
         Box(j*1.49f,.81f,-1.75f,1.24f,.18f,1.87f,Glass,0,-31);
         Box(j*1.49f,.92f,-1.75f,.083f,.14f,1.9f,Iron,0,-31);
        }
       }
       if(i%2==0){
         Box(1.78f,1.55f,0,1.17f,3.52f,1.21f,Brick);Box(1.78f,3.29f,0,1.31f,.25f,1.35f,Stone);
         for(int k=0;k<2;k++)Drum(1.53f+k*.51f,3.42f,0,.18f,.22f,.72f,Copper,8);
       }
       Box(0,0,-2.86f,5.68f,.26f,.16f,Iron);
       Box(-2.43f,-y/2,-2.86f,.14f,y,.14f,Copper);
       if(i%3==0){
         Box(0,-1.95f,-3.37f,4.86f,.21f,1.4f,Iron);
         Box(0,-.92f,-4,.11f,1.92f,.11f,Iron);
         for(int j=0;j<11;j++)Box(-2.34f+j*.47f,-1.39f,-4,.065f,.97f,.065f,Blue);
         Box(0,-.92f,-4,4.93f,.11f,.11f,Brass);
       }
     }
    }
   }
   void Bridge(Transform city,Material material){
    At(0,3.59f,-10.90f);
    for(int i=0;i<26;i++){
      float x=-6.25f+.50f*i;
      Box(x,.011f,0,.476f,.039f,2.32f,i%4==1?Copper:Timber);
      for(int side=-1;side<=1;side+=2)Box(x,.046f,side*.91f,.12f,.033f,.12f,Iron);
    }
    for(int side=-1;side<=1;side+=2){
     float z=side*1.19f;
     Box(0,-.088f,z,13.08f,.35f,.15f,Blue);
     Box(0,.089f,z,13.01f,.06f,.16f,Brass);
     Box(0,.82f,z,13.06f,.085f,.094f,Brass);
     for(int i=0;i<9;i++){
       float x=i*1.58f-6.32f;
       Box(x,.43f,z,.123f,.94f,.131f,Iron);
       if(i!=8)Box(x+.79f,.43f,z,1.71f,.072f,.067f,Teal,i%2==0?23:-23);
       if(i%4==0){
        Box(x,.96f,z,.23f,.28f,.23f,Gold);
        Box(x,1.14f,z,.29f,.098f,.29f,Iron);
       }
     }
     for(int j=0;j<2;j++){
       float x=side*7.49f,zz=j==0?-1.41f:1.41f;
       Box(x,.96f,zz,.22f,2,.22f,Blue);
       Box(x,1.98f,zz,.54f,.12f,.54f,Brass);
       Box(x,2.29f,zz,.42f,.54f,.42f,Gold);
       Box(x,2.59f,zz,.57f,.14f,.57f,Iron);
     }
    }
    deck=Batch(city,"Opened footway",material);deck.SetActive(false);
   }
   GameObject Batch(Transform city,string name,Material material){
    var mesh=new Mesh{name=name};owned.Add(mesh);
    mesh.SetVertices(points);mesh.SetUVs(0,uv);mesh.SetTriangles(indices,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
    var go=new GameObject(name,typeof(MeshRenderer),typeof(MeshFilter));go.transform.SetParent(city,false);
    go.GetComponent<MeshFilter>().sharedMesh=mesh;go.GetComponent<MeshRenderer>().sharedMaterial=material;
    Debug.Log($"QUARTER {name} {mesh.vertexCount} vertices {indices.Count/3} triangles");
    points.Clear();uv.Clear();indices.Clear();return go;
   }
   void Patina(Transform city){
    var work=city.GetComponentsInChildren<MeshRenderer>(true);
    var metal=work.FirstOrDefault(r=>r.name=="Copper broth pot");
    if(metal)Galley(metal.transform.parent,city);
    foreach(var r in work){
     if(metal && (r.name=="Grab · glazed knob" || r.name=="Steam stop valve bonnet" || r.name=="Forged lever and stem")){
       var enamel=new Material(metal.sharedMaterial);owned.Add(enamel);
       enamel.color=new Color(.59f,.34f,.13f);
       enamel.SetFloat("_Metallic",r.name.StartsWith("Grab")?.15f:.56f);
       enamel.SetFloat("_Smoothness",.51f);
       r.sharedMaterial=enamel;
     }
     if(r.name!="Workstation_BenchBody" && r.name!="Copper broth pot" && r.name!="Rolled pot rim" && r.name!="City_Roads_And_EngineStreets" && r.name!="Site_Quays_And_Ground")continue;
     var mats=r.sharedMaterials;
     for(int j=0;j<mats.Length;j++){
       if(!mats[j])continue;
       var m=new Material(mats[j]);mats[j]=m;owned.Add(m);
       if(r.name=="Workstation_BenchBody"){
        m.color=j==1?new Color(.77f,.72f,.63f):new Color(.54f,.62f,.71f);
        if(j==1){
         var skin=new Texture2D(256,256,TextureFormat.RGBA32,true);owned.Add(skin);
         var px=new Color32[65536];var rnd=new System.Random(19);
         for(int y=0;y<256;y++){
          float brush=(float)rnd.NextDouble()*.085f;
          for(int x=0;x<256;x++){
           float cloud=Mathf.PerlinNoise(x*.103f,y*.127f)*.62f+Mathf.PerlinNoise(x*.057f,y*.51f)*.38f;
           var hue=Color.Lerp(new Color(.41f,.374f,.278f),new Color(.675f,.52f,.34f),Mathf.SmoothStep(0,1,(cloud-.27f)*2.04f));
           var v=hue*(.8f+brush+(float)rnd.NextDouble()*.18f);
           v.a=1;px[x+y*256]=v;
          }
         }
         skin.SetPixels32(px);skin.Apply(true,true);m.mainTexture=skin;
         m.mainTextureScale=new Vector2(2,2);m.DisableKeyword("_NORMALMAP");m.DisableKeyword("_METALLICSPECGLOSSMAP");
         m.SetFloat("_Metallic",.16f);
        }
       }
       else if(r.name=="Copper broth pot" || r.name=="Rolled pot rim"){
         m.color=r.name=="Copper broth pot"?new Color(.51f,.26f,.14f):new Color(.82f,.59f,.33f);
         if(m.HasProperty("_Metallic"))m.SetFloat("_Metallic",.49f);
       }else m.color=new Color(.55f,.59f,.64f);
       if(m.HasProperty("_Smoothness"))m.SetFloat("_Smoothness",.18f);
     }
     r.sharedMaterials=mats;
    }
    At(-.03f,4.353f,-.06f);
    foreach(int edge in new[]{-1,1}){
     Box(0,0,edge*.235f,.917f,.0018f,.003f,Brass);
     Box(edge*.46f,0,0,.003f,.0018f,.47f,Brass);
     Box(0,0,edge*.222f,.894f,.0016f,.0017f,Iron);
     for(int k=-2;k<=2;k++){
      Drum(.217f*k,0,edge*.242f,.006f,.005f,.003f,Iron,8);
      Box(.217f*k,.0032f,edge*.242f,.006f,.0008f,.001f,Brass);
     }
    }
    for(int i=-22;i<=22;i++)Box(.01f*i,.0005f,.18f,.0017f,.002f,i%5==0?.034f:.016f,Brass);
    Box(0,.0005f,.20f,.47f,.002f,.0025f,Brass);
    At(.79f,4.43f,-.43f);
    for(int i=0;i<2;i++)Drum(0,-.047f+i*.104f,0,.159f,.159f,.009f,Brass,22);
    for(int j=0;j<14;j++){At(.79f,4.43f,-.43f,360*j/14f);Box(0,.034f,.157f,.009f,.01f,.008f,Brass);}
   }
 }
}
