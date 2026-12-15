using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Networking;
using UnityEngine.Rendering;
using UnityEngine.UI;
using UnityEngine.Video;

namespace StarQuest
{
    internal sealed class MillCinematics : MonoBehaviour
    {
        private const int DomeColumns = 96;
        private const int DomeRows = 48;
        private Camera view;
        private VideoPlayer player;
        private AudioSource sound;
        long firstDecoded, middleDecoded, lastDecoded;
        string filmProofDirectory;
        private Canvas canvas;
        private CanvasGroup screenVisibility;
        private Transform dome;
        private Transform surround;
        private Mesh domeMesh, surroundMesh;
        private MeshRenderer domeRenderer;
        private Color32[] domeColors, surroundColors;
        private byte[] filmCoverage;
        private readonly Dictionary<string, Texture2D> surroundTextures = new Dictionary<string, Texture2D>();
        private Texture2D loadingSky;
        private Coroutine surroundLoad;
        private string surroundName;
        private byte domeOpacity = byte.MaxValue;
        private RectTransform title;
        private Text wordmark;
        private Text englishTitle;
        private Text headsetControls;
        private Image captionPanel;
        private Text captionText;
        private Image titleRule;
        private readonly Image[] sparks = new Image[12];
        private int shotNumber;
        private CaptionTrack captionTrack;
        private Caption caption;
        private Material screenMaterial, domeMaterial, surroundMaterial;
        private Quaternion desktopHome;
        private float desktopYaw, desktopPitch;
        private float requestedAt, deadline;
        private bool waitingForHeadset, inHeadset, fullPanorama, ownsDesktopView;
        private bool liveScene;
        private float liveLength, liveTime;
        private Vector3 desktopHomePosition;
        private Vector2 lean;

        [System.Serializable]
        private sealed class CaptionTrack
        {
            public Caption[] captions;
        }

        [System.Serializable]
        private struct Caption
        {
            public int shot;
            public float start;
            public float end;
            public string text;
        }

        internal bool Active { get; private set; }
        internal event Action LiveFinished;
        internal bool CaptionsEnabled { get; set; } = true;
        internal bool ReducedMotion { get; set; }
        bool paused;
        float pausedAt;
        internal bool HasDecodedFrame => Active && player != null && player.texture != null && player.frame >= 0;
        internal Transform Dome => dome;
        internal int Shot => shotNumber;
        internal bool LiveScene => Active && liveScene;
        internal bool LiveScenePlaying => LiveScene && !waitingForHeadset && !paused && FilmProjected;
        internal long FilmFrame => player.frame;
        internal bool FilmProjected => HasDecodedFrame && dome.gameObject.activeSelf && domeMaterial.mainTexture == player.texture;
        internal bool FilmAudioRouted => player.controlledAudioTrackCount == 1 && player.IsAudioTrackEnabled(0) &&
            player.GetTargetAudioSource(0) == sound && !sound.mute;
        internal float LiveTime => liveTime;
        internal double OpeningFirstFrameAt { get; private set; }
        internal double OpeningLastFrameAt { get; private set; }
        long openingObservedFrame = -1;
        internal bool HasSurround => fullPanorama && HasDecodedFrame ||
            surroundName != null && surroundTextures.ContainsKey(surroundName);
        internal int ReadableTitle { get; private set; }
        internal Canvas TitleCanvas => canvas;
        internal Text ChineseTitle => wordmark;
        internal Text EnglishTitle => englishTitle;

