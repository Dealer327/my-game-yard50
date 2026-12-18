using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class Yard50Build
{
    [MenuItem("Game/Build Yard50 for Windows")]
    public static void Windows()
    {
        string[] args = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(args,"-yardOutput");
        string output = Path.GetFullPath(index < 0 ? "Builds/Windows-Optimized" : args[index+1]);
        Directory.CreateDirectory(output);
        bool oldBake = PlayerSettings.bakeCollisionMeshes;
        bool oldSingle = PlayerSettings.forceSingleInstance;
        BuildReport report;
        try
        {
            PlayerSettings.bakeCollisionMeshes = true;
            PlayerSettings.forceSingleInstance = true;
            report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = new[] { "Assets/Scenes/Yard50.unity" },
                target = BuildTarget.StandaloneWindows64,
                locationPathName = Path.Combine(output,"USmertiEstLitso.exe"),
                options = BuildOptions.CompressWithLz4HC
            });
        }
        finally
        {
            PlayerSettings.bakeCollisionMeshes = oldBake;
            PlayerSettings.forceSingleInstance = oldSingle;
        }
        var result = report.summary;
        if (result.result != BuildResult.Succeeded)
            throw new Exception($"Yard50: {result.result}, errors: {result.totalErrors}");
        Debug.Log($"Yard50 WINDOWS OK: {result.totalSize} bytes, {result.totalTime}, warnings: {result.totalWarnings}");
    }
}

// Prepare static surfaces in Unity's build copy instead of cooking them on first play.
public sealed class YardSurfaceBake : IProcessSceneWithReport
{
    public int callbackOrder => 0;

    public void OnProcessScene(Scene scene, BuildReport report)
    {
        if (report==null || scene.path!="Assets/Scenes/Yard50.unity") return;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            var walker = root.GetComponentInChildren<YardWalker>();
            if (!walker) continue;
            if (!walker.TryGetComponent(out YardArcade arcade))
                arcade = walker.gameObject.AddComponent<YardArcade>();
            int count = arcade.PrepareForBuild();
            if (count==0) throw new BuildFailedException("Yard50: no static surfaces");
            Debug.Log($"Yard50: prepared {count} static colliders, bake={PlayerSettings.bakeCollisionMeshes}");
            return;
        }
        throw new BuildFailedException("Yard50: missing survivor");
    }
}
