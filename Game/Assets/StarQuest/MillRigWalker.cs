using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace StarQuest
{
    // Skeletal locomotion for the cast's shared Tripo skeleton: walk (or run), idle and turn clips blended in a small
    // Playables mixer, root motion off. The walk plays at the rate that keeps planted feet still for the actual ground
    // speed (stride measured from the clip at build time). Gestures are layered after the clips in world space:
    // the right arm points at a target, both hands can hold a handle, the head follows someone, and an alarm tips
    // the head and neck back toward the sky, settling once the cue ends.
    [RequireComponent(typeof(Animator))]
    public sealed class MillRigWalker : MonoBehaviour
    {
        [SerializeField] private AnimationClip walk, idle, turn;
        [SerializeField] private float strideSpeed = 1f;       // ground speed (parent units/s) of the walk at rate 1
        [SerializeField] private Transform head, neck, leftUpperArm, leftHand, leftForearm, rightUpperArm, rightHand;
        [SerializeField] private float phase;
        [SerializeField] private Transform handleLeft, handleRight;
        [SerializeField] Transform[] workFingers;
        [SerializeField] Quaternion[] neutralFingers;
        [SerializeField] bool hasWorkingArm;
        Transform workTarget;
        static readonly Vector3 PalmOffset = new Vector3(0,.046f,-.010f);

        private PlayableGraph graph;
        private AnimationMixerPlayable mixer;
        private AnimationClipPlayable walking, idling, turning;
        AnimationScriptPlayable workArm;
        private float walkWeight, turnWeight, lookWeight, gestureWeight, followWeight;

        public float Speed { get; set; }
        public bool Turning { get; set; }
        public bool LookUp { get; set; }
        public bool Gesture { get; set; }
        public Transform PointAt { get; set; }
        public Transform Follow { get; set; }
        public float StrideSpeed => strideSpeed;
        internal Transform WorkingHand => leftHand;
        internal Vector3 WorkingPalm => leftHand.TransformPoint(PalmOffset);

        public void Configure(AnimationClip walkClip, AnimationClip idleClip, AnimationClip turnClip, float stride, float startPhase)
        {
            walk = walkClip; idle = idleClip; turn = turnClip; strideSpeed = Mathf.Max(stride, 1e-4f); phase = startPhase;
            var bones = GetComponentsInChildren<Transform>(true);
            Transform Bone(string name) => System.Array.Find(bones, bone => bone.name == name);
            head = Bone("Head"); neck = Bone("Neck");
            leftUpperArm = Bone("Left_UpperArm"); leftHand = Bone("Left_Hand");
            leftForearm = Bone("Left_LowerArm") ?? Bone("Left_ForeArm") ?? leftHand?.parent;
            var fingers=new[] { Bone("Left_IndexProximal"), Bone("Left_MiddleProximal"),
                Bone("Left_RingProximal"), Bone("Left_PinkyProximal") };
            workFingers = fingers;
            neutralFingers = System.Array.ConvertAll(fingers,bone => bone == null ? Quaternion.identity : bone.localRotation);
            rightUpperArm = Bone("Right_UpperArm"); rightHand = Bone("Right_Hand");
        }

        // Hands on a handle (the costermonger's barrow).
        public void Hold(Transform left, Transform right) { handleLeft = left; handleRight = right; }
        internal void ReachWork(Transform target) => workTarget = target;

        public bool EnableWorkingArm()
        {
            hasWorkingArm = leftForearm != null && leftUpperArm != null && leftHand != null &&
                leftForearm.IsChildOf(leftUpperArm) && leftHand.IsChildOf(leftForearm);
            if (!hasWorkingArm) return false;
            foreach (var skin in GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                skin.updateWhenOffscreen = true;
                skin.forceMatrixRecalculationPerRender = true;
            }
            return true;
        }

        private void OnEnable()
        {
            if (walk == null || idle == null)
                return;
            var animator = GetComponent<Animator>();
            animator.runtimeAnimatorController = null;
            animator.applyRootMotion = false;
            animator.cullingMode = hasWorkingArm ? AnimatorCullingMode.AlwaysAnimate : AnimatorCullingMode.CullUpdateTransforms;
            graph = PlayableGraph.Create(name + " locomotion");
            graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            var output = AnimationPlayableOutput.Create(graph, "Rig", animator);
            mixer = AnimationMixerPlayable.Create(graph, 3);
            walking = AnimationClipPlayable.Create(graph, walk);
            idling = AnimationClipPlayable.Create(graph, idle);
            turning = AnimationClipPlayable.Create(graph, turn != null ? turn : idle);
            walking.SetApplyFootIK(false);
            walking.SetTime(phase * walk.length);
            idling.SetTime(phase * idle.length);
            graph.Connect(walking, 0, mixer, 0);
            graph.Connect(idling, 0, mixer, 1);
            graph.Connect(turning, 0, mixer, 2);
            output.SetSourcePlayable(mixer);
            workArm=default;
            if (hasWorkingArm)
            {
                var job = new WorkArmJob
                {
                    shoulder=animator.BindStreamTransform(leftUpperArm), elbow=animator.BindStreamTransform(leftForearm),
                    hand=animator.BindStreamTransform(leftHand),
                    first=Finger(animator,0), second=Finger(animator,1), third=Finger(animator,2), fourth=Finger(animator,3)
                };
                workArm=AnimationScriptPlayable.Create(graph, job, 1);
                graph.Connect(mixer,0,workArm,0);
                workArm.SetInputWeight(0,1f);
                output.SetSourcePlayable(workArm);
            }
            Blend();
            graph.Play();
        }

        private void OnDisable()
        {
            if (graph.IsValid())
                graph.Destroy();
        }

        private void Update()
        {
            if (!graph.IsValid())
                return;
            float dt = Time.deltaTime;
            // Short stops blend toward idle; walking resumes in step.
            walkWeight = Mathf.MoveTowards(walkWeight, Speed > .001f ? 1f : 0f, dt * 3f);
            turnWeight = Mathf.MoveTowards(turnWeight, Turning ? 1f : 0f, dt * 3f);
            lookWeight = Mathf.MoveTowards(lookWeight, LookUp ? 1f : 0f, dt * 1.5f);
            gestureWeight = Mathf.MoveTowards(gestureWeight, Gesture ? 1f : 0f, dt * 2.5f);
            followWeight = Mathf.MoveTowards(followWeight, Follow != null ? 1f : 0f, dt * 2f);
            // Stride sync: cadence follows the ground speed (a slow tick while blending out so a step finishes).
            walking.SetSpeed(Mathf.Max(Speed / strideSpeed, walkWeight > 0f && Speed <= .001f ? .35f : 0f));
            Blend();
            if (workArm.IsValid()) UpdateWorkArm();
        }

        WorkFinger Finger(Animator animator,int index) => workFingers[index] == null ? default :
            new WorkFinger { bone=animator.BindStreamTransform(workFingers[index]),
                closed=neutralFingers[index]*Quaternion.AngleAxis(-49f,Vector3.right) };

        void UpdateWorkArm()
        {
            var job=workArm.GetJobData<WorkArmJob>();
            job.active=workTarget != null;
            if (job.active)
            {
                Vector3 shaft=workTarget.forward;
                job.orientation=Quaternion.LookRotation(workTarget.up,shaft);
                job.wrist=workTarget.position - job.orientation*Vector3.Scale(PalmOffset,leftHand.lossyScale);
                job.side=-transform.right;
            }
            workArm.SetJobData(job);
        }

        private void Blend()
        {
            float turnShare = turnWeight * (1f - walkWeight);
            mixer.SetInputWeight(0, walkWeight);
            mixer.SetInputWeight(1, Mathf.Max(0f, 1f - walkWeight - turnShare));
            mixer.SetInputWeight(2, turnShare);
        }

        private static void Aim(Transform upper, Transform hand, Vector3 target, float weight, float maxTurn = 180f)
        {
            if (upper == null || hand == null || weight <= .001f)
                return;
            Vector3 current = hand.position - upper.position, wanted = target - upper.position;
            if (current.sqrMagnitude < 1e-8f || wanted.sqrMagnitude < 1e-8f)
                return;
            Quaternion delta = Quaternion.RotateTowards(Quaternion.identity, Quaternion.FromToRotation(current, wanted), maxTurn);
            upper.rotation = Quaternion.Slerp(Quaternion.identity, delta, weight) * upper.rotation;
        }

        private Vector3 DialogueTarget()
        {
            Vector3 shoulder = rightUpperArm != null ? rightUpperArm.position : transform.position;
            // Side/rear targets must not pull the right arm across the torso.
            Vector3 direction = PointAt != null
                ? Vector3.ProjectOnPlane(PointAt.position - shoulder, Vector3.up) : Vector3.zero;
            Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            if (direction.sqrMagnitude > 1e-8f && Vector3.Angle(forward, direction) <= 60f)
                return PointAt.position;
            float scale = Mathf.Abs(transform.lossyScale.y);
            return shoulder + transform.forward * .4f * scale + Vector3.up * .25f * scale;
        }

        struct WorkFinger
        {
            public TransformStreamHandle bone;
            public Quaternion closed;
            public void Curl(AnimationStream stream)
            {
                if (bone.IsValid(stream)) bone.SetLocalRotation(stream,closed);
            }
        }

        struct WorkArmJob : IAnimationJob
        {
            public TransformStreamHandle shoulder, elbow, hand;
            public WorkFinger first, second, third, fourth;
            public Vector3 wrist, side;
            public Quaternion orientation;
            public bool active;

            public void ProcessRootMotion(AnimationStream stream) { }

            public void ProcessAnimation(AnimationStream stream)
            {
                if (!active || !shoulder.IsValid(stream) || !elbow.IsValid(stream) || !hand.IsValid(stream)) return;
                Vector3 origin=shoulder.GetPosition(stream);
                Vector3 joint=elbow.GetPosition(stream);
                Vector3 upper=joint-origin;
                Vector3 forearm=hand.GetPosition(stream)-joint;
                Vector3 target=wrist-origin;
                float distance=target.magnitude;
                float a=upper.magnitude,b=forearm.magnitude;
                if (distance < 1e-5f || a < 1e-5f || b < 1e-5f) return;
                Vector3 direction=target/distance;
                float reach=Mathf.Clamp(distance,Mathf.Abs(a-b)+.001f*(a+b),.999f*(a+b));
                float forward=(a*a+reach*reach-b*b)/(2f*reach);
                Vector3 bend=Vector3.ProjectOnPlane(upper+a*(side*.30f-Vector3.up*.42f),direction).normalized;
                if (bend.sqrMagnitude < .01f) bend=Vector3.ProjectOnPlane(side,direction).normalized;
                Vector3 elbowGoal=direction*forward+bend*Mathf.Sqrt(Mathf.Max(0,a*a-forward*forward));
                Quaternion swing=Quaternion.FromToRotation(upper,elbowGoal);
                Quaternion elbowWorld=elbow.GetRotation(stream);
                shoulder.SetRotation(stream,swing*shoulder.GetRotation(stream));
                Quaternion flex=Quaternion.FromToRotation(swing*forearm,direction*reach-elbowGoal);
                elbow.SetRotation(stream,flex*swing*elbowWorld);
                hand.SetRotation(stream,orientation);
                first.Curl(stream);
                second.Curl(stream);
                third.Curl(stream);
                fourth.Curl(stream);
            }
        }

        private void LateUpdate()
        {
            if (!graph.IsValid())
                return;
            Vector3 right = transform.right, up = Vector3.up;
            // Alarm: neck and head tip back toward the sky.
            if (lookWeight > .001f)
            {
                if (neck != null) neck.rotation = Quaternion.AngleAxis(-16f * lookWeight, right) * neck.rotation;
                if (head != null) head.rotation = Quaternion.AngleAxis(-22f * lookWeight, right) * head.rotation;
            }
            // Listening: the head turns (within a natural range) toward whoever it follows.
            if (followWeight > .001f && Follow != null && head != null)
            {
                Vector3 to = Vector3.ProjectOnPlane(Follow.position - head.position, up);
                float yaw = Mathf.Clamp(Vector3.SignedAngle(Vector3.ProjectOnPlane(transform.forward, up), to, up), -55f, 55f);
                head.rotation = Quaternion.AngleAxis(yaw * followWeight, up) * head.rotation;
            }
            // Hands on the handle while pushing.
            if (handleLeft != null)
                Aim(leftUpperArm, leftHand, handleLeft.position, 1f);
            if (handleRight != null)
                Aim(rightUpperArm, rightHand, handleRight.position, 1f);
            // Dialogue gesture: the right arm indicates the target (or a raised open hand without one).
            if (gestureWeight > .001f)
            {
                Vector3 target = DialogueTarget();
                Aim(rightUpperArm, rightHand, target, gestureWeight * .85f, 30f);
            }
        }
    }
}
