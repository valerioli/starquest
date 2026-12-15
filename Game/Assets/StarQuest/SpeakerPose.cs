using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarQuest
{
    public sealed partial class GearTownCampaign
    {
        // Work only below the resident's Armature. The original transform, its
        // spatial source and the conversation's attention tests never move.
        sealed class SpeakerPose
        {
            sealed class Joint
            {
                internal readonly Transform t;
                Vector3 before, after;
                Quaternion initial, result;
                bool changed;
                internal Joint(Transform target) { t = target; }
                internal void Restore()
                {
                    if (!changed || !t) return;
                    // The legacy idle clip may have keyed either channel since LateUpdate.
                    if (t.localPosition == after) t.localPosition = before;
                    if (t.localRotation == result) t.localRotation = initial;
                    changed = false;
                }
                internal void Start()
                {
                    Restore();
                    if (!t) return;
                    before = t.localPosition; initial = t.localRotation;
                }
                internal void End()
                {
                    if (!t) return;
                    after = t.localPosition; result = t.localRotation;
                    changed = true;
                }
                internal void Rotate(Vector3 axis,float angle)
                {
                    if (t) t.rotation = Quaternion.AngleAxis(angle, axis) * t.rotation;
                }
            }

            readonly Joint rig, head, chest, arm, fore, elbow;
            readonly Joint[] joints;
            readonly Transform left, right, hips;
            readonly int station;
            readonly bool lead;
            internal readonly string role;
            internal readonly string identity;
            internal readonly AudioSource speech;
            internal readonly SpeakerColour colour;
            internal Vector3 Eyes => left && right ? (left.position + right.position) * .5f : speech.transform.position + Vector3.up * 1.27f;
            internal float Open { get; private set; }
            internal float Nod { get; private set; }
            SpeakerFace face;
            float emphasis;
            bool set;
            Vector3 offset;
            Quaternion turn;

            internal SpeakerPose(AudioSource source, int site, bool first)
            {
                speech=source; station=site; lead=first; role=source.name;
                identity=first?SpeakerLead(site):site==2?"WeatherClerk":role;
                colour=source.gameObject.AddComponent<SpeakerColour>();
                colour.SetVoice(identity,false);
                // Retain the original headset three-dimensional source and distances.
                speech.dopplerLevel=0;
                var all=source.GetComponentsInChildren<Transform>(true);
                Transform Get(string name) => Array.Find(all,b => b.name == name);
                left=Get("Left_Eye");right=Get("Right_Eye");hips=Get("Hips");
                joints=new[]{rig=new Joint(Get("Armature")), head=new Joint(Get("Head")),
                    chest=new Joint(Get("Chest")), arm=new Joint(Get("Right_UpperArm")),
                    fore=new Joint(Get("Right_LowerArm")), elbow=new Joint(Get("Left_LowerArm")),
                    new Joint(Get("Left_UpperLeg")),new Joint(Get("Left_LowerLeg")),new Joint(Get("Left_Foot")),
                    new Joint(Get("Right_UpperLeg")),new Joint(Get("Right_LowerLeg")),new Joint(Get("Right_Foot"))};
            }

            internal void Leave()
            {
                if (!set) return;
                foreach (var j in joints) j.Restore();
                face?.Play(0);
                set=false; Open=emphasis=Nod=0;
            }

            void SetMark(GearTownCampaign game)
            {
                Vector3 forward=game.seatedForward, side=Vector3.Cross(Vector3.up,forward).normalized;
                // A has a steep sightline. Bend over the recessed canal workbench.
                var mark=station switch
                {
                    1 => lead ? new Vector3(.42f,-.207f,1.21f) : new Vector3(.946f,-.185f,1.36f),
                    2 => lead ? new Vector3(.425f,.195f,1.30f) : new Vector3(.925f,.082f,1.59f),
                    3 => lead ? new Vector3(.116f,.103f,1.425f) : new Vector3(.692f,.138f,1.46f),
                    _ => lead ? new Vector3(.526f,.063f,1.27f) : new Vector3(1.146f,.15f,1.536f)
                };
                var target=game.seatedEye + side*mark.x + Vector3.up*mark.y + forward*mark.z;
                var facing=Vector3.Cross(right.position-left.position,Vector3.up).normalized;
                if(Vector3.Dot(facing,Eyes-head.t.position)<0) facing=-facing;
                var toward=Vector3.ProjectOnPlane(game.seatedEye-target,Vector3.up).normalized;
                var rotation=Quaternion.AngleAxis(lead ? 6 : 12,Vector3.up)*Quaternion.FromToRotation(facing,toward);
                turn=Quaternion.Inverse(game.city.rotation)*rotation*game.city.rotation;
                var delta=target-(rig.t.position+rotation*(Eyes-rig.t.position));
                offset=game.city.InverseTransformVector(delta);
                face??=new SpeakerFace(speech.transform,role);
                set=true;
            }

            void BendKnee(int first,Vector3 facing,float rise)
            {
                var thigh=joints[first].t;
                var shin=joints[first+1].t;
                var foot=joints[first+2].t;
                if(!thigh || !shin || !foot || rise<.003f)return;
                var flat=foot.rotation;
                var ankle=foot.position+Vector3.up*rise;
                var reach=ankle-thigh.position;
                float a=(shin.position-thigh.position).magnitude;
                float b=(foot.position-shin.position).magnitude;
                float d=Mathf.Clamp(reach.magnitude,Mathf.Abs(a-b)+.0001f,a+b-.0001f);
                float along=(a*a-b*b+d*d)/(2f*d);
                var bend=Vector3.ProjectOnPlane(facing,reach).normalized*Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
                var knee=reach.normalized*along+bend;
                thigh.rotation=Quaternion.FromToRotation(shin.position-thigh.position,knee)*thigh.rotation;
                shin.rotation=Quaternion.FromToRotation(foot.position-shin.position,ankle-shin.position)*shin.rotation;
                foot.rotation=flat;
            }

            internal void Act(GearTownCampaign game, bool speaking, bool reply, int shape, float seconds, float dt)
            {
                if (!rig.t || !left || !right || !head.t || !hips || !speech.gameObject.activeInHierarchy) return;
                foreach(var j in joints) j.Start();
                if (!set) SetMark(game);
                rig.t.position+=game.city.TransformVector(offset);
                rig.t.rotation=game.city.rotation*turn*Quaternion.Inverse(game.city.rotation)*rig.t.rotation;
                var facing=Vector3.Cross(right.position-left.position,Vector3.up).normalized;
                if(Vector3.Dot(facing,Eyes-head.t.position)<0)facing=-facing;
                var side=Vector3.Cross(Vector3.up,facing);
                // Keep feet planted when the two workers lean over the low south bench.
                if(station==1)
                {
                    float rise=-game.city.TransformVector(offset).y;
                    BendKnee(6,facing,rise);
                    BendKnee(9,facing,rise);
                }
                // Land on the syllable nearest the actual playback cursor. Shape
                // 0 is silence, 21 is closed lips (p/b/m).
                float h=shape switch{0 or 21=>0f,1 or 2 or 9 or 11=>.29f,4 or 5 or 6=>.14f,16 or 18=>.072f,_=>.127f};
                Open=speaking?Mathf.Lerp(Open,h,1f-Mathf.Exp(-42*dt)):0;
                face?.Play(Open/.29f);
                emphasis=Mathf.MoveTowards(emphasis,speaking||reply?1:0,dt*4.1f);
                float weight=game.reducedMotion ? 0 : emphasis;
                float beat=seconds*(role=="Clockmaker"?2.96f:role=="Sebastian"?5.1f:3.94f);
                float accent=(.5f+.5f*Mathf.Sin(beat-.65f))*weight;
                float offer=weight*(.46f+.54f*Mathf.Sin(beat*.67f));
                chest.Rotate(side,(station==1?12f:1f)+3f*accent);
                chest.Rotate(Vector3.up,weight*3.1f);
                Nod=accent*4f+weight*Open*8;
                head.Rotate(side,(station==1?-25f:-4f)+Nod);
                head.Rotate(Vector3.up,(lead?-6f:-12f)+weight*Mathf.Sin(beat*.46f)*5f);
                head.Rotate(facing,weight*Mathf.Sin(beat*.6f)*2.6f);
                arm.Rotate(facing,-7f*weight);
                arm.Rotate(side,-(role=="Clockmaker"?13f:23f)*offer);
                fore.Rotate(side,-(role=="Sebastian"?56f:43f)*Mathf.Max(offer,weight*.53f));
                elbow.Rotate(side,-10f*accent);
                foreach(var j in joints)j.End();
            }

            internal void Dispose()
            {
                Leave();
                face?.Dispose();face=null;
                if(colour) Destroy(colour);
            }
        }

    }
}
