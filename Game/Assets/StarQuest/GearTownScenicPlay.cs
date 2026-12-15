using UnityEngine;
using UnityEngine.Rendering;

namespace StarQuest
{
    public sealed partial class GearTownCampaign
    {
        [SerializeField] Material courtyardSky, orbitalSky;
        bool townEnding;
        Light sequenceLight;
        Transform townAsteroid;
        LineRenderer[] townSparks;

        void SetTownSky(bool orbit)
        {
            var sky = orbit ? orbitalSky : courtyardSky;
            if (sky == null || RenderSettings.skybox == sky && observedSky == sky) return;
            RenderSettings.skybox = observedSky = sky;
            var texture = sky.GetTexture("_MainTex") as Texture2D;
            if (texture != null)
                Debug.Log($"STARQUEST RUNTIME SKY {texture.name} {texture.width}x{texture.height} " +
                    $"textureFormat={texture.graphicsFormat} deviceLimit={SystemInfo.maxTextureSize} " +
                    $"GPU={SystemInfo.graphicsDeviceName} platform={Application.platform}");
        }

        Material observedSky;
        bool viewingDesktopFilm;
        float preFilmPitch, preFilmYaw;
        Volume[] orbitalFilmGrades;
        float[] orbitalWeights;

        void RestoreOrbitalGrade()
        {
            if (orbitalFilmGrades == null) return;
            for(int i=0;i<orbitalFilmGrades.Length;i++) orbitalFilmGrades[i].weight=orbitalWeights[i];
            orbitalFilmGrades=null;
            orbitalWeights=null;
        }

        void RestoreFilmLook()
        {
            if (!viewingDesktopFilm) return;
            viewingDesktopFilm = false;
            pitch = preFilmPitch;
            yaw = preFilmYaw;
            view.transform.localRotation = Quaternion.Euler(pitch,yaw,0);
        }

        public void ConfigureScenicPresentation(Material courtyard, Material orbital)
        {
            courtyardSky = courtyard;
            orbitalSky = orbital;
        }

        void BeginScenicBeat(int shot)
        {
            if (cinema.Active) cinema.Stop();
            CloseTownSurvey();
            livingTown?.SuspendVoice();
            if (shot == 10 && current == Beat.Victory)
            {
                townEnding = true;
                Layout();
                livingTown?.LookAtSky(true);
                ShowTownSparks();
            }
            if (shot == 8 && Place(current) < 5) ShowTownAsteroid();
            // The inherited orbit grade is intended for live Earth lighting. Applying
            // it to the already graded original darkens the town-to-space film twice.
            RestoreOrbitalGrade();
            if (space.gameObject.activeInHierarchy)
            {
                orbitalFilmGrades=space.GetComponentsInChildren<Volume>(true);
                orbitalWeights=new float[orbitalFilmGrades.Length];
                for(int i=0;i<orbitalFilmGrades.Length;i++)
                {
                    orbitalWeights[i]=orbitalFilmGrades[i].weight;
                    orbitalFilmGrades[i].weight=0;
                }
            }
            if (desktop)
            {
                if (!viewingDesktopFilm) { preFilmPitch = pitch; preFilmYaw = yaw; }
                viewingDesktopFilm = true;
                pitch = 0f;
                view.transform.localRotation = Quaternion.Euler(pitch,yaw,0);
            }
            cinema.PlayLive(shot,!desktop);
            Debug.Log($"STARQUEST SCENIC {shot:00}: original film and soundtrack on the forward hemisphere.");
        }

        void AdvanceScenic(ActionFrame frame, float dt)
        {
            if (running) AdvanceTransmission(dt);
            if (townEnding) AnimateTownSparks();
            AdvanceTownLife(dt);
            if (sequenceLight == null)
            {
                sequenceLight = new GameObject("Cutscene light · anchored to the subject").AddComponent<Light>();
                sequenceLight.transform.SetParent(transform,false);
                sequenceLight.type = LightType.Point;
                sequenceLight.shadows = LightShadows.None;
            }
            int shot = cinema.Shot;
            Transform subject = shot switch
            {
                1 or 2 => livingTown == null ? repair : livingTown.BridgeCenter,
                3 => repair, 4 => bridgeGrip, 5 or 6 => benchWheel, 7 => ring, 8 => plate, _ => null
            };
            sequenceLight.enabled = subject != null;
            if (subject != null)
            {
                float scale = city.localScale.y;
                sequenceLight.transform.position = subject.position + Vector3.up * (.08f + scale*.34f);
                sequenceLight.range = Mathf.Lerp(.18f, 2.25f, scale);
                sequenceLight.color = shot == 7 ? new Color(.42f,.74f,1f) : new Color(1f,.65f,.33f);
                sequenceLight.intensity = (scale > .5f ? 2.25f : .34f) *
                    (reducedMotion ? 1f : .73f + .27f*Mathf.Sin(cinema.LiveTime*1.50f));
            }
            if (shot == 8 && townAsteroid != null) townAsteroid.Rotate(12f*dt,19f*dt,6f*dt);
        }

