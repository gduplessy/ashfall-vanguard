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

            bool fullRun = System.Environment.GetEnvironmentVariable("ASHFALL_FULL_RUN") == "1";
            string route = System.Environment.GetEnvironmentVariable("ASHFALL_LANE_ROUTE");
            bool mixed = route == "Mixed";
            foreach (int zone in new[] { 1, 5 })
            {
                bool lane = zone == 1;
                string mode = lane ? "lane" : "arena";
                bool crossings = lane && (mixed || route == "Clean");
                int clipFrames = crossings ? 540 : 450;
                Random.InitState(20261213);
                boot.ShowBattle(zone);
                bool settled = false;
                for (int i = 0; i < (fullRun ? 3600 : clipFrames); i++)
                {
                    float t = i / 30f;
                    Vector2 p = lane
                        ? new Vector2(t < 2f ? 0.5f - 0.19f * Mathf.Sin(Mathf.Clamp01((t - 0.2f) / 1.8f) * Mathf.PI) : 0.5f + 0.26f * Mathf.Sin((t - 2) * 1.15f), 0.29f + 0.04f * Mathf.Sin(t))
                        : new Vector2(Mathf.Lerp(0.25f, 0.58f, (t - 3.2f) * 1.5f), 0.30f);
                    // Both traces share the first rescue. Mixed holds the left lane too
                    // long at the second barrier, then blends back into the same drag.
                    if (lane && mixed && t > 12.25f && t < 16f)
                    {
                        float commit = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(12.25f, 12.8f, t));
                        float recover = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(14.76f, 16f, t));
                        p.x = Mathf.Lerp(p.x, 0.32f, commit * (1f - recover));
                    }
                    var state = new MouseState { position = new Vector2(p.x * frame.width, p.y * frame.height) };
                    bool pressed = lane ? i >= 6 && i < (fullRun ? 3000 : crossings ? clipFrames : 420) : i >= 96 && i < 118;
                    InputSystem.QueueStateEvent(mouse, state.WithButton(MouseButton.Left, pressed));
                    yield return end;
                    if (i < clipFrames) Snapshot(mode + i.ToString("D4"));
                    if (!fullRun || i < clipFrames || i % 15 != 0) continue;
                    if (i % 150 == 0) Snapshot("long-" + mode + "-" + i.ToString("D4"));
                    if (!Object.FindFirstObjectByType<ReportScreen>()) continue;
                    for (int j = 0; j < 15; j++) yield return end;
                    Snapshot("result-" + mode);
                    Debug.Log("Settlement " + mode + " at frame " + i);
                    settled = true;
                    break;
                }
                if (fullRun && !settled)
                    throw new System.InvalidOperationException("No report within 120 seconds for " + mode);
            }
            // Isolated report fixtures exercise the normal settlement and navigation code.
            // This capture uses an in-memory save, never the player's campaign.
            SaveData.Load();
            var firstZone = Ashfall.Sim.Campaign.Get(1);
            var result = new Ashfall.Sim.BattleResult { Winner = Ashfall.Sim.Side.Player, Rounds = 73, Stars = 3 };
            foreach (var squad in SaveData.Current.BuildMarch())
                result.Squads.Add(new Ashfall.Sim.SquadResult
                {
                    Side = Ashfall.Sim.Side.Player, UnitId = squad.UnitId, HeroId = squad.HeroId, Tier = squad.Tier,
                    Initial = squad.Count, Survivors = squad.Count - 8, Wounded = 6, Dead = 2
                });
            result.Squads.Add(new Ashfall.Sim.SquadResult { Side = Ashfall.Sim.Side.Enemy, UnitId = "shambler", Dead = 84 });
            SaveData.Current.RecordZoneWin(1, 73, 21, 1f, false);
            var notes = SaveData.Current.Apply(result, firstZone);
            notes.Insert(0, "NEW BEST!   Finished with 48 soldiers · 84 kills · Rifle");
            boot.ShowReport(result, firstZone, notes);
            for (int i = 0; i < 8; i++) yield return end;
            Snapshot("victory");
            Press("nextZone");
            for (int i = 0; i < 8; i++) yield return end;
            Snapshot("nextZone");
            boot.ShowMap();
            for (int i = 0; i < 8; i++) yield return end;
            Snapshot("ratedMap");
            var nextZone = Ashfall.Sim.Campaign.Get(2);
            var loss = new Ashfall.Sim.BattleResult { Winner = Ashfall.Sim.Side.Enemy, Rounds = 45 };
            loss.Squads.AddRange(result.Squads);
            var defeat = SaveData.Current.Apply(loss, nextZone);
            defeat.Insert(0, "Finished with 0 soldiers (peak 42) · 84 kills · best combo x14 · Trench Shotgun");
            boot.ShowReport(loss, nextZone, defeat);
            for (int i = 0; i < 8; i++) yield return end;
            Snapshot("defeat");
            boot.Cam.targetTexture = null;
            target.Release();
            Destroy(target);
            Destroy(frame);
            Application.Quit();
        }
    }
}
#endif
