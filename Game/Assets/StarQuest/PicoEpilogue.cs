using UnityEngine;
using static UnityEngine.Mathf;
namespace StarQuest {
 public sealed partial class GearTownCampaign {
    bool WatchingNight=>current==Beat.Victory && townEnding && CanReplay;
    Transform nightPanel,nightPlate;
    TextMesh[] nightRows;
    static readonly string[] NightPlaces={"南台","西廊","东廊","北市"};
    static readonly float[] NightYaw={160f,144f,-152f,-141f};
    Vector3 NightForward=>Quaternion.AngleAxis(-NightYaw[nightStop],Vector3.up)*seatedForward;
    int nightStop,nightFocus,nightPaint;
    bool nightArmed,nightHeld,nightPlaced;
    float nightAge,nightHover;
    PauseAim nightPointer;
    const float NightStart=6.2f,NightFull=7.55f;
    void ClearNightInput(){
       nightPointer=PauseAim.None;nightHover=0;nightArmed=nightHeld=false;nightFocus=0;
    }
    void ResetNight(){
       nightStop=0;nightAge=0;nightPlaced=false;nightPaint=0;ClearNightInput();
       if(nightPanel)nightPanel.gameObject.SetActive(false);
    }
    void PlaceNight(){
       // Follow the calibrated seat, never the instant eye ray. A deliberate
       // recenter can move the seat, but looking around cannot move the menu.
       var anchor=seatedEye+(seatedForward-Vector3.up*.21f).normalized*.60f;
       nightPanel.SetPositionAndRotation(anchor,Quaternion.LookRotation(anchor-seatedEye,Vector3.up));
    }
    void MakeNight(){
       nightPanel=new GameObject("After hours / four stops").transform;
       nightPanel.SetParent(transform,false);
       nightRows=new TextMesh[5];
       for(int i=0;i<5;i++){
           var row=nightRows[i]=new GameObject("Night / choice "+i).AddComponent<TextMesh>();
           row.transform.SetParent(nightPanel,false);
           row.transform.localPosition=new Vector3(0,.082f-i*.041f,0);
           row.font=MillChineseFont.Face;
           row.GetComponent<MeshRenderer>().sharedMaterial=row.font.material;
           row.anchor=TextAnchor.MiddleCenter;row.fontSize=48;row.characterSize=.004f;
       }
       nightPlate=MakeLabelGlass(nightRows[0]);
       nightPlate.SetParent(nightPanel,false);
       nightPlate.localPosition=new Vector3(0,0,.004f);
       nightPlate.localScale=new Vector3(.286f,.217f,1);
       PlaceNight();
    }
    int NightHit(Ray ray)=>MenuRowAt(nightPanel,ray,.041f,4,.136f);
    bool SelectNight(ActionFrame f){
       if(!WatchingNight||paused||surveyOpen||f.Recenter||deferredRecenter||!Application.isFocused||
          applicationSuspended||!nightPanel||nightAge<NightFull||!nightPanel.gameObject.activeInHierarchy){
           ClearNightInput();return false;
       }
       var pointer=f.MenuRay?PauseAim.Controller:f.Desktop?PauseAim.Mouse:f.PausePointer;
       bool tracked=f.MenuRay||(f.Desktop?f.Tracked:f.MenuRightTracked);
       bool heldNow=f.MenuRay||f.Desktop?f.Held:f.MenuRightHeld;
       bool down=f.MenuRay ? heldNow&&!nightHeld : f.Desktop?f.Press:f.MenuRightPressed;
       nightHeld=heldNow;
       if(!tracked||pointer==PauseAim.None||pointer!=nightPointer){
           nightArmed=false;nightHover=0;nightFocus=0;nightPointer=pointer;
           return false;
       }
       int row=NightHit(f.Cursor);
       if(row!=nightFocus){nightHover=0;nightFocus=row;nightArmed=false;}
       if(row==0){nightArmed=false;return false;}
       if(!heldNow&&!down){
          nightHover+=Min(.05f,Time.unscaledDeltaTime);
          if(nightHover>=.16f)nightArmed=true;
       }
       if(!down)return false;
       bool confirm=nightArmed;nightArmed=false;nightHover=0;
       if(!confirm)return false;
       ClearNightInput();
       if(row<=2){
           nightStop=(nightStop+(row==1?3:1))%4;
           Layout();
           Debug.Log("PICO STARGAZE stop="+nightStop);
       }else if(row==3)return true;
       else if(row==4){Debug.Log("PICO STARGAZE exit confirmed");Application.Quit();}
       return false;
    }
    void DrawNight(float dt){
       if(!WatchingNight||paused||surveyOpen){
          if(nightPanel&&nightPanel.gameObject.activeSelf)nightPanel.gameObject.SetActive(false);
          return;
       }
       if(!nightPlaced){nightPlaced=true;Layout();}
       nightAge+=dt;
       if(nightAge<NightStart)return;
       if(!nightPanel)MakeNight();
       if(!nightPanel.gameObject.activeSelf)nightPanel.gameObject.SetActive(true);
       PlaceNight();
       float alpha=SmoothStep(0,1,InverseLerp(NightStart,NightFull,nightAge));
       int code=1+nightStop*1000+(int)nightPointer*100+nightFocus*2+(nightArmed?1:0);
       if(alpha==1 && nightPaint==code)return;
       nightPaint=alpha==1?code:0;
       Tint(nightPlate.GetComponent<Renderer>(),new Color(.009f,.043f,.057f,.92f*alpha));
       for(int i=0;i<5;i++){
          var row=nightRows[i];bool hover=i!=0&&i==nightFocus;
          string text=i switch{
            0=>NightPlaces[nightStop]+(desktop?"  ·  移入后点击":nightPointer==PauseAim.Controller?"  ·  指向后扣扳机":nightPointer==PauseAim.Eye?"  ·  注视后右手捏合":"  ·  转头对准，右手捏合"),
            1=>"上一站   "+NightPlaces[(nightStop+3)%4],
            2=>"下一站   "+NightPlaces[(nightStop+1)%4],
            3=>"再玩一次",_=>"结束游戏"
          };
          row.text=hover&&nightArmed?"「 "+text+" 」":text;
          row.color=i==0?new Color(.88f,.79f,.55f,alpha):hover?new Color(1,.87f,.43f,alpha):new Color(.90f,.96f,.92f,alpha);
          var size=row.GetComponent<Renderer>().localBounds.size;
          if(size.y>.0001f)row.transform.localScale=Vector3.one*Min((i==0?.0125f:.0155f)/size.y,.26f/Max(.0001f,size.x));
       }
    }
 }
}
