using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Ashfall
{
    /// <summary>
    /// Deterministic screenshot harness for the gauntlet loop. Inert unless the player is launched with
    /// <c>-shots &lt;outDir&gt;</c>. Walks every screen, captures PNGs named by shot id, writes shots.json, then quits.
    /// Shot ids are stable: critics compare the same id across rounds.
    /// </summary>
    public class ShotDirector : MonoBehaviour
    {
        string _dir;
        readonly System.Text.StringBuilder _manifest = new System.Text.StringBuilder();

        public static bool TryStart(GameObject host)
        {
#if !(UNITY_STANDALONE || UNITY_EDITOR)
            return false; // harness is desktop-only; never reachable on device builds
#else
            string dir = Arg("-shots");
            if (string.IsNullOrEmpty(dir)) return false;
            var d = host.AddComponent<ShotDirector>();
            d._dir = dir;
            return true;
#endif
        }

        static string Arg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == name) return args[i + 1];
            return null;
        }

        IEnumerator Start()
        {
            Directory.CreateDirectory(_dir);
            // Never persist harness progress; unlock everything in memory so every screen is reachable.
            SaveData.Current.devUnlock = true;
            if (Sfx.I) Sfx.I.Muted = true;
            UnityEngine.Random.InitState(1337);
            _manifest.Append("[\n");
            yield return Wait(1.0f);

            var g = GameBoot.I;
            g.ShowMenu(); yield return Wait(1.5f); yield return Shot("menu");
            g.ShowMap(); yield return Wait(1.5f); yield return Shot("map");
            g.ShowFormation(3); yield return Wait(1.2f); yield return Shot("formation");

            // Lane battles need steering (gates, rescues, roadblocks); an idle squad dies in seconds.
            // Zone 1 + the same drag trace the gameplay preview harness uses (PreviewReplay) keeps runs comparable.
            g.ShowBattle(1);
            var steer = StartCoroutine(SteerLane(15f));
            yield return Wait(2.0f); yield return Shot("lane_open");
            yield return Wait(5.0f); yield return Shot("lane_clash");
            yield return Wait(6.5f); yield return Shot("lane_late");
            StopCoroutine(steer); Release();

            g.ShowBattle(5);
            yield return Wait(3.0f); yield return Shot("arena_open");
            yield return Wait(7.0f); yield return Shot("arena_fight");

            g.ShowEndlessBattle();
            steer = StartCoroutine(SteerLane(12f));
            yield return Wait(10.0f); yield return Shot("endless");
            StopCoroutine(steer); Release();

            _manifest.Append("{\"id\":\"_end\"}\n]\n");
            File.WriteAllText(Path.Combine(_dir, "shots.json"), _manifest.ToString());
            Debug.Log("[Ashfall] ShotDirector done -> " + _dir);
            Application.Quit(0);
        }

        Mouse _mouse;

        /// <summary>Drags the squad along PreviewReplay's lane trace (normalized screen coords, real time).</summary>
        IEnumerator SteerLane(float seconds)
        {
            if (_mouse == null) _mouse = InputSystem.AddDevice<Mouse>();
            float t0 = Time.realtimeSinceStartup;
            while (true)
            {
                float t = Time.realtimeSinceStartup - t0;
                float x = t < 2f ? 0.5f - 0.19f * Mathf.Sin(Mathf.Clamp01((t - 0.2f) / 1.8f) * Mathf.PI) : 0.5f + 0.26f * Mathf.Sin((t - 2) * 1.15f);
                float y = 0.29f + 0.04f * Mathf.Sin(t);
                var state = new MouseState { position = new Vector2(x * Screen.width, y * Screen.height) };
                InputSystem.QueueStateEvent(_mouse, state.WithButton(MouseButton.Left, t >= 0.2f && t < seconds));
                yield return null;
            }
        }

        void Release()
        {
            if (_mouse != null) InputSystem.QueueStateEvent(_mouse, new MouseState().WithButton(MouseButton.Left, false));
        }

        static IEnumerator Wait(float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end) yield return null;
        }

        IEnumerator Shot(string id)
        {
            yield return new WaitForEndOfFrame();
            string path = Path.Combine(_dir, id + ".png");
            ScreenCapture.CaptureScreenshot(path, 2);
            yield return null; yield return null;
            _manifest.Append("{\"id\":\"").Append(id).Append("\",\"file\":\"").Append(id).Append(".png\",\"t\":")
                     .Append(Time.realtimeSinceStartup.ToString("F1", System.Globalization.CultureInfo.InvariantCulture)).Append("},\n");
        }
    }
}
