using System;
using UnityEngine;

namespace StarQuest
{
    [DefaultExecutionOrder(50)]
    public sealed class GearTownLife : MonoBehaviour
    {
        [Serializable]
        public sealed class Resident
        {
            public Transform body;
            public MillRigWalker rig;
            public Vector3[] route;
            public float speed, delay;
            public int bridgeGate = -1, bridgeExit = -1;

            [NonSerialized] public int next, direction;
            [NonSerialized] public float wait, movingSpeed;
            [NonSerialized] public bool waitingAtBridge, crossed;
        }

        [SerializeField] Resident[] residents;
        [SerializeField] Transform bridgeCenter, stallCenter, valve, valveGrip, giantValve, giantGrip, bowl, stirPoint;
        [SerializeField] MillRigWalker cook;
        [SerializeField] Resident kitchenRoute;
        [SerializeField] Collider[] shopMasonry;
        [SerializeField] Transform spoon, soupInCup;
        [SerializeField] LineRenderer pour;
        [SerializeField] ParticleSystem steam;
        [SerializeField] Renderer[] bridgeSignals;
        [SerializeField] Renderer valveSignal;
        [SerializeField] Light kitchenLight;
        [SerializeField] AudioSource stallSound;
        [SerializeField] AudioClip cookRequest, cookThanks;

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        MaterialPropertyBlock signal;
        float stirTime, ladleRoll;
        bool requested, thanksPending, bridgeOpen;
        string caption;
        MillDialogueMouth dialogueMouth;
        GearTownConversation.CaptionLine spokenLine;
        int mouthIndex;
        Vector3 ladleTarget;
        bool tippingLadle, loggedServe;
        MillServingMesh servingMesh;
        float nextServingSample;

        internal Transform BridgeCenter => bridgeCenter;
        internal Transform ValveGrip => valveGrip;
        internal Transform GiantGrip => giantGrip;
        internal Transform StallCenter => stallCenter;
        internal Vector3 ValveAxis => -valve.parent.right;
        internal bool SteamOpen { get; private set; }
        internal int Waiting { get; private set; }
        internal int Crossed { get; private set; }
        internal bool Speaking => stallSound.isPlaying;
        internal string Caption => caption;
        internal bool CookServing { get; private set; }
        internal bool CupFilled => soupInCup.gameObject.activeSelf;
        internal Transform CookStand => kitchenRoute.body;
        internal bool QuietShift {get;set;}
        internal Transform LeadWalker { get; private set; }
        internal Transform BridgeResident => residents[0].body;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        internal MillRigWalker CookRig => cook;
        internal Transform HeldLadle => spoon;
        internal Vector3[] VisibleServingVertices(SkinnedMeshRenderer skin) => servingMesh?.VisibleVerticesFor(skin);
#endif

        public void Configure(Resident[] cast, Transform center, Renderer[] signals, Transform shutoff,
            Transform grip, Renderer indicator, Transform pot, Transform ladleTarget, MillRigWalker cookRig,
            ParticleSystem vapor, AudioSource voice, AudioClip request, AudioClip thanks,
            Transform shopFocus, Transform largeControl, Transform largeGrip, Collider[] screens, Resident chefRoute,
            Transform ladle, Transform cupSurface, LineRenderer liquid)
        {
            residents = cast;
            bridgeCenter = center;
            bridgeSignals = signals;
            valve = shutoff;
            valveGrip = grip;
            valveSignal = indicator;
            bowl = pot;
            stirPoint = ladleTarget;
            cook = cookRig;
            steam = vapor;
            stallSound = voice;
            cookRequest = request;
            cookThanks = thanks;
            stallCenter = shopFocus;
            giantValve = largeControl;
            giantGrip = largeGrip;
            shopMasonry = screens;
            kitchenRoute = chefRoute;
            spoon = ladle;
            soupInCup = cupSurface;
            pour = liquid;
            kitchenLight = shopFocus.parent.GetComponentInChildren<Light>(true);
        }