        void EndScenicBeat()
        {
            if (sequenceLight != null) sequenceLight.enabled = false;
            if (townAsteroid != null) townAsteroid.gameObject.SetActive(false);
        }

        void ResetScenicTown()
        {
            RestoreFilmLook();
            RestoreOrbitalGrade();
            townEnding = false;
            EndScenicBeat();
            if (townSparks != null)
                foreach (var streak in townSparks) streak.gameObject.SetActive(false);
            livingTown?.LookAtSky(false);
        }

        void ShowTownAsteroid()
        {
            if (townAsteroid == null)
            {
                townAsteroid = new GameObject("North market · distant asteroid").transform;
                townAsteroid.SetParent(transform,false);
                foreach (var model in asteroid.GetComponentsInChildren<MeshFilter>())
                {
                    var source = model.GetComponent<MeshRenderer>();
                    if (source == null) continue;
                    var item = new GameObject("Rock surface", typeof(MeshFilter),typeof(MeshRenderer));
                    item.transform.SetParent(townAsteroid,false);
                    item.transform.SetLocalPositionAndRotation(asteroid.InverseTransformPoint(model.transform.position),
                        Quaternion.Inverse(asteroid.rotation)*model.transform.rotation);
                    item.transform.localScale = Vector3.one;
                    item.GetComponent<MeshFilter>().sharedMesh = model.sharedMesh;
                    item.GetComponent<MeshRenderer>().sharedMaterials = source.sharedMaterials;
                }
            }
            townAsteroid.position = Anchor(27f,35f,105f);
            townAsteroid.localScale = Vector3.one * .62f;
            townAsteroid.gameObject.SetActive(true);
        }

        void ShowTownSparks()
        {
            if (townSparks == null)
            {
                townSparks = new LineRenderer[25];
                for (int i=0;i<townSparks.Length;i++)
                {
                    var streak = new GameObject("Meteor · skyline arc").AddComponent<LineRenderer>();
                    streak.transform.SetParent(transform,false);
                    streak.positionCount = 2;
                    streak.sharedMaterial = markerMaterial;
                    streak.shadowCastingMode = ShadowCastingMode.Off;
                    streak.startWidth = .18f;
                    streak.endWidth = .018f;
                    townSparks[i]=streak;
                    Tint(streak,new Color(1.6f,.85f,.37f));
                }
            }
            AnimateTownSparks();
        }

        void AnimateTownSparks()
        {
            if (townSparks == null) return;
            Vector3 right = Vector3.Cross(Vector3.up,seatedForward);
            for (int i=0;i<townSparks.Length;i++)
            {
                float t = Mathf.Repeat(Time.unscaledTime * (.60f+.052f*(i%4)) + .413f*i,3.1f);
                bool visible = t < 1.25f;
                var spark = townSparks[i];
                if (spark.gameObject.activeSelf != visible) spark.gameObject.SetActive(visible);
                if (!visible) continue;
                float radians = (i*137.50776f+12f)*Mathf.Deg2Rad;
                Vector3 direction = seatedForward*Mathf.Cos(radians)+right*Mathf.Sin(radians);
                Vector3 edge = Vector3.Cross(direction,Vector3.up).normalized;
                Vector3 path = (edge*.84f-Vector3.up*.54f).normalized;
                var tip = seatedEye + direction*(50f+i%5*12f)+ Vector3.up*(30f+i%6*5f) + path*(t*22f-12f);
                spark.SetPosition(0,tip);
                spark.SetPosition(1,tip-path*(3.1f+Mathf.Min(t,.5f)*8f));
            }
        }
    }
}
