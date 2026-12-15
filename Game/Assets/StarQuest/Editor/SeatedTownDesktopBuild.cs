#if UNITY_STANDALONE_WIN
using System;
using System.IO;
using StarQuest;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

public static class SeatedTownDesktopBuild
{
    const string SourceScene = "Assets/StarQuest/SeatedScaleStudy/HeroPreviewV6/SeatedHero.unity";
    const string BuildScene = "Assets/StarQuest/SeatedScaleStudy/DesktopTown.unity";

    public static void Build()
    {
        if (AssetDatabase.IsValidFolder("Assets/XR"))
            throw new InvalidOperationException("Use an isolated Windows project for the town player.");

        var args = Environment.GetCommandLineArgs();
        int outputIndex = Array.IndexOf(args, "-buildOutput");
        if (outputIndex < 0 || outputIndex + 1 == args.Length)
            throw new ArgumentException("Supply a Windows player path via -buildOutput.");
        string output = Path.GetFullPath(args[outputIndex + 1]);
        Directory.CreateDirectory(Path.GetDirectoryName(output));

        var scene = EditorSceneManager.OpenScene(SourceScene);
        var study = Object.FindFirstObjectByType<SeatedScalePrototype>();
        var hero = GameObject.Find("ReviewHeroV6");
        var animator = hero != null ? hero.GetComponentInChildren<Animator>() : null;
        var font = AssetDatabase.LoadAssetAtPath<Font>("Assets/StarQuest/Resources/StarQuestText/NotoSansSC-Regular.ttf");
        if (study == null || animator == null || font == null)
            throw new InvalidOperationException("The Windows preview needs the seated study, reviewed resident and Chinese font.");

        var guide = new SerializedObject(study.gameObject.AddComponent<SeatedTownDesktopPreview>());
        guide.FindProperty("study").objectReferenceValue = study;
        guide.FindProperty("resident").objectReferenceValue = animator;
        guide.FindProperty("font").objectReferenceValue = font;
        guide.ApplyModifiedPropertiesWithoutUndo();
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        if (!EditorSceneManager.SaveScene(scene, BuildScene, saveAsCopy: true))
            throw new InvalidOperationException("Could not save the isolated town build scene.");

        PlayerSettings.productName = "StarQuest Town Preview";
        PlayerSettings.defaultScreenWidth = 1280;
        PlayerSettings.defaultScreenHeight = 720;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { BuildScene },
            locationPathName = output,
            target = BuildTarget.StandaloneWindows64
        });
        if (report.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException($"Windows town build failed: {report.summary.result}");
        Debug.Log($"TOWN WINDOWS BUILD PASS: {output}");
    }
}
#endif
