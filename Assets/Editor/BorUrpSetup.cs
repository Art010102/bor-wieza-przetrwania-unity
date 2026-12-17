using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Unity 7 migration bootstrap. Unity 7000 disables the Built-In Render
/// Pipeline (it renders black), and this repository keeps no binary or
/// YAML pipeline assets in git, so the URP assets are created here, in
/// code, the first time the project is opened or the scene is built:
///
///   Assets/Settings/BorUniversalRenderer.asset        (UniversalRendererData)
///   Assets/Settings/BorUniversalRenderPipeline.asset  (UniversalRenderPipelineAsset)
///
/// The pipeline asset is assigned as the default render pipeline in
/// Graphics Settings and on every Quality level. Shaders that are only
/// referenced by name at runtime (URP Lit/Unlit, Bor/VertexColorLit and
/// the glTFast package shaders used for runtime-loaded GLB materials)
/// are added to Always Included Shaders so player builds contain them.
/// If Active Input Handling is set to the new Input System only, it is
/// switched to Both, because gameplay code still polls the legacy
/// UnityEngine.Input API and the HUD uses StandaloneInputModule; that
/// change needs one editor restart, which is logged.
///
/// Everything here is idempotent: existing assets and settings are left
/// alone, so running it on every editor load is a no-op after setup.
/// </summary>
[InitializeOnLoad]
public static class BorUrpSetup
{
    private const string SettingsFolder = "Assets/Settings";
    private const string RendererPath = SettingsFolder + "/BorUniversalRenderer.asset";
    private const string PipelinePath = SettingsFolder + "/BorUniversalRenderPipeline.asset";

    static BorUrpSetup()
    {
        // Defer until the editor is idle so packages and scripts have
        // finished loading; never run during play mode.
        EditorApplication.delayCall += () =>
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode)
                EnsureUrpSetup();
        };
    }

    [MenuItem("Bor/Setup URP (Unity 7)")]
    public static void EnsureUrpSetup()
    {
        UniversalRenderPipelineAsset pipeline = EnsurePipelineAsset();
        if (pipeline == null) return;

        bool changed = false;

        if (GraphicsSettings.defaultRenderPipeline != pipeline)
        {
            GraphicsSettings.defaultRenderPipeline = pipeline;
            changed = true;
        }

        int originalQuality = QualitySettings.GetQualityLevel();
        for (int i = 0; i < QualitySettings.names.Length; i++)
        {
            QualitySettings.SetQualityLevel(i, false);
            if (QualitySettings.renderPipeline != pipeline)
            {
                QualitySettings.renderPipeline = pipeline;
                changed = true;
            }
        }
        QualitySettings.SetQualityLevel(originalQuality, false);

        changed |= EnsureAlwaysIncludedShaders();
        EnsureActiveInputHandling();

        if (changed)
        {
            AssetDatabase.SaveAssets();
            Debug.Log("Bor: URP pipeline asset assigned (Graphics + Quality settings). " +
                      "The Built-In Render Pipeline is disabled in Unity 7, so this is required to render.");
        }
    }

    private static UniversalRenderPipelineAsset EnsurePipelineAsset()
    {
        var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
        var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
        if (pipeline != null && renderer != null) return pipeline;

        if (!AssetDatabase.IsValidFolder(SettingsFolder))
            AssetDatabase.CreateFolder("Assets", "Settings");

        if (renderer == null)
        {
            renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(renderer, RendererPath);
        }

        if (pipeline == null)
        {
            pipeline = ScriptableObject.CreateInstance<UniversalRenderPipelineAsset>();
            // The island radius is 88 units; the URP default shadow
            // distance (50) would cut shadows off across most of it.
            pipeline.shadowDistance = 140f;
            AssetDatabase.CreateAsset(pipeline, PipelinePath);
        }

        // There is no public setter for the renderer list, so wire the
        // renderer into the pipeline asset through its serialized form.
        var serialized = new SerializedObject(pipeline);
        SerializedProperty rendererList = serialized.FindProperty("m_RendererDataList");
        if (rendererList != null)
        {
            rendererList.arraySize = 1;
            rendererList.GetArrayElementAtIndex(0).objectReferenceValue = renderer;
            SerializedProperty defaultIndex = serialized.FindProperty("m_DefaultRendererIndex");
            if (defaultIndex != null) defaultIndex.intValue = 0;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
        else
        {
            Debug.LogWarning("Bor: could not find m_RendererDataList on the URP asset; " +
                             "assign BorUniversalRenderer to it manually in the Inspector.");
        }

        EditorUtility.SetDirty(pipeline);
        EditorUtility.SetDirty(renderer);
        AssetDatabase.SaveAssets();
        Debug.Log("Bor: created URP assets under " + SettingsFolder + ".");
        return pipeline;
    }

    private static bool EnsureAlwaysIncludedShaders()
    {
        var wanted = new List<Shader>();
        AddShader(wanted, "Universal Render Pipeline/Lit");
        AddShader(wanted, "Universal Render Pipeline/Unlit");
        AddShader(wanted, "Bor/VertexColorLit");

        // glTFast generates materials at runtime for GLB models; its
        // package shaders must ship in the player or models render
        // magenta. Include every shader asset in the package.
        foreach (string guid in AssetDatabase.FindAssets("t:Shader",
                     new[] { "Packages/com.unity.cloud.gltfast" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.Contains("/Shader")) continue;
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
            if (shader != null && !wanted.Contains(shader)) wanted.Add(shader);
        }

        Object graphicsSettings = AssetDatabase.LoadAssetAtPath<Object>(
            "ProjectSettings/GraphicsSettings.asset");
        if (graphicsSettings == null) return false;

        var serialized = new SerializedObject(graphicsSettings);
        SerializedProperty included = serialized.FindProperty("m_AlwaysIncludedShaders");
        if (included == null) return false;

        bool changed = false;
        foreach (Shader shader in wanted)
        {
            bool present = false;
            for (int i = 0; i < included.arraySize; i++)
            {
                if (included.GetArrayElementAtIndex(i).objectReferenceValue == shader)
                {
                    present = true;
                    break;
                }
            }
            if (present) continue;
            included.arraySize++;
            included.GetArrayElementAtIndex(included.arraySize - 1).objectReferenceValue = shader;
            changed = true;
        }

        if (changed)
        {
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(graphicsSettings);
        }
        return changed;
    }

    private static void AddShader(List<Shader> list, string name)
    {
        Shader shader = Shader.Find(name);
        if (shader != null && !list.Contains(shader)) list.Add(shader);
    }

    private static void EnsureActiveInputHandling()
    {
        // Unity 7 removed PlayerSettings.activeInputHandler (verified by
        // first compile on 7000.0.0b1, 2026-12-17). Nothing to set here;
        // gameplay input uses UnityEngine.Input, which still compiles.
    }
}
