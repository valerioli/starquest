#if !STARQUEST_LEGACY_METEORS
using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace StarQuest
{
    public sealed partial class GearTownCampaign
    {
        CometStream rain;
        bool rainUnavailable, rainOn, townSparksMuted;
        Renderer[] oldShower;
        bool[] oldMute, lineMute;

        // Only hide the built-in streaks. The original impact, activation tree,
        // timing, pause/recentre and replay still belong to the campaign.
        void ShowRain(bool show)
        {
            if (rainOn == show) return;
            rainOn = show;
            if (rain != null && rain.Root) rain.Root.gameObject.SetActive(show);
            if (oldShower == null) return;
            for (int i=0; i<oldShower.Length; i++)
                if (oldShower[i]) oldShower[i].forceRenderingOff = show || oldMute[i];
        }

        void SuppressTownLines(bool hide)
        {
            if (townSparks == null || townSparksMuted == hide) return;
            if (lineMute == null || lineMute.Length != townSparks.Length)
                lineMute = new bool[townSparks.Length];
            for (int i=0; i<townSparks.Length; i++)
            {
                var line=townSparks[i];
                if (!line) continue;
                if (hide) lineMute[i]=line.forceRenderingOff;
                line.forceRenderingOff=hide || lineMute[i];
            }
            townSparksMuted=hide;
        }

        partial void MeteorStep(float dt)
        {
            if (rainUnavailable) return;
            try
            {
                if (rain == null)
                {
                    if (current != Beat.Launch && current != Beat.Asteroid && current != Beat.Victory) return;
                    if (paused || cinema.Active) return;
                    var glow=Shader.Find("StarQuest/Glow");
                    if (!glow || !glow.isSupported || !meteors || !space)
                    {
                        rainUnavailable=true;
                        Debug.LogWarning("COMET unavailable. Keeping original effects.");
                        return;
                    }
                    oldShower=meteors.GetComponentsInChildren<Renderer>(true);
                    oldMute=new bool[oldShower.Length];
                    for (int i=0; i<oldMute.Length; i++) oldMute[i]=oldShower[i].forceRenderingOff;
                    rain=new CometStream();
                    rain.Prepare(glow,transform);
                }
                if (current != Beat.Victory)
                {
                    ShowRain(false);
                    SuppressTownLines(false);
                    return;
                }
                SuppressTownLines(townEnding);
                // Reel 10 uses the town as its backdrop. Never draw moving trails
                // over the film or spend mesh/texture bandwidth behind the movie.
                if (cinema.Active || (townEnding && !CanReplay))
                {
                    ShowRain(false);
                    return;
                }
                if (paused) return;
                if (!rainOn)
                {
                    rain.Reset();
                    if (!townEnding) StartEjecta();
                    ShowRain(true);
                }
                if (townEnding && orbitalSky && RenderSettings.skybox == courtyardSky) SetTownSky(true);
                rain.Render(seatedEye,seatedForward,townEnding,reducedMotion,dt,
                    Max(0,Time.unscaledTime-stageTime));
            }
            catch (Exception failure)
            {
                rainUnavailable=true;
                MeteorDispose();
                if (townEnding && courtyardSky && RenderSettings.skybox == orbitalSky) SetTownSky(false);
                Debug.LogWarning("COMET disabled, keeping original effects. "+failure.Message);
            }
        }

        partial void MeteorDispose()
        {
            if (rain == null) return;
            ShowRain(false);
            SuppressTownLines(false);
            rain.Dispose();
            rain=null;
        }

        // All trajectories are in a seated, world-fixed frame. The eye can turn freely.
        // The moving head and the older dust occupy different positions in 3D; they
        // converge toward a common radiant and are depth-tested against the real town.
        sealed partial class CometStream
        {
            const int Distant = 2380, Mid = 475, Near = 74, Large = 18;
            const int Fine = Distant + Mid, Count = Fine + Near + Large;
            // Keep all 2,947 trajectories. Use fewer tail segments and a thin
            // horizon belt to bound additive fill on both headset displays.
            const int Slices = 4, Glints = 4, SkyBands=3, SkySides=32;
            const int Quads = Fine + (Near + Large) * (2*Slices + 1 + Glints) + SkyBands*SkySides;
            const int Map = 256;
            const MeshUpdateFlags Fast = MeshUpdateFlags.DontRecalculateBounds |
                MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontResetBoneBounds;

            [StructLayout(LayoutKind.Sequential)]
            struct Point
            {
                public Vector3 p;
                public Color32 color;
            }
            [StructLayout(LayoutKind.Sequential)]
            struct Parameter
            {
                public Vector3 normal;
                public Vector2 st;
            }
            struct Track
            {
                public Vector3 aim, velocity, side, up, tail;
                public float angleWidth, initial, phase, speed, brightness, drift, seed;
                public Color32 ion, dust;
            }
            struct Ember
            {
                public float initial, phase, rate, spread, length, width, heat;
                public Color32 tint;
            }
            public Transform Root { get; private set; }
            Texture2D atlas;
            Material material;
            Mesh mesh;
            readonly Point[] points = new Point[4*Quads];
            readonly Track[] paths = new Track[Count];
            readonly Ember[] motes = new Ember[(Near+Large)*Glints];
            float clock, age, step;
            bool skyOn;
            int at;

            public void Prepare(Shader shader, Transform owner)
            {
                Root = new GameObject("Astral crossing / ion wakes",typeof(MeshFilter),typeof(MeshRenderer)).transform;
                Root.gameObject.SetActive(false);
                Root.SetParent(owner,false);
                var renderer = Root.GetComponent<MeshRenderer>();
                renderer.allowOcclusionWhenDynamic = false;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                atlas = MakeAtlas();
                material = new Material(shader) { name = "Crossing / cold plasma and sodium", renderQueue = 3001 };
                material.SetTexture("_MainTex",atlas);
                material.SetColor("_Color",Color.white);
                material.SetFloat("_Strength", 3.25f);
                material.SetFloat("_NearFade",.26f);
                material.SetFloat("_EdgeFade",0);
                material.SetFloat("_SrcBlend", (float)BlendMode.One);
                material.SetFloat("_DstBlend", (float)BlendMode.One);
                renderer.sharedMaterial = material;
                Seed();
                mesh = Build();
                Root.GetComponent<MeshFilter>().sharedMesh = mesh;
                Debug.Log($"COMET stream prepared {Count} paths, {Quads*2} triangles, one transparent material.");
            }

            public void Dispose()
            {
                if (Root) UnityEngine.Object.Destroy(Root.gameObject);
                UnityEngine.Object.Destroy(material);
                UnityEngine.Object.Destroy(atlas);
                UnityEngine.Object.Destroy(mesh);
            }

            // Red and blue sodium/ion filaments, a narrow core for smaller objects,
            // and a soft radial coma. Linear emissive maps, filtered down at distance.
            static Texture2D MakeAtlas()
            {
                var pixels = new Color32[Map*Map];
                static byte C(float x) => (byte)Clamp(x*255f+.5f,0,255);
                static float G(float x) => 1f/(1f+x*x);
                for (int x=0; x<Map; x++)
                {
                    float u = (x+.5f)/Map;
                    float t = (u-.10f)/.90f;
                    float end = Max(0,1-t);
                    float lane = .11f*Sin(t*13f) + .045f*Sin(t*36f);
                    float jet = .24f + .18f*Sin(u*5.2f) + .08f*Sin(u*14f);
                    float ripple = .88f + .07f*Sin(56*u)+.05f*Cos(92*u);
                    for (int y=0; y<64; y++)
                    {
                        float s=(y+.5f)/32-1;
                        float edge=1-s*s;
                        float a=s*(6.8f-3.6f*t), b=t*55f;
                        float center=1/(1+a*a+b*b);
                        float trail=t<0 ? 0 : end*end*(.70f*G(a*1.6f)+.07f*G(a*.52f));
                        float line=(center*center*1.5f+.28f*center+trail)*edge*Clamp01(u*22);
                        pixels[y*Map+x]=new Color32(C(line), C(line), C(line),255);
                    }
                    for (int y=0; y<96; y++)
                    {
                        float s=(y+.5f)/48-1;
                        float edge=1-s*s;
                        float beam = (G((s-lane*.24f)*35f)*.69f + G(s*7f)*.115f +
                            G((s-jet)*38f)*.13f + G((s+jet*.7f)*38f)*.20f +
                            G((s+lane)*17f)*.15f)*edge*(1-u)*(1-u)*ripple;
                        pixels[(y+64)*Map+x]=new Color32(C(beam*(.92f-u*.68f)), C(beam*(1-u*.22f)), C(beam),255);
                    }
                    if (x>=96)
                    {
                        if(x>=240) for(int j=240;j<256;j++)
                            pixels[j*Map+x]=new Color32(255,255,255,255);
                        if(x>=224) continue;
                        float v=(x-96+.5f)/128;
                        for(int j=0;j<64;j++)
                        {
                            float s=(j+.5f)/32-1;
                            float fleck=Clamp01((.68f-s*s-18*(v-.19f)*(v-.19f))*4f);
                            fleck+=.55f*G(s*3)*Clamp01(v*10)*(1-v);
                            pixels[(j+160)*Map+x]=new Color32(C(fleck),C(fleck),C(fleck),255);
                        }
                        continue;
                    }
                    for (int y=0; y<96; y++)
                    {
                        float a=(x+.5f)/48-1,b=(y+.5f)/48-1;
                        float r2=a*a+b*b, f=Max(0,1-r2);
                        float core=Clamp01((.016f-r2)*180);
                        float corona=.23f/(1+95*r2)+.024f/(1+13*r2);
                        float glow=corona*f*f;
                        pixels[(y+160)*Map+x]=new Color32(C(core+.58f*glow),C(core+.82f*glow),C(core+glow),255);
                    }
                }
                var tex = new Texture2D(Map,Map,TextureFormat.RGBA32,true,true)
                {
                    name = "Spectral filaments / filtered radiance", filterMode=FilterMode.Trilinear,
                    wrapMode=TextureWrapMode.Clamp, anisoLevel=1
                };
                tex.SetPixels32(pixels);
                tex.Apply(true,true);
                return tex;
            }

            Mesh Build()
            {
                var m = new Mesh { name="Crossing / dynamic dust sheets" };
                m.MarkDynamic();
                var uv = new Parameter[Quads*4];
                int k=0;
                void Stamp(float x, float y)
                {
                    uv[k++] = new Parameter { normal=Vector3.forward, st=new Vector2(x/Map,y/Map) };
                }
                void Rectangle(float x,float y,float end,float top)
                {
                    Stamp(x,y); Stamp(x,top); Stamp(end,y); Stamp(end,top);
                }
                for (int i=0; i<Fine; i++) Rectangle(.5f,.7f,255.5f,63.3f);
                for (int i=Fine; i<Count; i++)
                {
                    for (int layer=0; layer<2; layer++)
                        for (int s=0; s<Slices; s++)
                            Rectangle(.5f+s*255f/Slices,64.6f,.5f+(s+1)*255f/Slices,159.4f);
                    Rectangle(.5f,160.5f,95.5f,255.5f);
                    for (int g=0; g<Glints; g++) Rectangle(96.5f,160.7f,223.5f,223.3f);
                }
                for (int s=0;s<SkyBands*SkySides;s++) Rectangle(247,247,249,249);
                var indices = new int[Quads*6];
                for (int i=0,j=0; i<Quads*4; i+=4)
                {
                    indices[j++]=i; indices[j++]=i+1; indices[j++]=i+2;
                    indices[j++]=i+2; indices[j++]=i+1; indices[j++]=i+3;
                }
                m.SetVertexBufferParams(uv.Length,
                    new VertexAttributeDescriptor(VertexAttribute.Position,VertexAttributeFormat.Float32,3,0),
                    new VertexAttributeDescriptor(VertexAttribute.Color,VertexAttributeFormat.UNorm8,4,0),
                    new VertexAttributeDescriptor(VertexAttribute.Normal,VertexAttributeFormat.Float32,3,1),
                    new VertexAttributeDescriptor(VertexAttribute.TexCoord0,VertexAttributeFormat.Float32,2,1));
                m.SetVertexBufferData(points,0,0,points.Length,0,Fast);
                m.SetVertexBufferData(uv,0,0,uv.Length,1,Fast);
                m.SetIndices(indices,MeshTopology.Triangles,0,false);
                m.bounds = new Bounds(Vector3.zero,Vector3.one*550);
                return m;
            }

            void Seed()
            {
                var rng = new System.Random(732107);
                float U() => (float)rng.NextDouble();
                float Range(float a,float b) => a+(b-a)*U();
                for (int i=0; i<Count; i++)
                {
                    bool distant=i<Distant, small=i<Fine, large=i>=Fine+Near;
                    float radius = distant ? Range(100,138) : small ? Range(75,100) :
                        large ? Range(43,54) : Range(59,74);
                    float az=Range(-PI,PI), altitude=Range(.015f,1f);
                    if (i%3==0)
                    {
                        az=Range(-1.12f,1.24f);
                        altitude=Range(.07f,.62f);
                    }
                    float p=U(), speed = distant ? Range(.13f,.21f) : small ? Range(.25f,.36f) :
                        large ? Range(.45f,.60f) : Range(.34f,.45f);
                    int lead=Count-i;
                    // A group high over the player and a pair crossing the default
                    // horizon as the last rock bursts and again as the projector lifts.
                    switch(lead)
                    {
                        case 1: az=.23f; altitude=.143f; p=.22f; speed=.49f; break;
                        case 2: az=-.40f; altitude=.30f; p=.27f; speed=.57f; break;
                        case 3: az=.54f; altitude=.40f; p=.23f; speed=.42f; break;
                        case 4: az=.06f; altitude=.98f; p=.18f; break;
                        case 5: az=-.23f; altitude=.85f; p=.44f; break;
                        case 6: az=.56f; altitude=.51f; p=.055f; speed=.32f; break;
                    }
                    float ground=Sqrt(1-altitude*altitude);
                    var center=new Vector3(Sin(az)*ground,altitude,Cos(az)*ground);
                    var d=new Vector3(-.86f,Range(-.55f,-.26f),Range(-.48f,.48f)).normalized;
                    if (lead==1 || lead==4 || lead==6)
                        d=new Vector3(-.69f,-.37f,-.59f).normalized;
                    var cross=Vector3.Cross(d,center).normalized;
                    float length = distant ? Range(.031f,.11f) : small ? Range(.087f,.245f) :
                        large ? Range(.56f,.82f) : Range(.26f,.49f);
                    float width = distant ? Range(.0021f,.005f) : small ? Range(.006f,.012f) :
                        large ? Range(.017f,.024f) : Range(.009f,.014f);
                    float power = distant ? Range(.065f,.30f) : small ? Range(.28f,.66f) : large ? 1f : .77f;
                    bool warm=(lead==2 || lead>3 && U()<.21f);
                    var tone = warm ? new Color32(255,176,98,255) :
                        (i%4==0 ? new Color32(153,210,255,255) :
                         i%4==1 ? new Color32(119,235,243,255) : new Color32(88,174,255,255));
                    paths[i]=new Track {
                        aim=center*radius, velocity=d*radius, tail=d*(-radius*length),
                        side=cross*(width*radius), up=Vector3.Cross(center,cross)*(width*radius),
                        angleWidth=width, initial=p, phase=p, speed=speed, brightness=power,
                        ion=tone, dust=warm ? new Color32(255,126,49,255) : new Color32(210,205,176,255),
                        drift=Range(.78f,1.22f), seed=U()
                    };
                }
                // Independent ejection times and speed keep fragments from lining
                // up into dotted curves as the camera watches a passing nucleus.
                for (int i=0; i<motes.Length; i++)
                    motes[i]=new Ember {
                        phase=U(), rate=Range(.31f,.93f), spread=Range(-8.4f,8.4f),
                        length=Range(.012f,.039f), width=Range(.052f,.11f), heat=Range(.34f,.78f),
                        tint=U()<.37f ? new Color32(255,160,73,255) : new Color32(133,205,255,255)
                    };
                for (int i=0;i<motes.Length;i++) motes[i].initial=motes[i].phase;
            }

            public void Reset()
            {
                age=clock=0;
                for (int i=0;i<Count;i++) paths[i].phase=paths[i].initial;
                for (int i=0;i<motes.Length;i++) motes[i].phase=motes[i].initial;
            }

            // The town skyline blends the orbital star map into a faint, amber horizon
            // behind the real rooftops. The geometry is updated only on entry and exit.
            void Dusk(bool town)
            {
                if (town==skyOn) return;
                skyOn=town;
                at=points.Length-SkySides*SkyBands*4;
                if(!town) { Array.Clear(points,at,points.Length-at); return; }
                const float height=.145f;
                Color32 Light(int band,float az)
                {
                    if (band==0 || band==SkyBands) return new Color32(0,0,0,0);
                    float a=band*height-.145f;
                    float warm=1f/(1+65*a*a);
                    float blue=1f/(1+8*(a-.16f)*(a-.16f));
                    float f=1+.15f*Sin(az*5)+.09f*Cos(az*8);
                    return new Color32((byte)((33*warm+4*blue)*f),(byte)((13*warm+8*blue)*f),
                        (byte)((6*warm+17*blue)*f),46);
                }
                for (int s=0; s<SkySides; s++)
                {
                    float a=2*PI*s/SkySides,b=2*PI*(s+1)/SkySides;
                    for (int j=0; j<SkyBands; j++)
                    {
                        float h=j*height-.145f;
                        points[at++]=new Point{ p=new Vector3(Sin(a),h,Cos(a))*144f,color=Light(j,a) };
                        points[at++]=new Point{ p=new Vector3(Sin(b),h,Cos(b))*144f,color=Light(j,b) };
                        points[at++]=new Point{ p=new Vector3(Sin(a),h+height,Cos(a))*144f,color=Light(j+1,a) };
                        points[at++]=new Point{ p=new Vector3(Sin(b),h+height,Cos(b))*144f,color=Light(j+1,b) };
                    }
                }
            }

            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color32 col)
            {
                points[at++]=new Point { p=a,color=col };
                points[at++]=new Point { p=b,color=col };
                points[at++]=new Point { p=c,color=col };
                points[at++]=new Point { p=d,color=col };
            }

            void Wake(Vector3 pos,Vector3 tail,Vector3 side,Color32 color,float spread,float bend,Vector3 arc)
            {
                Vector3 prev=pos-side,next=pos+side;
                for (int j=1; j<=Slices; j++)
                {
                    float u=(float)j/Slices;
                    Vector3 mid=pos+tail*u+side*(bend*u*u)+arc*(u*(1-u));
                    Vector3 span=side*(1+spread*u);
                    Quad(prev,next,mid-span,mid+span,color);
                    prev=mid-span; next=mid+span;
                }
            }

            public void Render(Vector3 eye,Vector3 forward,bool town,bool calm,float dt,float hitAge)
            {
                // One seated frame, never a per-eye billboard or a head-locked dome.
                // Use the same origin as the Earth and the actual contact on recenter.
                Root.SetPositionAndRotation(eye,Quaternion.LookRotation(forward));
                Dusk(town);
                float dtSafe=Clamp(dt,0,.08f);
                step=dtSafe*(calm ? .30f : 1f);
                // Keep all phases bounded over long stays. Head turns require no
                // respawning or re-projection, including behind and above the seat.
                clock+=step;
                if(clock>=2*PI/1.92f)clock-=2*PI/1.92f;
                age=Min(1,age+dtSafe);
                if(!town){RenderEjecta(hitAge,calm);return;}
                float wave=calm ? .94f : .91f+.09f*Cos(clock*1.92f-.9f);
                float level=(calm ? .72f : 1f)*wave*
                    (.24f+.76f*SmoothStep(0,1,age*3.9f));
                at=0;
                for (int i=0; i<Count; i++)
                {
                    ref var path=ref paths[i];
                    float phase=path.phase+path.speed*step;
                    if(phase>=1)phase-=1;
                    path.phase=phase;
                    float live=Min(1,Min(phase,1-phase)*7.4f);
                    Vector3 head=path.aim+path.velocity*(phase-.5f);
                    float opacity=level*path.brightness*live*live*(3-2*live)*Clamp01(head.y*.17f);
                    Trace(i,head,path.tail,path.side,path.up,opacity);
                }
                mesh.SetVertexBufferData(points,0,0,points.Length,0,Fast);
            }
            void Trace(int i, Vector3 head,Vector3 tail,Vector3 span,Vector3 normal,float opacity,
                       Vector3 arc=default,bool leading=false)
            {
                    ref var path=ref paths[i];
                    Color32 ion=path.ion;
                    if(leading)ion=i%3==1?new Color32(179,232,255,255):new Color32(255,190,88,255);
                    ion.a=(byte)(opacity*255);
                    if (i<Fine)
                    {
                        Vector3 a=head-tail*.10f,b=head+tail*.90f;
                        Quad(a-span,a+span,b-span,b+span,ion);
                        return;
                    }
                    Color32 dust=path.dust;
                    dust.a=(byte)(opacity*87);
                    Wake(head,tail,span,ion,1.86f,.82f*path.drift,arc);
                    Wake(head,tail*.78f,span*.93f,dust,4.20f,-4.82f*path.drift,arc*.62f);
                    Vector3 across=span*1.62f, vertical=normal*1.62f;
                    Color32 nucleus=new Color32(215,240,255,(byte)(opacity*255));
                    Quad(head-vertical-across,head-vertical+across,head+vertical-across,head+vertical+across,nucleus);
                    for (int n=0; n<Glints; n++)
                    {
                        ref var ember=ref motes[(i-Fine)*Glints+n];
                        ember.phase+=step*ember.rate;
                        if(ember.phase>=1)ember.phase-=1;
                        float q=path.seed+ember.phase;
                        if(q>=1)q-=1;
                        float u=.65f*q, fan=ember.spread*path.drift;
                        Vector3 dustHead=head+tail*u+span*(u*fan*(1+.55f*u))+arc*(u*(1-u));
                        Vector3 tip=span*(ember.width*(1-.56f*q));
                        Vector3 end=dustHead+(tail+span*(fan*(1+1.1f*u)))*ember.length;
                        Color32 tint=ember.tint;
                        tint.a=(byte)(opacity*ember.heat*SmoothStep(0,1,6*q)*(1-q)*(1-q)*202);
                        Quad(dustHead-tip,dustHead+tip,end-tip,end+tip,tint);
                    }
            }
        }
    }
}
#endif
