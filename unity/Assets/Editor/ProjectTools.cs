using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Меню «Castle Defense»: создать сцену и собрать Windows-билд. Работает и из batchmode (-executeMethod).</summary>
public static class ProjectTools
{
    const string ScenePath = "Assets/Scenes/Main.unity";

    [MenuItem("Castle Defense/Setup Scene")]
    public static void Setup()
    {
        Directory.CreateDirectory("Assets/Scenes");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        new GameObject("Game").AddComponent<Game>();
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

        PlayerSettings.companyName = "CastleDefense";
        PlayerSettings.productName = "Castle Defense";
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 1320;
        PlayerSettings.defaultScreenHeight = 800;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = true;
        PlayerSettings.SplashScreen.show = false;
        AssetDatabase.SaveAssets();
        Debug.Log("[Setup] scene saved: " + ScenePath);
    }

    [MenuItem("Castle Defense/Build Windows")]
    public static void BuildWindows()
    {
        Setup();
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = "Build/CastleDefense.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None,
        });
        Debug.Log("[Build] result: " + report.summary.result + ", size " + report.summary.totalSize);
        if (Application.isBatchMode && report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
    }
}
