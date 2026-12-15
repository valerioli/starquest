using System;
using UnityEngine;

namespace StarQuest
{
    public sealed partial class GearTownCampaign
    {
        const string speakerFolder="StarQuestDialogue/";
        readonly SpeakerPose[,] speakerCast=new SpeakerPose[5,2];
        readonly GearTownConversation[] speakerPairs=new GearTownConversation[5];
        SpeakerColour speakerGuide, speakerStall;
        SpeakerFace speakerChef;
        AudioSource speakerCook, speakerLive;
        AudioClip speakerClip, speakerOriginalB, speakerGreetB;
        ResourceRequest loadMechanic,loadKeeper,loadPhotographer;
        GearTownConversation.CaptionLine speakerLine;
        bool speakerEnabled;
        float speakerLiveAge;
        int speakerViseme;

        static string SpeakerLead(int site) => site switch
        {
            1 => "Rafael", 2 => "Sebastian", 3 => "Clockmaker", 4 => "Photographer", _ => null
        };

        static string SpeakerRole(Beat beat) => beat switch
        {
            Beat.EnterA => "Warning",
            Beat.Inspect or Beat.ReturnA or Beat.FitBridge => "Rafael",
            Beat.EnterB or Beat.Align or Beat.Key or Beat.Flag or Beat.ReturnB or Beat.OpenHatch
                or Beat.Wedge or Beat.CloseHatch => "Sebastian",
            Beat.EnterC or Beat.Dock or Beat.Calibrate => "Clockmaker",
            Beat.Photo or Beat.ReturnD or Beat.Lens or Beat.Focus => "Photographer",
            Beat.Launch or Beat.Victory => "Ines", _ => null
        };

        static string SpeakerLabel(string role) => role switch
        {
            "Warning"=>"紧急电报", "Rafael"=>"桥工拉斐尔", "Ines"=>"伊内斯",
            "Sebastian"=>"机械师塞巴", "WeatherClerk"=>"刻度员佩尔",
            "Clockmaker"=>"钟表匠", "WeatherBookkeeper"=>"记录员",
            "Photographer"=>"照相师", "Luz"=>"露兹", "Wu"=>"吴师傅", _=>"居民"
        };

        void SeatWorkshops()
        {
            var west=speakerPairs[2]; var east=speakerPairs[3];
            if (!west || !east) return;
            AudioSource Source(GearTownConversation pair,string model)
            {
                var entry=pair.transform.Find(model);
                return entry ? entry.GetComponent<AudioSource>() : null;
            }
            var mechanic=Source(west,"Sebastian");
            var clerk=Source(west,"WeatherClerk");
            var optics=Source(east,"Clockmaker");
            var keeper=Source(east,"WeatherBookkeeper");
            if(!mechanic||!clerk||!optics||!keeper)return;
            // The blue-hatted elder plays the low tenor at the clock bench.
            // The white-haired woman takes the west gallery's gauge readings.
            // Swap models once, before Start; preserve all four original voice marks.
            Vector3 westMark=clerk.transform.localPosition,eastMark=optics.transform.localPosition;
            clerk.transform.SetParent(east.transform,false); clerk.transform.localPosition=eastMark;
            optics.transform.SetParent(west.transform,false); optics.transform.localPosition=westMark;
            west.SeatPair(mechanic,optics); east.SeatPair(clerk,keeper);
        }

        partial void DialogueSetup()
        {
            if (!voice || !score || voice.gameObject == score.gameObject || conversations == null) return;
            speakerGuide=voice.gameObject.AddComponent<SpeakerColour>();
            foreach (var pair in conversations)
            {
                if(!pair)continue;
                int site=NearestResidentStation(pair.transform.position);
                if (site<1||site>4) continue;
                speakerPairs[site]=pair;
            }
            SeatWorkshops();
            for(int site=1;site<=4;site++)
            {
                var pair=speakerPairs[site];
                if(!pair)continue;
                foreach (var src in pair.GetComponentsInChildren<AudioSource>(true))
                {
                    bool first=site==3 ? src.name!="WeatherBookkeeper" : src.name==SpeakerLead(site);
                    speakerCast[site,first?0:1]=new SpeakerPose(src,site,first);
                }
            }
            // Restore spoken greetings from this game's existing cast. Swap at
            // the normal *first* optional exchange, never queue additional lines.
            if (speakerPairs[2])
            {
                speakerOriginalB=speakerPairs[2].OriginalFirst;
                loadMechanic=Resources.LoadAsync<AudioClip>(speakerFolder+"GreetSebastian");
            }
            if (speakerPairs[3]) loadKeeper=Resources.LoadAsync<AudioClip>(speakerFolder+"ResidentAsh2");
            if (speakerPairs[4]) loadPhotographer=Resources.LoadAsync<AudioClip>(speakerFolder+"GreetPhotographer");
            if (livingTown && livingTown.CookStand)
            {
                speakerCook=livingTown.CookStand.GetComponent<AudioSource>();
                if (speakerCook)
                {
                    speakerChef=new SpeakerFace(speakerCook.transform,"QuietNoodleCook");
                    // Even on an unknown rig, never fall back to a whole-body BakeMesh.
                    livingTown.PreviewMouth=true;
                    speakerStall=speakerCook.gameObject.AddComponent<SpeakerColour>();
                    speakerStall.SetVoice("Wu",false);
                }
            }
            speakerEnabled=true;
            Debug.Log($"SPEAKER SETUP isolated={voice.gameObject!=score.gameObject} cook={speakerCook!=null} sources={speakerPairs.Length-1}");
        }

