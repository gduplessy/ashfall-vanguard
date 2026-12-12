using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Ashfall
{
    /// <summary>Entry point. Builds camera, post-processing, UI root, and routes between screens.</summary>
    public class GameBoot : MonoBehaviour
    {
        public static GameBoot I { get; private set; }
        public Camera Cam { get; private set; }
        public RectTransform UiRoot { get; private set; }   // safe-area root
        public RectTransform UiFull { get; private set; }   // full-bleed root (backgrounds)
        public Canvas Canvas { get; private set; }
        public Volume Volume { get; private set; }

        GameObject _screen;

        void Awake()
        {
            I = this;
            QualitySettings.SetQualityLevel(QualitySettings.names.Length - 1, true);
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 120;           // Pixel 11 Pro panel max
            Screen.sleepTimeout = SleepTimeout.NeverSleep;

            Art.Init();
            SaveData.Load();
            BuildCamera();
            BuildPost();
            BuildUi();
            gameObject.AddComponent<Fx>();
            var sfx = gameObject.AddComponent<Sfx>();
            sfx.Muted = SaveData.Current.muted;
            ShowMenu();
        }

        void BuildCamera()
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            Cam = go.AddComponent<Camera>();
            Cam.orthographic = true;
            Cam.orthographicSize = 11.5f;
            Cam.clearFlags = CameraClearFlags.SolidColor;
            Cam.backgroundColor = new Color(0.03f, 0.03f, 0.04f);
            Cam.transform.position = new Vector3(0, 0, -10);
            var data = Cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
            go.AddComponent<CameraRig>();

            var light = new GameObject("Global Light").AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Global;
            light.intensity = 1f;
            light.color = Color.white;
        }

        void BuildPost()
        {
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp) urp.colorGradingMode = ColorGradingMode.LowDynamicRange;
            var go = new GameObject("Post");
            Volume = go.AddComponent<Volume>();
            Volume.isGlobal = true;
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            var bloom = p.Add<Bloom>(true);
            bloom.threshold.Override(0.9f); bloom.intensity.Override(1.1f); bloom.scatter.Override(0.72f);
            bloom.tint.Override(new Color(1f, 0.85f, 0.7f)); bloom.highQualityFiltering.Override(true);
            var tone = p.Add<Tonemapping>(true); tone.mode.Override(TonemappingMode.ACES);
            var ca = p.Add<ColorAdjustments>(true);
            ca.postExposure.Override(0.1f); ca.contrast.Override(14f); ca.saturation.Override(8f);
            var smh = p.Add<ShadowsMidtonesHighlights>(true);
            smh.shadows.Override(new Vector4(0.88f, 0.98f, 1.06f, 0f));
            smh.highlights.Override(new Vector4(1.06f, 1f, 0.9f, 0f));
            var vig = p.Add<Vignette>(true); vig.intensity.Override(0.3f); vig.smoothness.Override(0.45f);
            var chroma = p.Add<ChromaticAberration>(true); chroma.intensity.Override(0.06f);
            var grain = p.Add<FilmGrain>(true); grain.type.Override(FilmGrainLookup.Thin1); grain.intensity.Override(0.12f);
            Volume.profile = p;
        }

        void BuildUi()
        {
            var go = new GameObject("UI", typeof(RectTransform));
            Canvas = go.AddComponent<Canvas>();
            Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            Canvas.sortingOrder = 10;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 2400);
            scaler.matchWidthOrHeight = 0f;
            go.AddComponent<GraphicRaycaster>();
            UiFull = UI.Rect(go.transform, "Full").Fill();
            UiRoot = UI.Rect(go.transform, "Safe");
            UiRoot.gameObject.AddComponent<SafeAreaFitter>();

            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();
        }

        public bool IsActiveScreen(Component screen) => _screen != null && screen != null && _screen == screen.gameObject;

        public void Clear()
        {
            Time.timeScale = 1f;
            if (_screen != null) { _screen.SetActive(false); Destroy(_screen); _screen = null; }
            foreach (Transform t in UiFull) { t.gameObject.SetActive(false); Destroy(t.gameObject); }
            foreach (Transform t in UiRoot) { t.gameObject.SetActive(false); Destroy(t.gameObject); }
            Fx.I?.ClearAll();
            if (CameraRig.I) { CameraRig.I.Drift = false; CameraRig.I.ResetPos(); }
            if (Sfx.I) Sfx.I.Ambience(0);
        }

        GameObject NewScreen<T>() where T : Component
        {
            Clear();
            _screen = new GameObject(typeof(T).Name);
            _screen.AddComponent<T>();
            return _screen;
        }

        public void ShowMenu() => NewScreen<MenuScreen>();
        public void ShowMap() { Art.RerollStageMap(); NewScreen<MapScreen>(); }
        public void ShowFormation(int level) { NewScreen<FormationScreen>().GetComponent<FormationScreen>().Init(level); }
        public void ShowEndlessFormation() { NewScreen<FormationScreen>().GetComponent<FormationScreen>().InitEndless(); }
        public void ShowBattle(int level)
        {
            // Regular zones: lane push. Boss zones: real-time arena.
            if (Sim.Campaign.Get(level).IsBoss) NewScreen<ArenaScreen>().GetComponent<ArenaScreen>().Init(level);
            else NewScreen<LaneScreen>().GetComponent<LaneScreen>().Init(level);
        }
        public void ShowEndlessBattle() { NewScreen<LaneScreen>().GetComponent<LaneScreen>().InitEndless(); }
        public void ShowReport(Sim.BattleResult r, Sim.LevelDef level, System.Collections.Generic.List<string> notes)
        { NewScreen<ReportScreen>().GetComponent<ReportScreen>().Init(r, level, notes); }
    }
}
