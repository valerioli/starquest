using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;
using static StarQuest.Finishes;
namespace StarQuest {
 public sealed partial class GearTownCampaign {
    partial void MeteorSetup();
    partial void MeteorStep(float dt);
    partial void MeteorGui();
    partial void MeteorDispose();
    partial void CometHit(Vector3 origin);
    partial void DialogueSetup();
    partial void DialogueStep(float dt);
    partial void DialogueGui();
    partial void DialogueDispose();
    partial void DialogueStartVoice();
    partial void DialogueOwnCaption(ref bool owned);
    partial void DialogueCaption(ref string value);

    Quaternion BenchFacing=>Quaternion.LookRotation(seatedForward,Vector3.up);
    readonly List<(Renderer surface,Material original,Material finish)> negatives=new();
    Beat? stationMounted;
    bool artFault;
    static Beat Station(Beat label)=>label switch{
       Beat.ReturnA=>Beat.Inspect,
       Beat.Key or Beat.Flag or Beat.ReturnB=>Beat.Align,
       Beat.ReturnD=>Beat.Photo,
       Beat.EnterC=>Beat.CloseHatch,
       _=>label
    };
    void ChangePicoStation(Beat next,bool fresh){
       if(fresh || stationMounted!=Station(next))UnmountPicoArt();
    }
    void UnmountPicoArt(){
       serviceBail=serviceTray=serviceSignal=null;
       foreach(var film in negatives){
          if(film.surface)film.surface.sharedMaterial=film.original;
          if(film.finish)Destroy(film.finish);
       }
       negatives.Clear();
       ExitStation();stationMounted=null;
    }
    void InitPicoArt(){
       DialogueSetup();MeteorSetup();
       if(!desktop)SetupPassage();
    }
    void ResetPicoArt(){
       UnmountPicoArt();ResetNight();flight=0;
    }
    void DisposePicoArt(){
       UnmountPicoArt();
       if(strokes)Destroy(strokes.gameObject);
       if(nightPanel)Destroy(nightPanel.gameObject);
       MeteorDispose();DialogueDispose();
       if(lit){
          var t=lit.GetTexture("_BaseMap");
          if(t && t.name=="Horology / oak, shellac, brass and enamel")Destroy(t);
          Destroy(lit);lit=null;
       }
       if(flat){Destroy(flat);flat=null;}
    }
    void PicoArtFrame(){
       float dt=Min(Time.unscaledDeltaTime,.1f);
       if(!artFault && !paused && !surveyOpen && clockwork==null && !cinema.Active && (fadeStart<0 || pending==current)){
          try{
             if(stationMounted!=Station(current)){
                UnmountPicoArt();
                if(current!=Beat.Victory){
                    BeginInstruments();DressStation(current);
                }
                stationMounted=Station(current);
                int tris=0;
                foreach(var p in tools)if(p&&p.TryGetComponent<MeshFilter>(out var f)&&f.sharedMesh)
                   tris+=(int)(f.sharedMesh.GetIndexCount(0)/3);
                Debug.Log($"PICO WORKSHOP {current} meshes={tools.Count} tris={tris} facing={BenchFacing.eulerAngles.y:F1}");
             }
             RefreshBrake();
          }catch(Exception error){
             UnmountPicoArt();artFault=true;
             Debug.LogWarning($"PICO WORKSHOP restored original surfaces {current}: {error}");
          }
       }
       MeteorStep(dt);DialogueStep(dt);
       StepPassage(dt);DrawNight(dt);
    }

    // Two brass end caps in the existing world-space tag mesh. They use the
    // original tracking, text extent, alpha, eye position and depth test.
    Renderer[] partCaps;
    void Inlay(Transform label,float alpha){
       if(label!=partGlass || !label || !captionShape)return;
       if(partCaps==null){
           partCaps=new Renderer[2];
           for(int i=0;i<2;i++){
              var obj=new GameObject("Brass ferrule",typeof(MeshFilter),typeof(MeshRenderer));
              var tr=obj.transform;tr.SetParent(label,false);tr.localScale=new Vector3(.011f,.63f,1);
              tr.localPosition=new Vector3((i==0?-1:1)*.486f,0,-.0005f);
              obj.GetComponent<MeshFilter>().sharedMesh=captionShape;
              var r=partCaps[i]=obj.GetComponent<MeshRenderer>();r.sharedMaterial=labelGlass;
              r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;
           }
       }
       foreach(var cap in partCaps){
           cap.gameObject.layer=label.gameObject.layer;
           Tint(cap,new Color(1,.73f,.31f,.96f*alpha));
       }
    }

    // World geometry travels through both eyes at a common depth. Neither the
    // head pose nor either projection matrix is modified. Keep the centre clear.
    RushField strokes;
    int flight;
    float strokeAge;
    static int TransitSign(Beat b)=>b switch{
       Beat.EnterB or Beat.EnterC or Beat.EnterD=>1,
       Beat.ReturnA or Beat.ReturnB or Beat.ReturnD or Beat.Launch=>-1,
       _=>0
    };
    void PrepareTransit(Beat b){flight=reducedMotion?0:TransitSign(b);}
    void SetupPassage(){
        var o=new GameObject("Star trails / binocular",typeof(RectTransform),typeof(Canvas),typeof(CanvasRenderer),typeof(RushField));
        var rect=o.GetComponent<RectTransform>();
        rect.SetParent(view.transform,false);rect.sizeDelta=new Vector2(1080,1080);
        rect.localPosition=Vector3.forward*.88f;rect.localScale=Vector3.one*.0023f;
        var canvas=o.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;canvas.sortingOrder=999;
        strokes=o.GetComponent<RushField>();strokes.raycastTarget=false;strokes.enabled=false;
    }
    void StepPassage(float dt){
        if(!strokes)return;
        bool committed=fadeStart>=0;
        int sign=committed?flight:lampHeld?TransitSign(current):0;
        float level=0;
        if(sign!=0&&!paused&&!cinema.Active&&!surveyOpen&&!reducedMotion){
           if(committed){
              float elapsed=Time.unscaledTime-fadeStart;
              level=1-SmoothStep(0,1,InverseLerp(.06f,.29f,elapsed));
              if(vrFade&&vrFade.enabled){
                 float a=vrFade.color.a;
                 vrFade.color=new Color(.58f,.636f,.655f,a);
              }
           }else level=.84f*SmoothStep(0,1,InverseLerp(LampChargeSeconds-.39f,LampChargeSeconds,chargeSeconds));
        }
        if(level<=.005f){strokes.enabled=false;return;}
        strokeAge+=Min(dt,.033f)*(.4f+.58f*level);
        strokes.enabled=true;strokes.Step(strokeAge,.75f*level,sign);
    }
 }
}