        // Only inspect a finished request. Missing optional clips leave the
        // authored conversation intact and never stall a frame or queue speech.
        void ReadGreetings()
        {
            if(loadMechanic!=null && loadMechanic.isDone)
            {
                speakerGreetB=loadMechanic.asset as AudioClip;loadMechanic=null;
            }
            if(loadKeeper!=null && loadKeeper.isDone)
            {
                speakerPairs[3].ReplaceSecond(loadKeeper.asset as AudioClip,GearTownConversation.ReadCaption("ResidentAsh2"));
                loadKeeper=null;
            }
            if(loadPhotographer!=null && loadPhotographer.isDone)
            {
                speakerPairs[4].ReplaceFirst(loadPhotographer.asset as AudioClip,GearTownConversation.ReadCaption("GreetPhotographer"));
                loadPhotographer=null;
            }
        }

        partial void DialogueStartVoice()
        {
            if (!speakerEnabled) return;
            string role=SpeakerRole(current);
            speakerGuide.SetVoice(role, Place(current)==0 && role!="Warning");
            // Leave the headset stereo mix and the original spatial sources untouched.
            if (speakerPairs[2] && current is Beat.Align or Beat.Key)
            {
                var clip=current==Beat.Align ? speakerGreetB : speakerOriginalB;
                if(clip) speakerPairs[2].ReplaceFirst(clip,GearTownConversation.ReadCaption(clip.name));
            }
        }

        void TrackSpokenLine(AudioSource active)
        {
            var clip=active ? active.clip : null;
            if (speakerLive!=active || speakerClip!=clip)
            {
                speakerLive=active; speakerClip=clip;
                speakerLine=clip ? GearTownConversation.ReadLine(clip.name) : null;
                speakerLiveAge=0;
            }
            if (!clip) { speakerViseme=0; return; }
            speakerLiveAge=(float)active.timeSamples/Math.Max(1,clip.frequency);
            int ms=(int)(speakerLiveAge*1000);
            var cues=speakerLine?.mouth;
            speakerViseme=0;
            if (cues != null)
            {
                int lo=0, hi=cues.Length;
                while (lo<hi)
                {
                    int k=(lo+hi)>>1;
                    if(cues[k].ms<=ms) lo=k+1;
                    else hi=k;
                }
                if (lo>0) speakerViseme=cues[lo-1].shape;
            }
        }

        partial void DialogueStep(float dt)
        {
            if (!speakerEnabled || view==null || cinema==null) return;
            ReadGreetings();
            bool quiet=cinema.Active || paused || fadeStart>=0 || clockwork!=null;
            int site=Place(current);
            bool street=site>0&&site<5;
            AudioSource active=null;
            SpeakerPose actor=null;
            if (!quiet && voice.isPlaying)
            {
                active=voice;
                if (street && SpeakerRole(current)==SpeakerLead(site)) actor=speakerCast[site,0];
            }
            else if (!quiet && speakerCook && speakerCook.isPlaying)
            {
                active=speakerCook;
            }
            else if (!quiet && street && speakerPairs[site] && speakerPairs[site].Speaking)
            {
                for(int n=0;n<2;n++)
                {
                    var candidate=speakerCast[site,n];
                    if(candidate==null || !candidate.speech.isPlaying)continue;
                    actor=candidate; active=candidate.speech; break;
                }
            }
            TrackSpokenLine(active);
            speakerChef?.Play(active && active==speakerCook ? speakerViseme switch{0=>0,1=>1,4=>.49f,_=>.25f}:0);
            for(int s=1;s<=4;s++)
            for(int n=0;n<2;n++)
            {
                var pose=speakerCast[s,n];
                if (pose==null) continue;
                if (s!=site) { pose.Leave(); continue; }
                pose.Act(this,actor==pose,false,speakerViseme,
                    speakerLiveAge,Mathf.Clamp(dt,.002f,.08f));
            }
        }

        // The campaign feeds this string to its existing binocular world caption.
        // Derive the speaker from the live source, even before the first LateUpdate.
        string priorText, priorPerson, priorLine;
        partial void DialogueCaption(ref string value)
        {
            if (!speakerEnabled || string.IsNullOrEmpty(value) || paused || cinema.Active) return;
            string id=null;
            if (voice && voice.isPlaying) id=SpeakerRole(current);
            else if(speakerCook && speakerCook.isPlaying) return; // Stall owns this label.
            else
            {
                int s=Place(current);
                if(s>0 && s<5)
                    for(int n=0;n<2;n++)
                    {
                        var who=speakerCast[s,n];
                        if(who!=null && who.speech && who.speech.isPlaying){id=who.identity;break;}
                    }
            }
            if(id==null)return;
            if(value!=priorText || id!=priorPerson)
            {
                priorText=value;priorPerson=id;
                priorLine=SpeakerLabel(id)+" · "+value;
            }
            value=priorLine;
        }

        partial void DialogueDispose()
        {
            speakerEnabled=false;
            foreach (var pose in speakerCast) pose?.Dispose();
            if (speakerGuide) Destroy(speakerGuide);
            if (speakerStall) Destroy(speakerStall);
            speakerChef?.Dispose();
            SpeakerFace.ReleaseSurface();
        }
    }
}