        internal void ResetTown()
        {
            LeadWalker = null;
            bridgeOpen = true;
            SetBridgeOpen(false);
            Waiting = Crossed = 0;
            foreach (var person in residents) ResetResident(person);
            ResetResident(kitchenRoute);
            SteamOpen = thanksPending = requested = false;
            stirTime = 0f;
            stallSound.Stop();
            dialogueMouth?.SetShape(0);
            steam.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            cook.Hold(null, null);
            cook.ReachWork(null);
            spoon.gameObject.SetActive(false);
            soupInCup.gameObject.SetActive(false);
            pour.enabled = CookServing = false;
            tippingLadle=false;
            loggedServe=false;
            nextServingSample=0;
            servingMesh?.Restore();
            SetValve(0f);
        }

        static void ResetResident(Resident person)
        {
            person.next = person.direction = 1;
            person.wait = person.delay;
            person.movingSpeed = 0f;
            person.waitingAtBridge = person.crossed = false;
            person.body.SetLocalPositionAndRotation(person.route[0],
                Quaternion.LookRotation(person.route[1] - person.route[0]));
            person.rig.Speed = 0;
            person.rig.Gesture = false;
            person.rig.LookUp = false;
            person.rig.Turning = false;
            person.rig.PointAt = null;
        }

        internal void SetBridgeOpen(bool open)
        {
            if (bridgeOpen == open) return;
            bridgeOpen = open;
            foreach (var lamp in bridgeSignals) Tint(lamp, open ? new Color(.24f, .94f, .48f) : new Color(1f, .34f, .10f));
        }

