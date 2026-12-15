using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Rendering;
using UnityEngine.Video;
using Object = UnityEngine.Object;

namespace StarQuest
{
    internal sealed class ClockworkWindow : IDisposable
    {
        internal const string AssetDirectory = "ClockworkWindow";
        internal const float LeanLimit = .15f;
        const float WheelRadius = .066f;
        const float StartAngle = 64f;

        static readonly Vector3 WheelPosition = new Vector3(.19f, -.315f, .55f);
        static readonly Vector3 ReturnPosition = new Vector3(-.21f, -.321f, .55f);
        readonly Camera camera;
        readonly bool desktop;
        readonly bool compare;
        MeshRenderer meshMiddle, gaussianMiddle;
        internal List<Vector3> Landmarks { get; private set; }
        internal bool GaussianArm => gaussianMiddle != null && gaussianMiddle.enabled;
        internal bool CanCompare => meshMiddle != null && !Powered;
        static readonly Vector3 ComparePosition = new Vector3(-.075f,-.32f,.55f);
        internal Vector3 CompareContact => root.TransformPoint(ComparePosition);
        readonly Vector3 oldPosition;
        readonly Quaternion oldRotation;
        readonly float oldFov;
        readonly CameraClearFlags oldClear;
        readonly Color oldBackground;
        readonly Transform root;
        readonly List<Object> assets = new List<Object>();
        readonly List<(GameObject item, bool active)> suspended = new List<(GameObject, bool)>();
        Transform rotor;
        TextMesh instruction;
        Material picture;
        Material indicator;
        VideoPlayer video;
        RenderTexture motionTarget;
        Vector2 lean;
        float lastAngle, turned;
        bool gripping;
        string error;

        internal bool Ready { get; private set; }
        internal bool Powered { get; private set; }
        internal bool Playing => video != null && video.isPlaying && video.frame >= 0;
        internal long VideoFrame => video == null ? -1 : video.frame;
        internal string PlaybackState => video == null ? "video unavailable" :
            $"prepared={video.isPrepared}, playing={video.isPlaying}, frame={video.frame}, time={video.time:F2}";
        internal bool WantsExit { get; private set; }
        internal Vector3 WheelCenter => root.TransformPoint(WheelPosition);
        internal Transform Anchor => root;
        internal string Status => error ?? (Powered ? (Playing ? "飞轮已启动 · 左右探头看景深" : "手轮已接通，正在装片")
            : !desktop && CanCompare ? (GaussianArm ? "B 高斯体" : "A 原网格") + " · 捏合 A/B 切换"
            : desktop ? "顺时针转动黄铜手轮" : "捏住黄铜轮缘，顺时针转动");

        internal static bool Available => Application.platform == RuntimePlatform.Android ||
            File.Exists(Path.Combine(Application.streamingAssetsPath, AssetDirectory, "idle.jpg"));

        internal ClockworkWindow(Camera camera, bool desktop, bool compare = false)
        {
            this.compare = compare;
            this.camera = camera;
            this.desktop = desktop;
            oldPosition = camera.transform.localPosition;
            oldRotation = camera.transform.localRotation;
            oldFov = camera.fieldOfView;
            oldBackground = camera.backgroundColor;
            oldClear = camera.clearFlags;
            Vector3 forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < .1f) forward = Vector3.forward;
            root = new GameObject("Clockwork city window").transform;
            root.SetPositionAndRotation(camera.transform.position, Quaternion.LookRotation(forward));
            root.gameObject.SetActive(false);
        }

        internal IEnumerator Prepare()
        {
            string basePath = Application.streamingAssetsPath + "/" + AssetDirectory + "/";
            var images = new Texture2D[3];
            string[] files = { "idle.jpg", "depth.png", "backing.jpg" };
            for (int i = 0; i < files.Length; i++)
            {
                string path = basePath + files[i];
                using var request = UnityWebRequest.Get(AssetUrl(path));
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogWarning("STARQUEST CLOCKWORK: missing " + files[i]);
                    yield break;
                }
                var texture = Own(new Texture2D(2, 2, TextureFormat.RGBA32, false, i == 1));
                if (!texture.LoadImage(request.downloadHandler.data, i != 1)) yield break;
                texture.wrapMode = TextureWrapMode.Clamp;
                images[i] = texture;
            }
            if (images[1].width < 2 || images[1].height < 2 || images[1].width * images[1].height > 60000)
                yield break;

