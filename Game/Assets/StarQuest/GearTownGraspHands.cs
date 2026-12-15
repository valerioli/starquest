using System;
using System.Collections.Generic;
using UnityEngine;

namespace StarQuest
{
    public sealed partial class GearTownCampaign
    {
        DesktopGraspHand leftDisplay, rightDisplay;
        bool useLeftGrip;
        bool pointerPositionsReady, pointingLeft;
        Vector2 leftPointer, rightPointer;

        void SelectGraspHand(bool leftPressed, bool rightPressed, bool leftTracked, bool rightTracked)
        {
            // Ownership lasts until the operating hand releases or loses tracking. A
            // second hand resting on the same handle cannot drive its motion or release it.
            if (held != null || lampHeld || valveHeld) return;
            if (leftPressed && !rightPressed) useLeftGrip = true;
            else if (rightPressed) useLeftGrip = false;
            else if (!rightTracked && leftTracked) useLeftGrip = true;
            else if (!leftTracked && rightTracked) useLeftGrip = false;
        }

        Vector3 DesktopRestPalm(bool left) => view.transform.TransformPoint(
            new Vector3(left ? -.265f : .265f, -.144f, .61f));

        void CreateDesktopGraspHands()
        {
            foreach (Renderer surface in desktopHand.GetComponentsInChildren<Renderer>(true))
                surface.enabled = false;
            var skin = new Material(Resources.Load<Shader>("StarQuestDesktopSkin"));
            leftDisplay = new DesktopGraspHand(transform, true, skin);
            rightDisplay = new DesktopGraspHand(transform, false, skin);
        }

        void LateUpdate()
        {
            if(started) PicoArtFrame();
            if (leftDisplay == null) return;
            bool visible = !cinema.Active && !paused && !surveyOpen && clockwork == null && fadeStart < 0
                && current != Beat.Victory;
            bool grasping = held != null || lampHeld || valveHeld;
            Vector3 grip = Vector3.zero;
            if (held != null)
            {
                Target(out _, out var handle, out _);
                if (handle != null) grip = handle.position;
                if (IsTurn(current))
                    grip = held.position + Vector3.ProjectOnPlane(turnOffset, view.transform.forward).normalized*TurnRadius(current);
            }
            else if (lampHeld) grip = lampGrip.position;
            else if (valveHeld) grip = livingTown.ValveGrip.position;
            Draw(leftDisplay, true);
            Draw(rightDisplay, false);

            void Draw(DesktopGraspHand hand, bool left)
            {
                bool holding = grasping && left == useLeftGrip;
                bool receiver = IsTransit(current) && left != useLeftGrip && palmRing.enabled;
                bool resting = !holding && !receiver;
                Vector3 point = holding ? grip : receiver ? DesktopRestPalm(left) :
                    view.ViewportToWorldPoint(new Vector3(left ? .12f : .88f, .20f, .34f));
                if (!grasping && !receiver && pointerPositionsReady && left == pointingLeft)
                {
                    Target(out _, out var target, out _);
                    if (IsTransit(current) || current == Beat.Dock) target = lampGrip;
                    if (target != null)
                    {
                        Ray ray = view.ScreenPointToRay(left ? leftPointer : rightPointer);
                        float distance = Vector3.Dot(target.position-ray.origin, ray.direction);
                        Vector3 contact = ray.GetPoint(distance);
                        if (distance > 0f && (contact-target.position).sqrMagnitude < .0036f)
                        {
                            point = Vector3.Lerp(point,contact,.70f);
                            resting = false;
                        }
                    }
                }
                float scale = 1f;
                if (resting && Place(current) == 0)
                {
                    // The parked hand lies between the eye and the foreground roofs.
                    // Move every vertex toward the eye equally to preserve its projection.
                    scale = .105f / .34f;
                    point = view.transform.position + (point - view.transform.position) * scale;
                }
                hand.Show(view.transform, visible, holding, point, scale);
            }
        }

        // The desktop view uses the same PICO hand geometry as tracking. Its FBX has
        // no tracking behaviour, so independent pointer poses never override XR joints.
        sealed class DesktopGraspHand
        {
            readonly Transform root, wrist, palm, indexTip, thumbTip;
            readonly bool left;
            readonly Quaternion modelAxes;
            readonly Vector3 fullScale;
            readonly Transform[] fingers;
            readonly Quaternion[] open, closed;
            internal Vector3 Thumb => thumbTip.position;
            internal Vector3 Index => indexTip.position;