        internal void Attach(Camera camera)
        {
            view = camera;
            var captionData = Resources.Load<TextAsset>("StarQuestCinemaCaptions");
            if (captionData != null)
                captionTrack = JsonUtility.FromJson<CaptionTrack>(captionData.text);
            sound = gameObject.AddComponent<AudioSource>();
            sound.playOnAwake = false;
            sound.spatialBlend = 0f;
            player = gameObject.AddComponent<VideoPlayer>();
            player.playOnAwake = false;
            player.renderMode = VideoRenderMode.APIOnly;
            player.audioOutputMode = VideoAudioOutputMode.AudioSource;
            player.waitForFirstFrame = true;
            // Video follows game time, so pausing freezes it and fixed-rate captures stay in step.
            player.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
            player.prepareCompleted += BeginPlayback;
            player.loopPointReached += OnEnd;
            player.errorReceived += OnError;
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-starquest-private-capture") >= 0)
            {
                string[] args = Environment.GetCommandLineArgs();
                int pathOption = Array.IndexOf(args, "-starquest-town-evidence");
                if (pathOption >= 0 && pathOption+1 < args.Length)
                {
                    filmProofDirectory = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(args[pathOption+1])), "decoded");
                    Directory.CreateDirectory(filmProofDirectory);
                }
                player.sendFrameReadyEvents = true;
                player.frameReady += ObserveDecodedFrame;
            }
        }

        internal bool TryPlay(int shot, bool headset)
        {
            string path = $"StarQuestCinematics/{shot:00}";
            var panorama = Resources.Load<VideoClip>(path + "-360");
            var clip = panorama != null ? panorama : Resources.Load<VideoClip>(path);
            if (clip == null)
                return false;

            Stop(clip);
            if (canvas == null)
                CreateScreen();
            fullPanorama = panorama != null;
            domeMaterial.mainTexture = Texture2D.blackTexture;
            shotNumber = shot;
            if (shot == 1)
            {
                OpeningFirstFrameAt = OpeningLastFrameAt = 0;
                openingObservedFrame = -1;
            }
            caption = captionTrack?.captions != null
                ? System.Array.Find(captionTrack.captions, row => row.shot == shot)
                : default;
            captionText.text = caption.text ?? "";
            Active = true;
            player.clip = clip;
            if (clip.audioTrackCount > 0)
            {
                player.controlledAudioTrackCount = 1;
                player.EnableAudioTrack(0, true);
                player.SetTargetAudioSource(0, sound);
            }
            // The standalone Android player targets PICO. XR can become active after scene startup.
            waitingForHeadset = Application.platform == RuntimePlatform.Android;
            if (!waitingForHeadset)
                PrepareScreen(headset);
            return true;
        }

        internal void PlayLive(int shot, bool headset)
        {
            Stop();
            if (canvas == null) CreateScreen();
            shotNumber = shot;
            liveScene = Active = true;
            var clip = Resources.Load<VideoClip>($"StarQuestCinematics/{shot:00}");
            if (clip == null)
            {
                Debug.LogError($"Missing original StarQuest film {shot:00}.");
                Stop();
                return;
            }
            liveLength = (float)clip.length;
            firstDecoded = middleDecoded = lastDecoded = -1;
            liveTime = 0;
            if (shot == 1) { OpeningFirstFrameAt = OpeningLastFrameAt = 0; openingObservedFrame = -1; }
            caption = captionTrack?.captions != null
                ? Array.Find(captionTrack.captions, row => row.shot == shot) : default;
            captionText.text = caption.text ?? "";
            waitingForHeadset = headset;
            fullPanorama = false;
            domeMaterial.mainTexture = Texture2D.blackTexture;
            player.clip = clip;
            player.controlledAudioTrackCount = (ushort)Mathf.Min(1, clip.audioTrackCount);
            if (clip.audioTrackCount > 0)
            {
                player.EnableAudioTrack(0,true);
                player.SetTargetAudioSource(0,sound);
            }
            player.Prepare();
            if (!waitingForHeadset) PrepareLive(headset);
        }

        void PrepareLive(bool headset)
        {
            Vector3 horizontal = Vector3.ProjectOnPlane(view.transform.forward, Vector3.up).normalized;
            if (horizontal.sqrMagnitude < 1e-4f) horizontal = Vector3.forward;
            SetOverlay(headset, horizontal, Quaternion.LookRotation(horizontal));
            canvas.gameObject.SetActive(true);
            screenVisibility.alpha = 1f;
            ShowHeadsetControls(null);
            dome.SetPositionAndRotation(view.transform.position, Quaternion.LookRotation(horizontal, Vector3.up));
            dome.localScale = Vector3.one * Mathf.Min(24f,view.farClipPlane*.8f);
            surround.gameObject.SetActive(false);
            domeOpacity = 255;
            MapDome(Mathf.PI*.5f,Mathf.PI*.5f);
            deadline=Time.unscaledTime+15f;
            if (player.isPrepared) player.Play();
        }

        private void PrepareScreen(bool headset)
        {
            inHeadset = headset;
            PlaceDome(headset);
            domeRenderer.enabled = false;
            UseSurround(shotNumber switch
            {
                1 or 2 => "Workshop",
                4 or 8 or 10 => "Street",
                9 => "Orbit",
                _ => "Mill"
            });
            screenVisibility.alpha = headset ? 0f : 1f;
            SetDomeOpacity(headset ? 0f : 1f);
            dome.gameObject.SetActive(true);
            canvas.gameObject.SetActive(true);
            ShowHeadsetControls(null);
            requestedAt = Time.unscaledTime;
            deadline = requestedAt + 12f;
            player.Prepare();
        }

        internal void Step(bool skip)
        {
            if (paused) return;
            if (waitingForHeadset)
            {
                if (!Application.isFocused || !UnityEngine.XR.XRSettings.isDeviceActive)
                    return;
                var eyes = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(UnityEngine.XR.XRNode.CenterEye);
                if (!eyes.TryGetFeatureValue(UnityEngine.XR.CommonUsages.deviceRotation, out Quaternion _))
                    return;
                waitingForHeadset = false;
                if (liveScene) PrepareLive(true);
                else PrepareScreen(true);
                return;
            }
            if (liveScene)
            {
                StepLive(skip);
                return;
            }
            float now = Time.unscaledTime;
            bool canSkip = now - requestedAt > .35f && (shotNumber != 10 || HasDecodedFrame && player.time >= 1.4);
            if (now >= deadline || skip && canSkip)
            {
                Stop();
                return;
            }

            if (inHeadset)
            {
                float fade = Mathf.SmoothStep(0f, 1f, (now - requestedAt) / .24f);
                SetDomeOpacity(fade);
                screenVisibility.alpha = fade;
            }
            else if (Mouse.current is { } mouse && (mouse.leftButton.isPressed || mouse.rightButton.isPressed))
                DragLook(mouse.delta.ReadValue());

            if (player.texture != null && player.frame >= 0)
            {
                if (shotNumber == 1 && player.frame != openingObservedFrame)
                {
                    openingObservedFrame = player.frame;
                    OpeningLastFrameAt = Time.realtimeSinceStartupAsDouble;
                    if (OpeningFirstFrameAt == 0) OpeningFirstFrameAt = OpeningLastFrameAt;
                }
                domeRenderer.enabled = true;
                if (domeMaterial.mainTexture != player.texture) domeMaterial.mainTexture = player.texture;
                float time = (float)player.time;
                if (captionPanel != null)
                    captionPanel.gameObject.SetActive(CaptionsEnabled && !string.IsNullOrEmpty(caption.text)
                        && time >= caption.start && time < caption.end);
                AnimateTitle(time, (float)player.clip.length);
            }
        }

        void StepLive(bool skip)
        {
            liveTime = HasDecodedFrame ? (float)player.time : 0f;
            if (shotNumber == 1 && HasDecodedFrame && openingObservedFrame != player.frame)
            {
                openingObservedFrame=player.frame;
                OpeningLastFrameAt = Time.realtimeSinceStartupAsDouble;
                if (OpeningFirstFrameAt == 0) OpeningFirstFrameAt = OpeningLastFrameAt;
            }
            if ((!HasDecodedFrame && Time.unscaledTime > deadline) || skip && liveTime > (shotNumber == 10 ? 2.5f : .40f))
            {
                Stop();
                return;
            }
            if (HasDecodedFrame && !paused && !FilmProjected)
            {
                domeMaterial.mainTexture = player.texture;
                dome.gameObject.SetActive(true);
            }
            if (ownsDesktopView && Mouse.current is { } mouse)
            {
                if (mouse.rightButton.isPressed) DragLook(mouse.delta.ReadValue());
                if (mouse.middleButton.isPressed)
                {
                    lean += mouse.delta.ReadValue() * .0017f;
                    lean.x = Mathf.Clamp(lean.x,-.23f,.23f);
                    lean.y = Mathf.Clamp(lean.y,-.14f,.14f);
                }
                else lean = Vector2.MoveTowards(lean, Vector2.zero, Time.unscaledDeltaTime * .48f);
                view.transform.position = desktopHomePosition + desktopHome * new Vector3(lean.x,lean.y,0);
            }
            float start = Mathf.Min(caption.start, 1.8f);
            float end = Mathf.Min(liveLength - .25f, start + 3.9f);
            captionPanel.gameObject.SetActive(CaptionsEnabled && !string.IsNullOrEmpty(caption.text) &&
                liveTime >= start && liveTime < end);
            AnimateTitle(liveTime, liveLength);
        }

        private void DragLook(Vector2 delta)
        {
            if (!ownsDesktopView || delta.sqrMagnitude == 0) return;
            desktopYaw = Mathf.Repeat(desktopYaw + delta.x * .19f + 180f, 360f) - 180f;
            desktopPitch = Mathf.Clamp(desktopPitch - delta.y * .19f, -84f, 84f);
            view.transform.rotation = Quaternion.Euler(desktopPitch, desktopYaw, 0);
        }

        internal void ShowHeadsetControls(string action)
        {
            if (headsetControls == null)
                return;
            headsetControls.text = action switch
            {
                "Right pinch   Skip" => "右手捏合跳过",
                "Right pinch   Play again" => "右手捏合重新开始",
                "Right pinch   Return to the table" => "右手捏合返回工作台",
                "A   Skip" => "按 A 跳过",
                "Y   Play again" => "按 Y 重新开始",
                "B   Return to the table" => "按 B 返回工作台",
                _ => action ?? "",
            };
            headsetControls.gameObject.SetActive(action != null);
        }

        internal void SetPaused(bool value)
        {
            if (!Active || paused == value) return;
            paused = value;
            if (value)
            {
                pausedAt = Time.unscaledTime;
                if (player.isPlaying) player.Pause();
            }
            else
            {
                deadline += Time.unscaledTime-pausedAt;
                requestedAt += Time.unscaledTime-pausedAt;
                if (player.isPrepared) player.Play();
            }
            if (dome != null) dome.gameObject.SetActive(!value && !waitingForHeadset && (!liveScene || HasDecodedFrame));
            if (canvas != null) canvas.gameObject.SetActive(!value && !waitingForHeadset);
        }

        internal void Stop() => Stop(null);

        private void Stop(VideoClip keepLoaded)
        {
            bool wasLive = LiveScene;
            if (ownsDesktopView && view != null)
                view.transform.SetPositionAndRotation(desktopHomePosition, desktopHome);
            if (surround != null) surround.gameObject.SetActive(true);
            ownsDesktopView = false;
            Active = false;
            liveScene = false;
            paused = false;
            waitingForHeadset = false;
            inHeadset = false;
            ReadableTitle = 0;
            if (surroundLoad != null)
            {
                StopCoroutine(surroundLoad);
                surroundLoad = null;
            }
            surroundName = null;
            if (dome != null) dome.gameObject.SetActive(false);
            if (domeMaterial != null) domeMaterial.mainTexture = Texture2D.blackTexture;
            if (canvas != null)
            {
                canvas.gameObject.SetActive(false);
                title.gameObject.SetActive(false);
                captionPanel.gameObject.SetActive(false);
            }
            if (player != null && player.clip != null)
            {
                var clip = player.clip;
                player.Stop();
                player.clip = null;
                if (clip != keepLoaded)
                    Resources.UnloadAsset(clip);
            }
            if (wasLive) LiveFinished?.Invoke();
        }

        private void BeginPlayback(VideoPlayer prepared)
        {
            if (!Active)
                return;
            if (liveScene)
            {
                if (!waitingForHeadset && !paused) prepared.Play();
                return;
            }
            deadline = Time.unscaledTime + (float)prepared.clip.length + 3f;
            if (!paused) prepared.Play();
        }

        void ObserveDecodedFrame(VideoPlayer source, long frame)
        {
            if (!LiveScene || source.clip == null || frame < 0) return;
            if (firstDecoded < 0)
            {
                firstDecoded = frame;
                SaveDecodedImage(source, "first");
            }
            long middle = (long)source.clip.frameCount / 2;
            if (middleDecoded < 0 || Math.Abs(frame - middle) < Math.Abs(middleDecoded - middle))
                middleDecoded = frame;
            if (Math.Abs(frame-middle) <= 1 && frame == middleDecoded) SaveDecodedImage(source, "middle");
            lastDecoded = frame;
            if (frame >= (long)source.clip.frameCount-3) SaveDecodedImage(source, "last");
        }

        void SaveDecodedImage(VideoPlayer source, string moment)
        {
            if (filmProofDirectory == null || source.texture == null) return;
            var texture = source.texture;
            var target = RenderTexture.GetTemporary(texture.width,texture.height,0,RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active;
            var image = new Texture2D(texture.width,texture.height,TextureFormat.RGB24,false);
            try
            {
                Graphics.Blit(texture,target);
                RenderTexture.active=target;
                image.ReadPixels(new Rect(0,0,target.width,target.height),0,0);
                File.WriteAllBytes(Path.Combine(filmProofDirectory,$"{Shot:00}-{moment}.jpg"),image.EncodeToJPG(90));
            }
            finally
            {
                RenderTexture.active=previous;
                RenderTexture.ReleaseTemporary(target);
                Destroy(image);
            }
        }

        private void OnEnd(VideoPlayer source)
        {
            if (LiveScene && source.sendFrameReadyEvents)
                Debug.Log($"STARQUEST STORY ORIGINAL {Shot:00} first={firstDecoded} middle={middleDecoded} last={lastDecoded} total={source.clip.frameCount} soundtrack={FilmAudioRouted} naturalEnd=true");
            Stop();
        }

        private void OnError(VideoPlayer _, string message)
        {
            Debug.LogWarning($"StarQuest cutscene playback: {message}");
            Stop();
        }

        private void CreateScreen()
        {
            var shader = Resources.Load<Shader>("StarQuestCinematicScreen");
            CreateDome(shader);
            var screen = new GameObject("Cinema titles and subtitles", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            canvas = screen.GetComponent<Canvas>();
            screenVisibility = screen.GetComponent<CanvasGroup>();
            screen.SetActive(false);
            canvas.sortingOrder = 100;
            var frame = new GameObject("Title safe area", typeof(RectTransform), typeof(AspectRatioFitter));
            frame.transform.SetParent(screen.transform, false);
            if (shader != null)
            {
                screenMaterial = new Material(shader);
            }
            var fit = frame.GetComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 16f / 9f;

            headsetControls = new GameObject("Cinema controls", typeof(RectTransform), typeof(Text), typeof(Shadow))
                .GetComponent<Text>();
            headsetControls.transform.SetParent(frame.transform, false);
            headsetControls.rectTransform.anchorMin = new Vector2(.55f, .025f);
            headsetControls.rectTransform.anchorMax = new Vector2(.97f, .105f);
            headsetControls.rectTransform.sizeDelta = Vector2.zero;
            headsetControls.font = MillChineseFont.Face;
            headsetControls.fontSize = 22;
            headsetControls.alignment = TextAnchor.MiddleRight;
            headsetControls.color = new Color(1f, .92f, .74f);
            headsetControls.raycastTarget = false;
            if (screenMaterial != null)
                headsetControls.material = screenMaterial;
            headsetControls.gameObject.SetActive(false);

            title = new GameObject("StarQuest title", typeof(RectTransform)).GetComponent<RectTransform>();
            title.SetParent(frame.transform, false);
            title.anchorMin = new Vector2(0, .49f);
            title.anchorMax = new Vector2(1, .81f);
            title.sizeDelta = Vector2.zero;
            wordmark = new GameObject("StarQuest", typeof(RectTransform), typeof(Text), typeof(Shadow)).GetComponent<Text>();
            wordmark.transform.SetParent(title, false);
            wordmark.rectTransform.anchorMin = new Vector2(.17f, .34f);
            wordmark.rectTransform.anchorMax = new Vector2(.83f, .95f);
            wordmark.rectTransform.sizeDelta = Vector2.zero;
            wordmark.font = MillChineseFont.Face;
            wordmark.fontStyle = FontStyle.Bold;
            wordmark.alignment = TextAnchor.MiddleCenter;
            wordmark.resizeTextForBestFit = true;
            wordmark.resizeTextMinSize = 12;
            wordmark.resizeTextMaxSize = 200;
            wordmark.text = "摘 星";
            wordmark.raycastTarget = false;
            if (screenMaterial != null)
                wordmark.material = screenMaterial;
            wordmark.GetComponent<Shadow>().effectColor = new Color(.08f, .04f, .02f, .85f);
            englishTitle = Instantiate(wordmark,title);
            englishTitle.name = "StarQuest maker's inscription";
            englishTitle.text = "S T A R Q U E S T";
            englishTitle.fontStyle = FontStyle.Normal;
            englishTitle.rectTransform.anchorMin = new Vector2(.28f,.02f);
            englishTitle.rectTransform.anchorMax = new Vector2(.72f,.21f);
            englishTitle.resizeTextMaxSize = 44;
            titleRule = TitleLight("Brass line", new Vector2(.5f, .29f));
            for (int i = 0; i < sparks.Length; i++)
                sparks[i] = TitleLight("Trail light", new Vector2(.5f, .29f));
            title.gameObject.SetActive(false);

            var captionObject = new GameObject("Chinese subtitle", typeof(RectTransform), typeof(Image));
            captionObject.transform.SetParent(frame.transform, false);
            captionPanel = captionObject.GetComponent<Image>();
            captionPanel.rectTransform.anchorMin = new Vector2(.09f, .315f);
            captionPanel.rectTransform.anchorMax = new Vector2(.91f, .435f);
            captionPanel.rectTransform.sizeDelta = Vector2.zero;
            captionPanel.color = new Color(.015f, .014f, .022f, .85f);
            captionPanel.raycastTarget = false;
            if (screenMaterial != null)
                captionPanel.material = screenMaterial;
            captionText = new GameObject("Chinese subtitle text", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            captionText.transform.SetParent(captionPanel.transform, false);
            captionText.rectTransform.anchorMin = Vector2.zero;
            captionText.rectTransform.anchorMax = Vector2.one;
            captionText.rectTransform.offsetMin = new Vector2(12f, 4f);
            captionText.rectTransform.offsetMax = new Vector2(-12f, -4f);
            captionText.font = MillChineseFont.Face;
            captionText.alignment = TextAnchor.MiddleCenter;
            captionText.color = new Color(1f, .985f, .94f, 1f);
            captionText.resizeTextForBestFit = true;
            captionText.resizeTextMinSize = 18;
            captionText.resizeTextMaxSize = 36;
            captionText.raycastTarget = false;
            if (screenMaterial != null)
                captionText.material = screenMaterial;
            captionPanel.gameObject.SetActive(false);
        }

        private Image TitleLight(string name, Vector2 anchor)
        {
            var light = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            light.transform.SetParent(title, false);
            light.rectTransform.anchorMin = light.rectTransform.anchorMax = anchor;
            light.raycastTarget = false;
            if (screenMaterial != null) light.material = screenMaterial;
            return light;
        }

        private void AnimateTitle(float time, float length)
        {
            bool closing = shotNumber == 10;
            float onset = closing ? Mathf.Max(0f, length - 3.6f) : .2f;
            float elapsed = time - onset;
            bool visible = (shotNumber == 1 || closing) && elapsed >= 0 && elapsed < 3.6f;
            if (title.gameObject.activeSelf != visible)
                title.gameObject.SetActive(visible);
            if (!visible)
                return;

            float fade = Mathf.Clamp01((3.6f - elapsed) / .55f);
            float reveal = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.45f, 1.3f, elapsed));
            ReadableTitle = fade * reveal >= .95f ? shotNumber : 0;
            float width = title.rect.width;
            float height = title.rect.height;
            wordmark.color = new Color(1f, .94f, .81f, fade * reveal);
            englishTitle.color = new Color(.98f,.86f,.63f,fade*reveal);
            titleRule.color = new Color(.98f, .68f, .35f, fade * reveal);
            titleRule.rectTransform.sizeDelta = new Vector2(width * .24f * (ReducedMotion ? 1f : reveal), Mathf.Max(1, height * .006f));
            for (int i = 0; i < sparks.Length; i++)
            {
                bool input = i < 6;
                float settle = ReducedMotion ? 0 : 1f-Mathf.SmoothStep(0,1,Mathf.Clamp01(elapsed/1.7f));
                float degrees = (i%6)*60f + (closing ? -1 : 1)*settle*(input ? 20f : -4f);
                float angle = degrees*Mathf.Deg2Rad;
                float radius = height*(input ? .038f : .053f);
                var center = new Vector2(width*(input ? -.135f : .135f),0);
                sparks[i].rectTransform.anchoredPosition = center + new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*radius;
                sparks[i].rectTransform.sizeDelta = new Vector2(height*.024f,Mathf.Max(1,height*.007f));
                sparks[i].rectTransform.localRotation = Quaternion.Euler(0,0,degrees);
                sparks[i].color = new Color(1f,.72f,.36f,fade*reveal);
            }
        }

        private void CreateDome(Shader shader)
        {
            var shell = new GameObject("World-locked cinema dome", typeof(MeshFilter), typeof(MeshRenderer));
            shell.SetActive(false);
            dome = shell.transform;
            domeMaterial = new Material(shader) { renderQueue = (int)RenderQueue.Overlay - 10 };
            domeMesh = new Mesh { name = "Angular cinema projection" };
            domeMesh.MarkDynamic();
            shell.GetComponent<MeshFilter>().sharedMesh = domeMesh;
            domeRenderer = shell.GetComponent<MeshRenderer>();
            SetSurface(domeRenderer, domeMaterial);

            var sky = new GameObject("Complete 360 cinema environment", typeof(MeshFilter), typeof(MeshRenderer));
            surround = sky.transform;
            surround.SetParent(dome, false);
            surroundMesh = new Mesh { name = "Equirectangular cinema environment" };
            surroundMesh.MarkDynamic();
            sky.GetComponent<MeshFilter>().sharedMesh = surroundMesh;
            surroundMaterial = new Material(shader) { renderQueue = (int)RenderQueue.Overlay - 11 };
            SetSurface(sky.GetComponent<MeshRenderer>(), surroundMaterial);
            loadingSky = new Texture2D(2, 2, TextureFormat.RGB24, false);
            loadingSky.SetPixels(new[] { new Color(.08f,.055f,.035f), new Color(.08f,.055f,.035f),
                new Color(.075f,.096f,.135f), new Color(.075f,.096f,.135f) });
            loadingSky.Apply(false, true);
        }

        private static void SetSurface(MeshRenderer renderer, Material material)
        {
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.allowOcclusionWhenDynamic = false;
        }

        private void UseSurround(string name)
        {
            surroundName = name;
            if (surroundTextures.TryGetValue(name, out Texture2D texture))
                surroundMaterial.mainTexture = texture;
            else
            {
                surroundMaterial.mainTexture = loadingSky;
                surroundLoad = StartCoroutine(LoadSurround(name));
            }
        }

        private IEnumerator LoadSurround(string name)
        {
            string path = Application.streamingAssetsPath + "/StarQuestPanoramas/" + name + ".jpg";
            string url = path.StartsWith("jar:", StringComparison.Ordinal) ? path : new Uri(path).AbsoluteUri;
            using var request = UnityWebRequest.Get(url);
            yield return request.SendWebRequest();
            surroundLoad = null;
            if (!Active || surroundName != name) yield break;
            if (request.result == UnityWebRequest.Result.Success)
            {
                var texture = new Texture2D(2, 2, TextureFormat.RGB24, true) { name = name + " 360 cinema" };
                if (texture.LoadImage(request.downloadHandler.data, true) && texture.width == 2 * texture.height)
                {
                    texture.wrapModeU = TextureWrapMode.Repeat;
                    texture.wrapModeV = TextureWrapMode.Clamp;
                    surroundTextures.Add(name, texture);
                    surroundMaterial.mainTexture = texture;
                    yield break;
                }
                Destroy(texture);
            }
            Debug.LogError("STARQUEST CINEMA: could not load the 2:1 environment " + name);
        }

        private void MapDome(float halfWidth, float halfHeight)
        {
            int stride = DomeColumns + 1;
            int vertexCount = stride * (DomeRows + 1);
            var points = new Vector3[vertexCount];
            var uv = new Vector2[vertexCount];
            bool buildSurround = surroundMesh.vertexCount == 0;
            float aspect = (float)player.clip.width / player.clip.height;
            var skyUV = buildSurround ? new Vector2[vertexCount] : null;
            var triangles = new int[DomeColumns * DomeRows * 6];
            domeColors = new Color32[vertexCount];
            filmCoverage = new byte[vertexCount];
            if (buildSurround) surroundColors = new Color32[vertexCount];
            for (int y = 0; y <= DomeRows; y++)
            {
                float latitude = Mathf.PI * ((float)y / DomeRows - .5f);
                float ring = Mathf.Cos(latitude);
                float filmV = latitude / halfHeight;
                float verticalEdge = FilmEdge(filmV);
                for (int x = 0; x <= DomeColumns; x++)
                {
                    float longitude = Mathf.PI * (2f * x / DomeColumns - 1f);
                    float filmU = longitude / halfWidth;
                    int vertex = y * stride + x;
                    points[vertex] = .5f * new Vector3(ring * Mathf.Sin(longitude), Mathf.Sin(latitude), ring * Mathf.Cos(longitude));
                    uv[vertex] = new Vector2(Mathf.Clamp01(filmU * .5f + .5f), Mathf.Clamp01(filmV * .5f + .5f));
                    float coverage = fullPanorama ? 1f : FilmEdge(filmU) * verticalEdge;
                    if (liveScene)
                    {
                        Vector3 direction = points[vertex]*2f;
                        // Leave moving source pixels available past the sides for the
                        // transition. Clamping at 90 degrees would smear the outermost pixel.
                        Vector2 radial = new Vector2(direction.x,direction.y);
                        float polarAngle = Mathf.Acos(Mathf.Clamp(direction.z,-1f,1f));
                        Vector2 disc = radial.normalized * Mathf.Clamp01(polarAngle/(116f*Mathf.Deg2Rad));
                        float u = SquareCoordinate(disc.x,disc.y);
                        float v = SquareCoordinate(disc.y,disc.x);
                        v *= aspect/Mathf.Sqrt(1f+(aspect*aspect-1f)*v*v);
                        // A horizontal line in the source should stay straight when
                        // looking down at the street or up at the roof. Its elevation
                        // depends on pitch about the viewer's horizontal axis.
                        float elevation = Mathf.Atan2(direction.y,direction.z);
                        float m = Mathf.Clamp(elevation/(116f*Mathf.Deg2Rad),-1f,1f);
                        float row = m*aspect/Mathf.Sqrt(1f+(aspect*aspect-1f)*m*m);
                        float side = Mathf.InverseLerp(.42f,.90f,Mathf.Abs(direction.x));
                        v = Mathf.Lerp(row,v,Mathf.SmoothStep(0f,1f,side));
                        uv[vertex] = new Vector2(u,v)*.499f+Vector2.one*.5f;
                        coverage = Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(-.375f,0f,direction.z));
                    }
                    filmCoverage[vertex] = (byte)Mathf.RoundToInt(byte.MaxValue * coverage);
                    domeColors[vertex] = new Color32(255, 255, 255, (byte)(domeOpacity * filmCoverage[vertex] / 255));
                    if (buildSurround)
                    {
                        skyUV[vertex] = new Vector2((float)x / DomeColumns, (float)y / DomeRows);
                        surroundColors[vertex] = new Color32(255, 255, 255, domeOpacity);
                    }
                    if (x == DomeColumns || y == DomeRows) continue;
                    int index = (y * DomeColumns + x) * 6;
                    triangles[index] = vertex;
                    triangles[index + 1] = vertex + 1;
                    triangles[index + 2] = vertex + stride;
                    triangles[index + 3] = vertex + 1;
                    triangles[index + 4] = vertex + stride + 1;
                    triangles[index + 5] = vertex + stride;
                }
            }
            domeMesh.vertices = points;
            domeMesh.uv = uv;
            domeMesh.colors32 = domeColors;
            domeMesh.triangles = triangles;
            if (buildSurround)
            {
                surroundMesh.vertices = points;
                surroundMesh.uv = skyUV;
                surroundMesh.colors32 = surroundColors;
                surroundMesh.triangles = triangles;
            }
        }

        private static float FilmEdge(float angle) => Mathf.SmoothStep(1, 0, Mathf.InverseLerp(.73f, 1f, Mathf.Abs(angle)));

        // Inverse elliptical square-to-disc map, so the corners remain available when turning.
        static float SquareCoordinate(float a,float b)
        {
            float k=2f+a*a-b*b, t=2f*Mathf.Sqrt(2f)*a;
            return .5f*(Mathf.Sqrt(Mathf.Max(0f,k+t))-Mathf.Sqrt(Mathf.Max(0f,k-t)));
        }

        private void SetDomeOpacity(float opacity)
        {
            byte alpha = (byte)Mathf.RoundToInt(byte.MaxValue * opacity);
            if (domeOpacity == alpha) return;
            domeOpacity = alpha;
            for (int i = 0; i < domeColors.Length; i++)
            {
                domeColors[i].a = (byte)(alpha * filmCoverage[i] / 255);
                surroundColors[i].a = alpha;
            }
            domeMesh.colors32 = domeColors;
            surroundMesh.colors32 = surroundColors;
        }

        private void PlaceDome(bool headset)
        {
            Vector3 horizontal = Vector3.ProjectOnPlane(view.transform.forward, Vector3.up);
            if (horizontal.sqrMagnitude < 1e-4f) horizontal = Vector3.forward;
            float elevation = Mathf.Clamp(view.transform.forward.y, -.64f, .64f);
            Vector3 ahead = horizontal.normalized * Mathf.Sqrt(1f - elevation * elevation) + Vector3.up * elevation;
            Quaternion front = Quaternion.LookRotation(ahead, Vector3.up);
            // Only a conventional view needs pitch alignment. A true panorama has a level horizon.
            dome.SetPositionAndRotation(view.transform.position, fullPanorama ? Quaternion.LookRotation(horizontal) : front);
            dome.localScale = Vector3.one * Mathf.Min(24f, view.farClipPlane * .8f);
            surround.rotation = Quaternion.LookRotation(horizontal);
            float halfWidth = fullPanorama ? Mathf.PI : 68f * Mathf.Deg2Rad;
            float aspect = (float)player.clip.width / Mathf.Max(1, (float)player.clip.height);
            float halfHeight = fullPanorama ? Mathf.PI * .5f : Mathf.Clamp(halfWidth / aspect, .54f, 1.35f);
            MapDome(halfWidth, halfHeight);

            SetOverlay(headset, ahead, front);
        }

        void SetOverlay(bool headset, Vector3 ahead, Quaternion front)
        {
            var rect = (RectTransform)canvas.transform;
            canvas.renderMode = headset ? RenderMode.WorldSpace : RenderMode.ScreenSpaceOverlay;
            canvas.worldCamera = headset ? view : null;
            if (headset)
            {
                rect.SetParent(null, true);
                rect.position = view.transform.position + ahead * 2.15f;
                rect.rotation = front;
                rect.localScale = Vector3.one * .0028f;
                rect.sizeDelta = new Vector2(960, 540);
            }
            else
            {
                rect.SetParent(null, false);
                rect.localRotation = Quaternion.identity;
                rect.localScale = Vector3.one;
                rect.localPosition = Vector3.zero;
                desktopHome = view.transform.rotation;
                desktopHomePosition = view.transform.position;
                lean = Vector2.zero;
                Vector3 original = view.transform.forward;
                desktopYaw = Mathf.Atan2(original.x, original.z) * Mathf.Rad2Deg;
                desktopPitch = -Mathf.Asin(Mathf.Clamp(original.y, -1f, 1f)) * Mathf.Rad2Deg;
                ownsDesktopView = true;
            }
        }

        private void OnDestroy()
        {
            LiveFinished = null;
            Stop();
            if (canvas != null)
                Destroy(canvas.gameObject);
            if (dome != null) Destroy(dome.gameObject);
            if (domeMesh != null) Destroy(domeMesh);
            if (domeMaterial != null) Destroy(domeMaterial);
            if (surroundMesh != null) Destroy(surroundMesh);
            if (surroundMaterial != null) Destroy(surroundMaterial);
            if (loadingSky != null) Destroy(loadingSky);
            foreach (Texture2D texture in surroundTextures.Values) Destroy(texture);
            if (screenMaterial != null)
                Destroy(screenMaterial);
        }
    }
}
