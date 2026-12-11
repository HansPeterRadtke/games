#if UNITY_EDITOR && UNITY_6000_6_OR_NEWER
using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
public static class HprResourcePracticeUrpSetup
{
 public static void Run(){
  const string Scope="/data/var/marketplace-account-setup/unity-producer-current/receipt-CALTASK_e3e9612deb8dc63ea4b6/play-urp";
  const string Root="Assets/HprPrivateResourcePracticePipeline";
  if(!Application.isBatchMode||Application.dataPath!=Scope+"/project/Assets"||AssetDatabase.IsValidFolder(Root))
    throw new InvalidOperationException("Exact new private URP fixture only");
  AssetDatabase.CreateFolder("Assets","HprPrivateResourcePracticePipeline");
  var renderer=ScriptableObject.CreateInstance<UniversalRendererData>();AssetDatabase.CreateAsset(renderer,Root+"/Renderer.asset");
  var pipeline=UniversalRenderPipelineAsset.Create(renderer);AssetDatabase.CreateAsset(pipeline,Root+"/Pipeline.asset");
  AssetDatabase.SaveAssets();GraphicsSettings.defaultRenderPipeline=pipeline;QualitySettings.renderPipeline=null;AssetDatabase.SaveAssets();
  if(GraphicsSettings.currentRenderPipeline!=pipeline)throw new InvalidOperationException("Expected active native URP");
  File.WriteAllText(Scope+"/pipeline-setup.txt",pipeline.GetType().FullName+"\n");
 }
}
#endif