            internal DesktopGraspHand(Transform parent, bool left, Material material)
            {
                this.left = left;
                string side = left ? "left" : "right";
                var mesh = Resources.Load<GameObject>("StarQuestHands/Hand_" + (left ? "L" : "R"));
                if (mesh == null) throw new InvalidOperationException("Missing PICO desktop hand geometry: " + side);
                root = Instantiate(mesh, parent, false).transform;
                root.name = "Desktop articulated " + side + " hand";
                if (material != null)
                    foreach (var renderer in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                        renderer.sharedMaterial = material;
                var bones = root.GetComponentsInChildren<Transform>(true);
                Transform Bone(string name) => Array.Find(bones, t => t.name.Equals(side+"_"+name, StringComparison.OrdinalIgnoreCase));
                wrist = Bone("wrist");
                palm = Bone("palm");
                indexTip = Bone("index_tip");
                thumbTip = Bone("thumb_tip");
                var middleTip = Bone("middle_tip");
                var index = Bone("index_proximal");
                Vector3 forward = (Bone("middle_proximal").position-wrist.position).normalized;
                Vector3 thumbSide = (index.position-Bone("little_proximal").position).normalized;
                modelAxes = Quaternion.Inverse(root.rotation) * Quaternion.LookRotation(forward, thumbSide);
                float length = Vector3.Distance(wrist.position,middleTip.position);
                root.localScale *= .090f/Mathf.Max(.001f,length);
                fullScale = root.localScale;
                var joints = new List<Transform>();
                foreach (string finger in new[] {"thumb", "index", "middle", "ring", "little"})
                {
                    Transform tip = Bone(finger+"_tip"), stop = Bone(finger == "thumb" ? "thumb_metacarpal" : finger+"_proximal");
                    for (var j=tip.parent; j != null; j=j.parent)
                    {
                        joints.Add(j);
                        if (j == stop) break;
                    }
                }
                fingers = joints.ToArray();
                open = Array.ConvertAll(fingers, j => j.localRotation);
                Vector3 inward = Vector3.Cross(thumbSide,forward).normalized;
                if (Vector3.Dot(inward,Bone("thumb_proximal").position-index.position)<0) inward=-inward;
                void Fold(string finger, float a, float b, float c)
                {
                    Transform first=Bone(finger+"_proximal"), second=Bone(finger+"_intermediate"),
                        third=Bone(finger+"_distal"), end=Bone(finger+"_tip");
                    Vector3 along=Vector3.ProjectOnPlane(end.position-first.position,inward).normalized;
                    void Flex(Transform joint, Transform child, float degrees)
                    {
                        float angle=degrees*Mathf.Deg2Rad;
                        Vector3 wanted=along*Mathf.Cos(angle)+inward*Mathf.Sin(angle);
                        joint.rotation=Quaternion.FromToRotation(child.position-joint.position,wanted)*joint.rotation;
                    }
                    Flex(first,second,a);
                    Flex(second,third,b);
                    Flex(third,end,c);
                }
                Fold("index", 28f, 78f, 125f);
                Vector3 thumbContact = indexTip.position + (thumbSide*.70f + inward*.71f)*.0081f;
                Curl(thumbTip,Bone("thumb_metacarpal"),thumbContact);
                foreach (string name in new[] {"middle","ring","little"})
                    Fold(name, 74f, 126f, 163f);
                closed = Array.ConvertAll(fingers, j => j.localRotation);
                root.gameObject.SetActive(false);
            }

            static void Curl(Transform tip, Transform baseJoint, Vector3 target)
            {
                for (int step=0; step<12; step++)
                {
                    for (var joint=tip.parent; joint != null; joint=joint.parent)
                    {
                        Quaternion turn = Quaternion.FromToRotation(tip.position-joint.position,target-joint.position);
                        joint.rotation = Quaternion.RotateTowards(Quaternion.identity,turn,26f) * joint.rotation;
                        if (joint == baseJoint) break;
                    }
                }
            }

            internal void Show(Transform eye, bool visible, bool holding, Vector3 point, float scale)
            {
                if (root.gameObject.activeSelf != visible) root.gameObject.SetActive(visible);
                if (!visible) return;
                root.localScale = fullScale * scale;
                float towardCenter = left ? 1f : -1f;
                Vector3 direction = holding ? eye.up*.80f + eye.right*towardCenter*.35f + eye.forward*.24f
                    : eye.forward*.50f + eye.right*towardCenter*.66f + eye.up*.52f;
                Vector3 thumbSide = holding ? eye.right*towardCenter*.41f-eye.forward*.84f-eye.up*.16f :
                    eye.right*towardCenter;
                Quaternion facing = Quaternion.LookRotation(direction, thumbSide);
                root.rotation = facing * Quaternion.Inverse(modelAxes);
                for (int i=0;i<fingers.Length;i++)
                    fingers[i].localRotation = holding ? closed[i] : open[i];
                Vector3 anchor = holding ? (indexTip.position + thumbTip.position)*.5f : palm.position;
                root.position += point-anchor;
            }
        }
    }
}
