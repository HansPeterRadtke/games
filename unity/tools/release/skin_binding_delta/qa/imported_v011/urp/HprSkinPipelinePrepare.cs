#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
public static class HprSkinPipelinePrepare {
 public static void Run() {
  if(Application.dataPath!="/data/tmp/hpr-private-native-candidate-skin-6374633d-baseline/buyer/Assets"||!Application.isBatchMode)throw new Exception("Private exact fixture only");
  const string folder="Assets/HprPrivateUrpSkinQA";
  if(AssetDatabase.IsValidFolder(folder))throw new Exception("Fresh fixture required");
  AssetDatabase.CreateFolder("Assets","HprPrivateUrpSkinQA");
  var data=ScriptableObject.CreateInstance<UniversalRendererData>();
  AssetDatabase.CreateAsset(data,folder+"/Renderer.asset");
  var pipeline=UniversalRenderPipelineAsset.Create(data);
  AssetDatabase.CreateAsset(pipeline,folder+"/Pipeline.asset");
  AssetDatabase.SaveAssets();
  GraphicsSettings.defaultRenderPipeline=pipeline;QualitySettings.renderPipeline=null;
  if(GraphicsSettings.currentRenderPipeline!=pipeline)throw new Exception("Active native pipeline not set");
  AssetDatabase.SaveAssets();
  File.WriteAllText(Path.Combine(Environment.GetEnvironmentVariable("HPR_SKIN_QA_OUT"),"PIPELINE_PREPARED.txt"),GraphicsSettings.currentRenderPipeline.GetType().FullName+"\n");
 }
}
#endif