            picture = Surface("Relief movie", "Universal Render Pipeline/Unlit", Color.white);
            picture.mainTexture = images[0];
            Mesh relief = Own(ClockworkDepthSurface.MakeRelief(images[1], out int[] bands));
            Object.Destroy(images[1]);
            if (Array.Exists(bands, count => count == 0)) yield break;
            if (compare)
            {
                var shader=Resources.Load<Shader>("ClockworkGaussian");
                if (shader==null || !shader.isSupported) { Debug.LogError("Clockwork Gaussian shader unavailable."); yield break; }
                int[] middle=relief.GetTriangles(1);
                var triangleMesh=Own(new Mesh { name="Original middle relief",indexFormat=relief.indexFormat,
                    vertices=relief.vertices,uv=relief.uv,triangles=middle });
                meshMiddle=RenderMesh("A - original middle triangles",triangleMesh);
                meshMiddle.sharedMaterial=picture;
                var splats=Own(ClockworkDepthSurface.MakeGaussians(relief,middle,out var points));
                Landmarks=points;
                gaussianMiddle=RenderMesh("B - world Gaussian middle relief",splats);
                var density=Own(new Material(shader));
                density.mainTexture=images[0];
                gaussianMiddle.sharedMaterial=density;
                gaussianMiddle.shadowCastingMode=ShadowCastingMode.Off;
                gaussianMiddle.receiveShadows=false;
                gaussianMiddle.enabled=false;
                relief.SetTriangles(Array.Empty<int>(),1,false);
                Debug.Log($"STARQUEST AB geometry: same {middle.Length/3} source triangles, {splats.vertexCount/4} anisotropic density samples, {points.Count} landmarks.");
            }
            RenderMesh("Near, middle, and far city geometry", relief).sharedMaterials = new[] { picture, picture, picture };
            var backing = Surface("Filled background", "Universal Render Pipeline/Unlit", Color.white);
            backing.mainTexture = images[2];
            RenderMesh("Filled background behind silhouettes", Own(ClockworkDepthSurface.MakeBacking())).sharedMaterial = backing;
            MakeCabinet();

