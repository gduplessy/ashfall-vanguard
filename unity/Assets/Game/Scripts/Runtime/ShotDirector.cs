using System;
using System.Collections;
using System.IO;
using UnityEngine;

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

            g.ShowBattle(3);
            yield return Wait(2.0f); yield return Shot("lane_open");
            yield return Wait(5.0f); yield return Shot("lane_clash");
            yield return Wait(7.0f); yield return Shot("lane_late");

            g.ShowBattle(5);
            yield return Wait(3.0f); yield return Shot("arena_open");
            yield return Wait(7.0f); yield return Shot("arena_fight");

            g.ShowEndlessBattle();
            yield return Wait(10.0f); yield return Shot("endless");

            _manifest.Append("{\"id\":\"_end\"}\n]\n");
            File.WriteAllText(Path.Combine(_dir, "shots.json"), _manifest.ToString());
            Debug.Log("[Ashfall] ShotDirector done -> " + _dir);
            Application.Quit(0);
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