        internal void Advance(float dt, bool stallNearby, bool voiceBusy)
        {
            Waiting = Crossed = 0;
            foreach (var person in residents)
            {
                AdvanceResident(person, dt);
                if (person.waitingAtBridge) Waiting++;
                if (person.crossed) Crossed++;
            }

            int servingPoint = kitchenRoute.route.Length - 1;
            bool atStove = kitchenRoute.body.localPosition == kitchenRoute.route[servingPoint];
            if (!SteamOpen || !atStove) AdvanceResident(kitchenRoute, dt);
            else
            {
                cook.Speed = 0;
                cook.Turning = false;
                kitchenRoute.body.localRotation = Quaternion.RotateTowards(kitchenRoute.body.localRotation,
                    Quaternion.Euler(0,-8f,0),dt*240f);
            }
            kitchenLight.enabled = true;
            float scale = kitchenRoute.body.lossyScale.y;
            kitchenLight.range = 2.65f * scale;
            kitchenLight.intensity = (SteamOpen ? 1.70f : 1.25f) * scale * scale;

            if (!stallNearby) stallSound.Stop();
            else if (!voiceBusy && !stallSound.isPlaying)
            {
                if (thanksPending)
                {
                    thanksPending = false;
                    Speak(cookThanks);
                }
                else if (!requested && !SteamOpen)
                {
                    requested = true;
                    Speak(cookRequest);
                }
            }
            AnimateSpeech();

            if (!SteamOpen || !atStove) return;
            stirTime = (stirTime + dt) % 4.9f;
            float serving = Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.08f,2.32f,stirTime))
                * (1f - Mathf.SmoothStep(0,1,Mathf.InverseLerp(3.46f,4.77f,stirTime)));
            Vector3 pot = bowl.localPosition;
            Vector3 cup = soupInCup.localPosition;
            float stir = Mathf.Sin(stirTime*4.1f)*.047f*(1f-serving);
            // Finish over the projecting shelf. Keep the wrist on the window side of the cook's sleeve.
            Vector3 palm = Vector3.Lerp(pot + new Vector3(-.225f,.282f,-.036f),
                cup + new Vector3(-.088f,.354f,-.138f),serving) + new Vector3(stir,.071f*Mathf.Sin(Mathf.PI*serving),0);
            ladleTarget = Vector3.Lerp(pot + new Vector3(stir,.124f,.001f),cup + Vector3.up*.167f,serving);
            float tilt = Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(1.93f,2.37f,stirTime)) *
                (1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(3.33f,3.86f,stirTime)));
            ladleRoll = Mathf.Lerp(-6f,-54f,tilt);
            stirPoint.SetLocalPositionAndRotation(palm,Quaternion.LookRotation(ladleTarget-palm) *
                Quaternion.AngleAxis(ladleRoll,Vector3.forward));
            tippingLadle = stirTime >= 2.32f && stirTime <= 3.46f;
            if (!spoon.gameObject.activeSelf) spoon.gameObject.SetActive(true);
            cook.ReachWork(stirPoint);
        }

        void LateUpdate()
        {
            if (!SteamOpen || !spoon.gameObject.activeSelf || cook.WorkingHand == null) return;
            if (Time.unscaledTime < nextServingSample) return;
            nextServingSample=Time.unscaledTime+.030f;
            if (servingMesh == null)
            {
                var skin=cook.GetComponentInChildren<SkinnedMeshRenderer>();
                if (skin != null && skin.sharedMesh.isReadable) servingMesh=new MillServingMesh(skin);
            }
            if (servingMesh?.CanSample == true) servingMesh.Sample();
            Vector3 grip = spoon.parent.InverseTransformPoint(cook.WorkingPalm);
            Vector3 towardBowl = ladleTarget-grip;
            if (towardBowl.sqrMagnitude < .0001f) return;
            var angle = Quaternion.LookRotation(towardBowl,Vector3.up);
            spoon.SetLocalPositionAndRotation(grip,angle*Quaternion.AngleAxis(ladleRoll,Vector3.forward));
            Vector3 scoop = grip + angle*Vector3.forward*.258f;
            Vector3 cup = soupInCup.localPosition;
            float horizontalError=Vector2.Distance(new Vector2(scoop.x,scoop.z),new Vector2(cup.x,cup.z));
            CookServing = tippingLadle && scoop.y > cup.y + .048f && horizontalError < .103f;
            pour.enabled = CookServing;
            if (CookServing)
            {
                if (!soupInCup.gameObject.activeSelf) soupInCup.gameObject.SetActive(true);
                if (!loggedServe)
                {
                    loggedServe=true;
                    Debug.Log($"STARQUEST LADLE PASS: grip error {Vector3.Distance(grip,stirPoint.localPosition):F3}m; " +
                        $"spout {scoop.y-cup.y:F3}m above the bowl, horizontal distance {horizontalError:F3}m.");
                }
                pour.widthMultiplier=.017f*spoon.lossyScale.y;
                Vector3 rim = cup+Vector3.up*.003f;
                pour.SetPosition(0,scoop);
                pour.SetPosition(1,Vector3.Lerp(scoop,rim,.52f)+Vector3.right*(Mathf.Sin(stirTime*28f)*.009f));
                pour.SetPosition(2,rim);
            }
        }

        void AdvanceResident(Resident person, float dt)
        {
            if (person.waitingAtBridge)
            {
                person.rig.Gesture = !bridgeOpen && Mathf.Repeat(Time.time + person.delay, 4.6f) < 1.5f;
                person.rig.PointAt = bridgeCenter;
                person.rig.Speed = 0f;
                if (!bridgeOpen) return;
                person.waitingAtBridge = false;
                person.wait = .18f + person.delay * .20f;
            }
            person.rig.Gesture = false;
            person.rig.PointAt = null;
            if (!QuietShift && bridgeOpen && LeadWalker && person==residents[1] && person.body!=LeadWalker &&
                person.direction>0 && !person.crossed && person.next<=person.bridgeGate+7 &&
                (person.body.localPosition-LeadWalker.localPosition).sqrMagnitude < 19f){
                person.rig.Gesture=true;person.rig.PointAt=LeadWalker;
            }
            if (person.wait > 0)
            {
                person.wait -= dt;
                person.rig.Speed = 0f;
                return;
            }

            Vector3 position = person.body.localPosition;
            Vector3 target = person.route[person.next];
            Vector3 facing = Vector3.ProjectOnPlane(target - position, Vector3.up);
            float angle = 0;
            if (facing.sqrMagnitude > .00001f)
            {
                var heading = Quaternion.LookRotation(facing);
                angle = Quaternion.Angle(person.body.localRotation, heading);
                person.body.localRotation = Quaternion.RotateTowards(person.body.localRotation, heading, dt * 260f);
            }
            person.rig.Turning = angle > 50f;
            person.movingSpeed = Mathf.MoveTowards(person.movingSpeed,
                person.rig.Turning ? 0f : person.speed, dt * 4.2f);
            person.body.localPosition = Vector3.MoveTowards(position, target, dt * person.movingSpeed);
            if (LeadWalker == null && bridgeOpen && person.bridgeGate >= 0 && person.next > person.bridgeGate &&
                person.next <= person.bridgeExit && person.direction > 0 && person.body.localPosition != position)
                LeadWalker = person.body;
            person.rig.Speed = dt > 0f ? Vector3.Distance(position, person.body.localPosition) / dt : 0f;
            if (person.body.localPosition != target) return;

            if (person.next == person.bridgeExit && person.direction > 0) person.crossed = true;
            if (!bridgeOpen && person.next == person.bridgeGate && person.direction > 0)
            {
                person.waitingAtBridge = true;
                person.rig.Turning = false;
                person.movingSpeed = 0f;
            }
            if (person.next == person.route.Length - 1 || person.next == 0)
            {
                person.direction *= -1;
                person.wait = .8f + person.delay * .25f;
                person.movingSpeed = 0f;
            }
            person.next += person.direction;
        }

        internal void SetValve(float fraction)
        {
            valve.localRotation = Quaternion.AngleAxis(68f * fraction, Vector3.forward);
            giantValve.localRotation = Quaternion.AngleAxis(59f * fraction, Vector3.forward);
            Tint(valveSignal, Color.Lerp(new Color(.95f, .42f, .13f), new Color(.27f, .93f, .45f), fraction));
            Tint(giantGrip.GetComponent<Renderer>(),Color.Lerp(new Color(.72f,.25f,.06f),new Color(.20f,.70f,.36f),fraction));
        }

        internal void OpenSteam()
        {
            SteamOpen = true;
            thanksPending = true;
            SetValve(1f);
            steam.Play();
        }

        internal bool VisibleThroughShop(Vector3 eye, Vector3 point)
        {
            if (shopMasonry.Length == 0) return true;
            Vector3 delta = point - eye;
            var ray = new Ray(eye, delta.normalized);
            foreach (var wall in shopMasonry)
                if (wall.Raycast(ray,out _, delta.magnitude - .004f)) return false;
            return true;
        }

        internal void LookAtSky(bool looking)
        {
            foreach (var person in residents) person.rig.LookUp = looking;
            cook.LookUp = looking;
        }

        void Speak(AudioClip line)
        {
            if (line == null) return;
            spokenLine = GearTownConversation.ReadLine(line.name);
            caption = string.IsNullOrEmpty(spokenLine?.zh) ? null : "吴师傅 · " + spokenLine.zh;
            mouthIndex = 0;
            stallSound.clip = line;
            stallSound.Play();
        }

        internal bool PreviewMouth { get; set; }
        void AnimateSpeech()
        {
            if (PreviewMouth) return;
            if (!stallSound.isPlaying || spokenLine?.mouth == null || spokenLine.mouth.Length == 0)
            {
                dialogueMouth?.SetShape(0);
                return;
            }
            var cues = spokenLine.mouth;
            int ms = (int)(1000L*stallSound.timeSamples/stallSound.clip.frequency);
            while (mouthIndex + 1 < cues.Length && cues[mouthIndex+1].ms <= ms) mouthIndex++;
            dialogueMouth ??= new MillDialogueMouth(kitchenRoute.body);
            dialogueMouth.SetShape(cues[mouthIndex].shape);
        }

        internal void SuspendVoice()
        {
            stallSound.Stop();
            dialogueMouth?.SetShape(0);
        }

        void OnDestroy()
        {
            if (servingMesh == null) return;
            servingMesh.Release();
            servingMesh=null;
        }

        void Tint(Renderer renderer, Color color)
        {
            signal ??= new MaterialPropertyBlock();
            signal.SetColor(BaseColor, color);
            renderer.SetPropertyBlock(signal);
        }
    }
}
