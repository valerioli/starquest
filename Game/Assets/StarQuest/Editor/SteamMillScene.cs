using System;
using System.IO;
using StarQuest;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class SteamMillScene
{
    private const string ScenePath = "Assets/StarQuest/SteamMill.unity";
    private const string ModelPath = "Assets/StarQuest/Art/Esperanza.fbx";

    [MenuItem("StarQuest/Open Steam Mill")]
    public static void Open()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
        {
            EditorSceneManager.OpenScene(ScenePath);
            return;
        }
        Create();
    }

    private static void Create()
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        var effect = Shader.Find("StarQuest/Scale Transition");
        if (model == null || lit == null || effect == null)
            throw new BuildFailedException("Import Esperanza.fbx and the StarQuest shaders before creating the scene.");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var camera = new GameObject("Preview camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
        camera.tag = "MainCamera";
        camera.fieldOfView = 49f;
        camera.nearClipPlane = 0.045f;
        camera.farClipPlane = 125f;
        var game = new GameObject("Steam Mill", typeof(SteamMillPrototype)).GetComponent<SteamMillPrototype>();
        var setup = new SerializedObject(game);
        setup.FindProperty("engineModel").objectReferenceValue = model;
        setup.FindProperty("litShader").objectReferenceValue = lit;
        setup.FindProperty("transitionShader").objectReferenceValue = effect;
        setup.FindProperty("view").objectReferenceValue = camera;
        setup.ApplyModifiedPropertiesWithoutUndo();
        if (!EditorSceneManager.SaveScene(scene, ScenePath))
            throw new BuildFailedException("Unable to save the Steam Mill scene.");
    }

    public static void BuildWindows()
    {
        Open();
        var args = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(args, "-buildOutput");
        if (index < 0 || index + 1 >= args.Length)
            throw new BuildFailedException("Supply -buildOutput with a Windows executable path.");
        string output = Path.GetFullPath(args[index + 1]);
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            target = BuildTarget.StandaloneWindows64,
            locationPathName = output,
            scenes = new[] { ScenePath }
        });
        if (report.summary.result != BuildResult.Succeeded)
            throw new BuildFailedException("Steam Mill desktop build failed.");
    }
}
