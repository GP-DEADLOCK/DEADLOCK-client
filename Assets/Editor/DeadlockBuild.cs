using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class DeadlockBuild
{
    const string ScenePath = "Assets/Laboratory.unity";

    [MenuItem("DEADLOCK/Create Laboratory Scene")]
    public static void Prepare()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var camera = new GameObject("Laboratory Camera");
        camera.tag = "MainCamera";
        var view = camera.AddComponent<Camera>();
        view.orthographic = true;
        view.backgroundColor = new Color(.045f, .068f, .08f);
        camera.AddComponent<AudioListener>();
        new GameObject("DEADLOCK").AddComponent<DeadlockView>();
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        PlayerSettings.productName = "DEADLOCK";
        PlayerSettings.defaultScreenWidth = 1200;
        PlayerSettings.defaultScreenHeight = 800;
        AssetDatabase.SaveAssets();
    }

    [MenuItem("DEADLOCK/Build Windows x64")]
    public static void BuildWindows()
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null) Prepare();
        var output = Path.GetFullPath(Path.Combine(Application.dataPath, "../../player/DEADLOCK.exe"));
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        var report = BuildPipeline.BuildPlayer(new[] { ScenePath }, output,
            BuildTarget.StandaloneWindows64, BuildOptions.None);
        if (report.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException($"Windows build result: {report.summary.result}");
    }
}

