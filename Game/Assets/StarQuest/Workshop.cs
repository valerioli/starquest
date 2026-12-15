using System;
using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;
using static StarQuest.Finishes;
using static UnityEngine.Mathf;
namespace StarQuest {
internal static class Finishes {
 internal const int Iron=0,Ink=1,Sea=2,Jade=3,Brass=4,Gold=5,Old=6,Copper=7,
   Oak=8,Hide=9,Red=10,Paper=11,Glass=12,Ivory=13,Blue=14,Night=15,Orange=16,Light=17,Green=18,Dark=19,
   Indigo=20,Rust=21,Steel=22,Cloud=23,Stone=24,Fire=25;
 internal static Vector3 X=Vector3.right,U=Vector3.up,F=Vector3.forward,O=Vector3.zero;
 internal static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
 internal static Quaternion Q(float y)=>Quaternion.Euler(0,y,0);
 internal static Quaternion Face(Vector3 normal)=>Quaternion.LookRotation(-normal,Vector3.up);
 static float N(float x,float y)=>Mathf.PerlinNoise(x,y);
 internal static Material lit,flat;
 internal static void Prepare(Material template,Material highlight){
    const int s=96,w=8*s;
    var swatches="374349 191921 124146 2C6563 C48D42 F8D379 7D4B22 B75A30 814325 512A1A B4231D E7CEA4 0B495B FFE8B6 62DCEC 141F39 FFAF48 FFF4D9 78EDB9 0E191E 324464 672620 A6B6BB F1E4C4 5A4744 FFC071".Split(' ');
    var pix=new Color32[w*s*4];
    var rng=new System.Random(807);
    for(int k=0;k<swatches.Length;k++){
      ColorUtility.TryParseHtmlString("#"+swatches[k],out Color albedo);
      bool metal=k==Brass||k==Gold||k==Old||k==Copper||k==Steel;
      for(int y=0;y<s;y++)for(int x=0;x<s;x++){
        float a=x/(s-1f),b=y/(s-1f),r=(float)rng.NextDouble()-.5f,l=N(4*a,5*b),d=N(22*a,19*b);
        float grain=N(a*5,b*175+l*2);
        float lum=.83f+.22f*l+.11f*d+.068f*r;
        if(k==Hide||k==Oak){
          float m=b*74+3*N(a*3,b*13)+.8f*N(a*6,b*33);
          lum=.49f+.39f*l+.23f*grain+.12f*Sin(m)+.18f*r+.18f*N(a*5,b*85);
          if(k==Hide)lum=.7f+.22f*d+.12f*grain+.16f*r;
        } else if(metal){
          lum+=.1f*grain+.05f*r+.05f*Sin(36*b)-.32f*SmoothStep(1,0,Clamp01(l*2.5f));
          if(N(x*.25f,y*.34f)>.81f)lum*=.53f;
        } else if(k==Glass||k==Night||k==Indigo){
          float q=a*.72f+b*.92f;
          lum=.34f+.43f*l+.46f*b+.35f*Exp(-Pow((q-.61f)*10,2))+.17f*Exp(-Pow((q-.76f)*43,2))+.06f*r;
        } else if(k>=Ivory&&k<=Dark)lum=1;
        else if(k==Stone)lum=.24f+.78f*l+.38f*d+.38f*r;
        var c=albedo*lum;c.a=1;
        pix[((k/8)*s+y)*w+(k%8)*s+x]=c;
      }
    }
    var atlas=new Texture2D(w,s*4,TextureFormat.RGBA32,true){name="Horology / oak, shellac, brass and enamel",filterMode=FilterMode.Trilinear,anisoLevel=4};
    atlas.SetPixels32(pix);atlas.Apply(true,true);
    lit=new Material(template){name="Tooling / satin"};
    foreach(string key in new[]{"_BaseMap","_MainTex"})if(lit.HasProperty(key)){lit.SetTexture(key,atlas);lit.SetTextureScale(key,Vector2.one);lit.SetTextureOffset(key,Vector2.zero);}
    lit.SetColor("_BaseColor",Color.white);lit.SetFloat("_Metallic",.27f);lit.SetFloat("_Smoothness",.47f);
    lit.DisableKeyword("_NORMALMAP");lit.DisableKeyword("_METALLICSPECGLOSSMAP");
    flat=new Material(highlight){name="Inlaid enamel"};
    flat.SetColor("_BaseColor",Color.white);flat.SetTexture("_BaseMap",atlas);
    if(flat.HasProperty("_MainTex"))flat.SetTexture("_MainTex",atlas);
    if(flat.HasProperty("_Surface"))flat.SetFloat("_Surface",0f);
    Debug.Log("FINISH "+lit.shader.name+" / "+flat.shader.name);
 }
}
internal sealed class Work {
 List<Vector3> p=new(),norm=new();List<Vector2> uv=new();List<int> faces=new();
 internal readonly Transform root;
 internal float units=.001f;
 internal Work(Transform parent,Vector3 position,Quaternion rotation,string name,float meter=.001f){
   root=new GameObject("Detail / "+name).transform;
   root.SetPositionAndRotation(position,rotation);root.localScale=Vector3.one*meter;root.SetParent(parent,true);
   units=meter;
 }
 internal Vector3 Point(Vector3 world)=>root.InverseTransformPoint(world);
 internal Vector3 D(Vector3 world)=>root.InverseTransformDirection(world);
 internal void Bake(bool enamel=false,int layer=0,bool shapeAfter=false){
   if(p.Count==0)return;
   Mesh m=new Mesh{name=root.name};
   if(p.Count>65534)m.indexFormat=IndexFormat.UInt32;
   m.SetVertices(p);m.SetNormals(norm);m.SetUVs(0,uv);m.SetTriangles(faces,0);
   m.RecalculateBounds();
   if(!shapeAfter)m.UploadMeshData(true);
   root.gameObject.layer=layer;
   root.gameObject.AddComponent<MeshFilter>().sharedMesh=m;
   var r=root.gameObject.AddComponent<MeshRenderer>();
   r.sharedMaterial=enamel?flat:lit;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
 }
 void Add(Vector3 a,Vector3 n,int sw,float x,float y){
   p.Add(a);norm.Add(n.normalized);
   uv.Add(new Vector2((sw%8+.04f+.92f*x)/8,(sw/8+.04f+.92f*y)/4));
 }
 void Quad(int i,int j,int k,int l){
   if(Vector3.Dot(Vector3.Cross(p[j]-p[i],p[k]-p[i]),norm[i])<0){int t=j;j=l;l=t;}
   faces.Add(i);faces.Add(j);faces.Add(k);faces.Add(i);faces.Add(k);faces.Add(l);
 }
 internal void Plate(Vector3 c,Vector3 size,int sw,float rad=1.4f,Quaternion q=default){
   if(q==default)q=Quaternion.identity;
   // Flat stock in XZ, with a rolled top lip.
   float a=size.x*.5f,b=size.z*.5f,h=size.y*.5f;
   rad=Min(rad,Min(a,b)*.94f);
   float lip=Min(rad*.55f,Min(h*.72f,1.4f));int sides=rad>1.6f?2:1;
   int rim=4*(sides+1);
   for(int z=0;z<4;z++){
     float height=z==0?-h:z==1?h-lip:z==2?h-lip*.19f:h;
     float edge=z<2?0:z==2?lip*.43f:lip;
     for(int i=0;i<rim;i++){
       int j=i/(sides+1);
       float theta=(j+i%(sides+1)/(float)sides)*PI*.5f;
       var outD=V(Cos(theta),0,Sin(theta));
       var pos=V((j==0||j==3?1:-1)*(a-rad),height,(j<2?1:-1)*(b-rad))+outD*(rad-edge);
       var n=z<2?outD:z==2?(outD+U):U;
       int s=p.Count;
       Add(c+q*pos,q*n,sw,.5f+pos.x/(2*a),.5f+pos.z/(2*b));
       if(z>0&&i>0)Quad(s-rim-1,s-rim,s,s-1);
       if(z>0&&i==rim-1)Quad(s-rim,s-2*rim+1,s-rim+1,s);
     }
   }
   for(int k=0;k<2;k++){
     int begin=p.Count;
     var up=k==0?-U:U;
     Add(c+q*up*h,q*up,sw,.5f,.5f);
     int start=k==0?begin-4*rim:begin-1-2*rim;
     if(k==0)for(int i=0;i<rim;i++){int j=start+i;p.Add(p[j]);norm.Add(q*up);uv.Add(uv[j]);}
     for(int i=0;i<rim;i++){
       int j=(k==0?begin+1:start);
       faces.Add(begin);faces.Add(j+(k==1?(i+1)%rim:i));faces.Add(j+(k==1?i:(i+1)%rim));
     }
   }
 }
 internal void Tube(Vector3 a,Vector3 b,float r,int sw,int steps=16,float bottom=-1){
   var v=b-a;float h=v.magnitude;
   if(h<.0001f)return;
   bottom=bottom<0?r:bottom;
   float l=Min(.23f*h,.10f*r);
   Revolve(a,v.normalized,sw,steps,(0,0),(bottom-l,0),(bottom,l),(r,h-l),(r-l,h),(0,h));
 }
 internal void Band(Vector3 c,Vector3 axis,float r,float hole,float h,int sw,int steps=40){
   float t=Min(.18f*(r-hole),h*.28f);
   Revolve(c-axis*h*.5f,axis,sw,steps,(hole,0),(r-t,0),(r,t),(r,h-t),(r-t,h),(hole+t,h),(hole,h-t),(hole,0));
 }
 internal void Revolve(Vector3 c,Vector3 axis,int sw,int steps,params (float r,float y)[] profile){
   steps=Clamp((steps*5+4)/8,5,30);
   axis.Normalize();
   var u=Vector3.Cross(axis,Abs(axis.y)<.9f?U:F).normalized;
   var v=Vector3.Cross(axis,u);
   for(int j=1;j<profile.Length;j++){
     var a=profile[j-1];var b=profile[j];
     for(int i=0;i<=steps;i++){
       float t=i/(float)steps;
       Vector3 dir=u*Cos(t*2*PI)+v*Sin(t*2*PI),n=(b.y-a.y)*dir+(a.r-b.r)*axis;
       int k=p.Count;
       Add(c+dir*Max(.0001f,a.r)+axis*a.y,n,sw,t,(j-1f)/(profile.Length-1));
       Add(c+dir*Max(.0001f,b.r)+axis*b.y,n,sw,t,(float)j/(profile.Length-1));
       if(i>0)Quad(k-2,k-1,k+1,k);
     }
   }
 }
 internal void Pin(Vector3 a,Vector3 axis,float r,int mat=Gold){
   var u=Vector3.Cross(axis,Abs(axis.y)<.9f?U:F).normalized;
   var t=a+axis*r*.44f;
   Tube(a-axis*.25f*r,t,r,mat,9);
   Tube(t-u*r*.65f,t+u*r*.65f,r*.09f,Ink,4);
 }
 internal void Star(Vector3 c,Vector3 axis,Vector3 right,float r,int col,int count=4){
   var up=Vector3.Cross(axis,right).normalized;
   for(int i=0;i<count*2;i++){
     Vector3 Pt(int j)=>c+(right*Cos(j*PI/count)+up*Sin(j*PI/count))*(j%2==1?r*.27f:r);
     int k=p.Count;
     Add(c,axis,col,.5f,.5f);Add(Pt(i),axis,col,.25f,.25f);Add(Pt(i+1),axis,col,.6f,.7f);
     faces.Add(k);faces.Add(k+1);faces.Add(k+2);
   }
 }
 internal void Rule(Vector3 c,Vector3 axis,Vector3 right,float radius,float thick,int count,int sw,int interval=5,float from=0,float to=360){
   for(int i=0;i<count;i++){
     var v=Quaternion.AngleAxis(Lerp(from,to,(float)i/count),axis)*right;
     Tube(c+radius*v,c+(radius-(i%interval==0?thick*8:thick*3.65f))*v,thick*.48f,sw,4);
   }
 }
}
}
