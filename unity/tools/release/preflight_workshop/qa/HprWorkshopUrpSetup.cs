#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
public static class HprWorkshopUrpSetup
{
    const string Root="Assets/HprWorkshopPrivateUrp";
    public static void Run()
    {
        string output=Environment.GetEnvironmentVariable("HPR_WORKSHOP_OUT");
        string project=Directory.GetParent(Application.dataPath).FullName;
        if(!Application.isBatchMode||!Directory.Exists(output)||project!=output+"/project"||
           AssetDatabase.IsValidFolder(Root))throw new InvalidOperationException("Exact fresh private URP setup only.");
        AssetDatabase.CreateFolder("Assets","HprWorkshopPrivateUrp");
        var renderer=ScriptableObject.CreateInstance<UniversalRendererData>();
        AssetDatabase.CreateAsset(renderer,Root+"/Renderer.asset");
        var pipeline=UniversalRenderPipelineAsset.Create(renderer);
        AssetDatabase.CreateAsset(pipeline,Root+"/Pipeline.asset");
        AssetDatabase.SaveAssetIfDirty(renderer);AssetDatabase.SaveAssetIfDirty(pipeline);
        GraphicsSettings.defaultRenderPipeline=pipeline;QualitySettings.renderPipeline=null;
        if(!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset))
            throw new InvalidOperationException("Active URP required.");
        Debug.Log("HPR_WORKSHOP_PRIVATE_URP_SETUP_PASS");
    }
}
#endif
