using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

public static class PreviewBuild
{
    // Run with -buildTarget win64. Keep replay code out of normal player builds.
    public static void Windows()
    {
        var output = Path.GetFullPath("../Builds/Preview/Vanguard.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        var oldMode = PlayerSettings.fullScreenMode;
        int oldWidth = PlayerSettings.defaultScreenWidth, oldHeight = PlayerSettings.defaultScreenHeight;
        bool oldResize = PlayerSettings.resizableWindow;
        try
        {
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 480;
            PlayerSettings.defaultScreenHeight = 960;
            PlayerSettings.resizableWindow = true;
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Game/Scenes/Main.unity" },
                target = BuildTarget.StandaloneWindows64,
                locationPathName = output,
                extraScriptingDefines = new[] { "ASHFALL_PREVIEW" }
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException("Windows preview build failed");
        }
        finally
        {
            PlayerSettings.fullScreenMode = oldMode;
            PlayerSettings.defaultScreenWidth = oldWidth;
            PlayerSettings.defaultScreenHeight = oldHeight;
            PlayerSettings.resizableWindow = oldResize;
        }
    }
}