            video = root.gameObject.AddComponent<VideoPlayer>();
            video.playOnAwake = false;
            video.source = VideoSource.Url;
            video.url = AssetUrl(basePath + "motion.mp4");
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
            {
                motionTarget = Own(new RenderTexture(images[0].width, images[0].height, 0, RenderTextureFormat.ARGB32)
                {
                    name = "Clockwork motion frame",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                });
                motionTarget.Create();
                video.renderMode = VideoRenderMode.RenderTexture;
                video.targetTexture = motionTarget;
            }
            else video.renderMode = VideoRenderMode.APIOnly;
            video.isLooping = true;
            video.waitForFirstFrame = true;
            video.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
            video.audioOutputMode = VideoAudioOutputMode.None;
            video.prepareCompleted += prepared => Debug.Log($"STARQUEST CLOCKWORK VIDEO: prepared {prepared.width} × {prepared.height}.");
            video.errorReceived += (_, message) =>
            {
                error = "飞轮影片加载失败";
                Debug.LogWarning("STARQUEST CLOCKWORK VIDEO: " + message);
            };
            Ready = true;
            Debug.Log($"STARQUEST CLOCKWORK DEPTH: {bands[0]} near, {bands[1]} middle, {bands[2]} far triangles.");
        }

        internal void Show(params Transform[] gameplay)
        {
            foreach (var item in gameplay)
            {
                if (item == null) continue;
                suspended.Add((item.gameObject, item.gameObject.activeSelf));
                item.gameObject.SetActive(false);
            }
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.016f, .022f, .028f);
            root.gameObject.SetActive(true);
            if (desktop)
            {
                camera.fieldOfView = 51f;
                SetLean(Vector2.zero);
            }
            video.Prepare();
        }

        internal void SetArm(bool gaussian)
        {
            if (!CanCompare) return;
            meshMiddle.enabled=!gaussian;
            gaussianMiddle.enabled=gaussian;
        }

        internal void HideComparisonBand()
        {
            meshMiddle.enabled=gaussianMiddle.enabled=false;
        }

        internal void DragEye(Vector2 delta) => SetLean(lean + new Vector2(delta.x, delta.y * .33f) * .0012f);

        internal void SetLean(Vector2 offset)
        {
            lean = new Vector2(Mathf.Clamp(offset.x, -LeanLimit, LeanLimit), Mathf.Clamp(offset.y, -.06f, .06f));
            Vector3 eye = root.TransformPoint(lean);
            Vector3 centre = root.TransformPoint(new Vector3(0, -.155f, ClockworkDepthSurface.OpeningDistance));
            camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(centre - eye, root.up));
        }

        internal void Step(GearTownCampaign.ActionFrame frame)
        {
            if (Powered && motionTarget != null && video.frame >= 0 && picture.mainTexture != motionTarget)
                picture.mainTexture = motionTarget;
            if (instruction != null && instruction.text != Status) instruction.text = Status;
            if (!frame.Tracked || !frame.Held)
            {
                gripping = false;
                return;
            }
            if (!frame.Desktop && frame.Press && Vector3.Distance(frame.Right, root.TransformPoint(ReturnPosition)) < .062f)
            {
                WantsExit = true;
                return;
            }
            if (CanCompare && !frame.Desktop && frame.Press && Vector3.Distance(frame.Right,root.TransformPoint(ComparePosition)) < .05f)
            {
                SetArm(!GaussianArm);
                return;
            }
            if (Powered || !WheelPoint(frame, out Vector3 contact)) return;
            Vector2 radial = contact - WheelPosition;
            if (radial.sqrMagnitude < .00025f) return;
            float angle = Mathf.Atan2(radial.y, radial.x) * Mathf.Rad2Deg;
            if (frame.Press)
            {
                gripping = radial.magnitude < WheelRadius + .035f && Mathf.Abs(contact.z - WheelPosition.z) < .09f;
                lastAngle = angle;
                return;
            }
            if (!gripping) return;
            turned = Mathf.Clamp(turned - Mathf.DeltaAngle(lastAngle, angle), 0, StartAngle);
            lastAngle = angle;
            rotor.localRotation = Quaternion.Euler(0, 0, -turned);
            indicator.color = Color.Lerp(new Color(1f, .29f, .069f), new Color(.41f, 1f, .64f), turned / StartAngle);
            if (turned < StartAngle) return;
            SetArm(false);
            Powered = true;
            gripping = false;
            video.Play();
            Debug.Log("STARQUEST CLOCKWORK: handwheel started the projector.");
        }

        bool WheelPoint(GearTownCampaign.ActionFrame frame, out Vector3 local)
        {
            local = root.InverseTransformPoint(frame.Right);
            if (!frame.Desktop) return true;
            var plane = new Plane(root.forward, WheelCenter);
            if (!plane.Raycast(frame.Cursor, out float distance)) return false;
            local = root.InverseTransformPoint(frame.Cursor.GetPoint(distance));
            return true;
        }

        void MakeCabinet()
        {
            var oak = Surface("Walnut enclosure", "Universal Render Pipeline/Lit", new Color(.18f, .075f, .035f), .04f, .42f);
            var iron = Surface("Blackened iron", "Universal Render Pipeline/Lit", new Color(.065f, .083f, .089f), .44f, .57f);
            var brass = Surface("Machined brass", "Universal Render Pipeline/Lit", new Color(.80f, .45f, .18f), .52f, .63f);
            var baffle = Surface("Dark baffle", "Universal Render Pipeline/Unlit", new Color(.019f, .026f, .026f));
            indicator = Surface("Winding indicator", "Universal Render Pipeline/Unlit", new Color(1f, .29f, .069f));

            float width = ClockworkDepthSurface.OpeningWidth;
            float height = ClockworkDepthSurface.OpeningHeight;
            float centreY = ClockworkDepthSurface.OpeningCenterY;
            float z = ClockworkDepthSurface.OpeningDistance;
            for (int sign = -1; sign <= 1; sign += 2)
            {
                float edgeX = sign * (width * .5f + .021f);
                float edgeY = centreY + sign * (height * .5f + .021f);
                Box(root, "Cabinet upright", new Vector3(edgeX, centreY, z), new Vector3(.043f, height + .086f, .061f), oak);
                Box(root, "Cabinet crosspiece", new Vector3(0, edgeY, z), new Vector3(width, .043f, .061f), oak);
                Box(root, "Brass edge", new Vector3(sign * (width * .5f + .004f), centreY, z - .033f),
                    new Vector3(.008f, height + .016f, .009f), brass);
                Box(root, "Brass edge", new Vector3(0, centreY + sign * (height * .5f + .004f), z - .033f),
                    new Vector3(width, .008f, .009f), brass);
                for (int tip = -1; tip <= 1; tip += 2)
                    Part(root, PrimitiveType.Sphere, "Brass corner pin", new Vector3(edgeX, centreY + tip * height * .49f, z - .035f),
                        new Vector3(.017f, .017f, .009f), brass);
            }

            // Flare the inside walls along the viewing frustum instead of covering off-axis layers.
            AddWall(ClockworkDepthSurface.Project(0, 0, z), ClockworkDepthSurface.Project(0, 1, z),
                ClockworkDepthSurface.Project(0, 0, ClockworkDepthSurface.BackDistance), ClockworkDepthSurface.Project(0, 1, ClockworkDepthSurface.BackDistance), baffle);
            AddWall(ClockworkDepthSurface.Project(1, 1, z), ClockworkDepthSurface.Project(1, 0, z),
                ClockworkDepthSurface.Project(1, 1, ClockworkDepthSurface.BackDistance), ClockworkDepthSurface.Project(1, 0, ClockworkDepthSurface.BackDistance), baffle);
            AddWall(ClockworkDepthSurface.Project(0, 1, z), ClockworkDepthSurface.Project(1, 1, z),
                ClockworkDepthSurface.Project(0, 1, ClockworkDepthSurface.BackDistance), ClockworkDepthSurface.Project(1, 1, ClockworkDepthSurface.BackDistance), baffle);
            AddWall(ClockworkDepthSurface.Project(1, 0, z), ClockworkDepthSurface.Project(0, 0, z),
                ClockworkDepthSurface.Project(1, 0, ClockworkDepthSurface.BackDistance), ClockworkDepthSurface.Project(0, 0, ClockworkDepthSurface.BackDistance), baffle);

            Box(root, "Workbench", new Vector3(0, -.476f, .59f), new Vector3(1.70f, .074f, .66f), oak);
            Box(root, "Projector foot", new Vector3(0, -.428f, .83f), new Vector3(1.18f, .058f, .18f), iron);
            Box(root, "Handwheel mounting block", new Vector3(WheelPosition.x, -.392f, .641f), new Vector3(.145f, .12f, .10f), iron);
            rotor = new GameObject("Grabbable handwheel").transform;
            rotor.SetParent(root, false);
            rotor.localPosition = WheelPosition;
            RenderMesh("Machined handwheel rim", Own(MakeWheelMesh()), rotor).sharedMaterial = brass;
            var hub = Part(rotor, PrimitiveType.Cylinder, "Handwheel hub", new Vector3(0, 0, .018f), new Vector3(.043f, .040f, .043f), brass);
            hub.localRotation = Quaternion.Euler(90, 0, 0);
            for (int i = 0; i < 3; i++)
            {
                float angle = 120f * i;
                Quaternion turn = Quaternion.Euler(0, 0, angle);
                var spoke = Box(rotor, "Wheel spoke", turn * new Vector3(0, .037f, 0), new Vector3(.012f, .061f, .017f), iron);
                spoke.localRotation = turn;
            }
            Part(rotor, PrimitiveType.Sphere, "Handwheel knob", new Vector3(0, .062f, -.012f), Vector3.one * .026f, brass);
            Part(root, PrimitiveType.Sphere, "Pilot light", new Vector3(.307f, -.31f, .582f), Vector3.one * .016f, indicator);
            if (desktop) return;
            if (compare)
            {
                Part(root,PrimitiveType.Sphere,"A/B",ComparePosition,Vector3.one*.038f,brass);
                Label("A/B",ComparePosition+Vector3.down*.035f,.0034f);
            }
            Part(root, PrimitiveType.Sphere, "Return to campaign", ReturnPosition, Vector3.one * .043f, brass);
            Label("返回剧情", ReturnPosition + new Vector3(0, -.045f, 0), .0034f);
            instruction = Label(Status, new Vector3(0, -.251f, .646f), .0058f);
        }

        static Mesh MakeWheelMesh()
        {
            const int around = 48;
            const int section = 10;
            var mesh = new Mesh { name = "Handwheel rim" };
            var vertices = new Vector3[around * section];
            var normals = new Vector3[vertices.Length];
            var triangles = new int[vertices.Length * 6];
            for (int i = 0; i < around; i++)
            for (int j = 0; j < section; j++)
            {
                float a = 2 * Mathf.PI * i / around;
                float b = 2 * Mathf.PI * j / section;
                Vector3 radial = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                int k = i * section + j;
                normals[k] = radial * Mathf.Cos(b) + Vector3.forward * Mathf.Sin(b);
                vertices[k] = radial * WheelRadius + normals[k] * .0075f;
                int next = (i + 1) % around * section;
                int q = (j + 1) % section;
                int t = k * 6;
                triangles[t] = k; triangles[t + 1] = next + j; triangles[t + 2] = next + q;
                triangles[t + 3] = k; triangles[t + 4] = next + q; triangles[t + 5] = i * section + q;
            }
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.triangles = triangles;
            return mesh;
        }

        void AddWall(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Material material)
        {
            var mesh = Own(new Mesh { name = "Aperture side wall", vertices = new[] { a, b, c, d },
                triangles = new[] { 0, 1, 2, 2, 1, 3, 2, 1, 0, 3, 1, 2 } });
            RenderMesh("Aperture baffle", mesh).sharedMaterial = material;
        }

        MeshRenderer RenderMesh(string name, Mesh mesh, Transform parent = null)
        {
            var obj = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            obj.transform.SetParent(parent == null ? root : parent, false);
            obj.GetComponent<MeshFilter>().sharedMesh = mesh;
            return obj.GetComponent<MeshRenderer>();
        }

        Material Surface(string name, string shader, Color tint, float metallic = 0, float gloss = 0)
        {
            var material = Own(new Material(Shader.Find(shader)) { name = name, color = tint });
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", gloss);
            return material;
        }

        TextMesh Label(string text, Vector3 position, float size)
        {
            var label = new GameObject(text).AddComponent<TextMesh>();
            label.transform.SetParent(root, false);
            label.transform.localPosition = position;
            label.font = MillChineseFont.Face;
            label.GetComponent<Renderer>().sharedMaterial = label.font.material;
            label.anchor = TextAnchor.MiddleCenter;
            label.fontSize = 48;
            label.characterSize = size;
            label.color = new Color(1f, .90f, .71f);
            label.text = text;
            return label;
        }

        static Transform Box(Transform parent, string name, Vector3 position, Vector3 size, Material material) =>
            Part(parent, PrimitiveType.Cube, name, position, size, material);

        static Transform Part(Transform parent, PrimitiveType primitive, string name, Vector3 position,
            Vector3 size, Material material)
        {
            var item = GameObject.CreatePrimitive(primitive);
            item.name = name;
            item.transform.SetParent(parent, false);
            item.transform.localPosition = position;
            item.transform.localScale = size;
            item.GetComponent<Renderer>().sharedMaterial = material;
            Object.Destroy(item.GetComponent<Collider>());
            return item.transform;
        }

        static string AssetUrl(string path) => path.StartsWith("jar:", StringComparison.Ordinal) ? path : new Uri(path).AbsoluteUri;
        T Own<T>(T asset) where T : Object { assets.Add(asset); return asset; }

        public void Dispose()
        {
            if (video != null) video.Stop();
            if (root != null) Object.Destroy(root.gameObject);
            foreach (Object item in assets) if (item != null) Object.Destroy(item);
            if (camera == null) return;
            foreach (var entry in suspended) if (entry.item != null) entry.item.SetActive(entry.active);
            if (desktop)
            {
                camera.transform.SetLocalPositionAndRotation(oldPosition, oldRotation);
                camera.fieldOfView = oldFov;
            }
            camera.clearFlags = oldClear;
            camera.backgroundColor = oldBackground;
        }
    }
}
