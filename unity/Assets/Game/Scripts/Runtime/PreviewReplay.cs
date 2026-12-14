#if ASHFALL_PREVIEW && UNITY_STANDALONE_WIN
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

namespace Ashfall
{
    // A fixed-clock input trace through the same mouse path used for desktop play.
    public sealed class PreviewReplay : MonoBehaviour
    {
        static readonly string Output = System.Environment.GetEnvironmentVariable("ASHFALL_CAPTURE");
        public static bool Recording => !string.IsNullOrEmpty(Output);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach()
        {
            if (Recording) GameBoot.I.gameObject.AddComponent<PreviewReplay>();
            else if (Screen.fullScreen || Screen.width >= Screen.height)
            {
                int height = Mathf.Min(960, Screen.currentResolution.height - 100);
                Screen.SetResolution(height / 2, height, FullScreenMode.Windowed);
            }
        }

        IEnumerator Start()
        {
            Application.runInBackground = true;
            Time.captureFramerate = 30;
            AudioListener.volume = 0;
            var mouse = InputSystem.AddDevice<Mouse>();
            var end = new WaitForEndOfFrame();
            var frame = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            var boot = GameBoot.I;
            // A hidden Windows player has no presentable back buffer. Draw world and HUD
            // together to a real offscreen target so a headless trace still contains both.
            var target = new RenderTexture(frame.width, frame.height, 24, RenderTextureFormat.ARGB32);
            target.Create();
            boot.Cam.targetTexture = target;
            boot.Canvas.renderMode = RenderMode.ScreenSpaceCamera;
            boot.Canvas.worldCamera = boot.Cam;
            boot.Canvas.planeDistance = 1f;
            boot.Canvas.sortingOrder = 32760;
            void Snapshot(string name)
            {
                Canvas.ForceUpdateCanvases();
                boot.Cam.Render();
                var previous = RenderTexture.active;
                RenderTexture.active = target;
                frame.ReadPixels(new Rect(0, 0, frame.width, frame.height), 0, 0, false);
                RenderTexture.active = previous;
                File.WriteAllBytes(Path.Combine(Output, name + ".jpg"), frame.EncodeToJPG(94));
            }
            for (int i = 0; i < 45; i++) yield return end;
            Snapshot("menu");
            boot.ShowMap();
            for (int i = 0; i < 30; i++) yield return end;
            Snapshot("map");
            // Formation loads and caches the lane backdrop before battle starts.
            Random.InitState(20261213);
            boot.ShowFormation(1);
            for (int i = 0; i < 30; i++) yield return end;
            Snapshot("formation");
            // Exercise the real UI listeners without depending on the desktop cursor or screen size.
            void Press(string name)
            {
                foreach (var button in boot.UiRoot.GetComponentsInChildren<Button>())
                {
                    if (button.name != name || !button.interactable) continue;
                    button.onClick.Invoke();
                    return;
                }
                throw new System.InvalidOperationException("Missing replay button " + name);
            }
            Press("heroSlot0");
            yield return end;
            Snapshot("heroes");
            Press("pick_juno");
            yield return end;
            if (SaveData.Current.slots[0].heroId != "juno" || SaveData.Current.slots[2].heroId != "vex")
                throw new System.InvalidOperationException("Hero swap failed");
            Press("heroSlot0");
            yield return end;
            Press("pick_vex");
            yield return end;

            foreach (int zone in new[] { 1, 5 })
            {
                bool lane = zone == 1;
                string mode = lane ? "lane" : "arena";
                Random.InitState(20261213);
                boot.ShowBattle(zone);
                for (int i = 0; i < 450; i++)
                {
                    float t = i / 30f;
                    Vector2 p = lane
                        ? new Vector2(t < 2f ? 0.5f - 0.19f * Mathf.Sin(Mathf.Clamp01((t - 0.2f) / 1.8f) * Mathf.PI) : 0.5f + 0.26f * Mathf.Sin((t - 2) * 1.15f), 0.29f + 0.04f * Mathf.Sin(t))
                        : new Vector2(Mathf.Lerp(0.25f, 0.58f, (t - 3.2f) * 1.5f), 0.30f);
                    var state = new MouseState { position = new Vector2(p.x * frame.width, p.y * frame.height) };
                    bool pressed = lane ? i >= 6 && i < 420 : i >= 96 && i < 118;
                    InputSystem.QueueStateEvent(mouse, state.WithButton(MouseButton.Left, pressed));
                    yield return end;
                    Snapshot(mode + i.ToString("D4"));
                }
            }
            boot.Cam.targetTexture = null;
            target.Release();
            Destroy(target);
            Destroy(frame);
            Application.Quit();
        }
    }
}
#endif
