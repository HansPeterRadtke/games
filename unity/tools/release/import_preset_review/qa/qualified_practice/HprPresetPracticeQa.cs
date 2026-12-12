#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Presets;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using HPR.ImportPresetReview;
using HPR.ImportPresetReview.Examples;
public static class HprPresetPracticeQa
{
 const string Scope="/data/var/marketplace-account-setup/unity-producer-current/receipt-CALTASK_54599caaa108d018e6e8/";
 const string Root="Assets/HPRImportPresetReview",Ex=Root+"/Examples",ScenePath=Ex+"/Scenes/ImportPresetPractice.unity";
 const string A=Ex+"/Textures/Existing.png",B=Ex+"/Textures/Reference.png",PresetPath=Ex+"/Presets/ReferenceTexture.preset",Exercise="Assets/HPRImportPresetExercise";
 static int checks;
 static string Out=>Environment.GetEnvironmentVariable("HPR_PRESET_OUT");
 static void Check(bool v,string m){checks++;if(!v)throw new InvalidOperationException("Preset practice: "+m);}
 static void Guard(){Check(Application.isBatchMode&&Application.dataPath.StartsWith(Scope,StringComparison.Ordinal)&&Directory.Exists(Out)&&Out.StartsWith(Scope,StringComparison.Ordinal),"exact private project");}
 static void Write(string name,string text){using(var w=new StreamWriter(new FileStream(Path.Combine(Out,name),FileMode.CreateNew)))w.WriteLine(text);}
 static string[] Hashes()=>Directory.GetFiles(Root,"*",SearchOption.AllDirectories).Concat(new[]{Root+".meta"}).OrderBy(x=>x,StringComparer.Ordinal).Select(p=>{using(var h=SHA256.Create())using(var f=File.OpenRead(p))return p+" "+BitConverter.ToString(h.ComputeHash(f));}).ToArray();
 static TextureImporter Importer(string path){var i=AssetImporter.GetAtPath(path) as TextureImporter;Check(i!=null,"native importer "+path);return i;}
 static void Values(string path,bool readable,bool mip,FilterMode filter){var i=Importer(path);Check(i.isReadable==readable&&i.mipmapEnabled==mip&&i.filterMode==filter,"actual import settings "+path);}
 static void Set(string path,bool readable,bool mip,FilterMode filter){var i=Importer(path);i.isReadable=readable;i.mipmapEnabled=mip;i.filterMode=filter;i.textureCompression=TextureImporterCompression.Uncompressed;i.SaveAndReimport();}
 static string Defaults(){var p=AssetDatabase.LoadAssetAtPath<Preset>(PresetPath);Check(p!=null,"native saved preset");return string.Join("|",Preset.GetDefaultPresetsForType(p.GetPresetType()).Select(x=>x.filter+":"+x.enabled+":"+AssetDatabase.GetAssetPath(x.preset)));}
 static void Clean(){
  var before=Hashes();var scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);Check(scene.isLoaded&&!scene.isDirty,"genuine saved scene");
  var component=scene.GetRootGameObjects().Select(x=>x.GetComponent<HprPresetPractice>()).Single(x=>x!=null);
  Check(component.Ready&&AssetDatabase.GetAssetPath(component.existingTexture)==A&&AssetDatabase.GetAssetPath(component.referenceTexture)==B,"actual native saved texture references");
  Check(File.ReadAllBytes(A).SequenceEqual(File.ReadAllBytes(B)),"identical original PNG bytes");
  Values(A,false,true,FilterMode.Point);Values(B,true,false,FilterMode.Bilinear);
  Check(component.existingTexture.filterMode==FilterMode.Point&&component.referenceTexture.filterMode==FilterMode.Bilinear,"loaded native texture filter settings");
  Check(Defaults()=="","no default preset installed by archive");
  var r=HprPresetReview.Scan(Ex+"/Textures");Check(r.status=="NO_MATCHED_DEFAULTS"&&r.inspectedTextures==2,"no automatic configuration on import");
  Check(before.SequenceEqual(Hashes()),"clean scene inspection preserves all originals");
 }
 public static void Author(){
  Guard();Check(!File.Exists(A)&&!File.Exists(B)&&!File.Exists(ScenePath)&&!File.Exists(PresetPath),"fresh owned author example");
  var tex=new Texture2D(16,16,TextureFormat.RGBA32,false);
  try{
   var pixels=new Color32[256];
   for(int y=0;y<16;y++)for(int x=0;x<16;x++){
    bool light=((x/2+y/2)%2)==0;Color32 c=light?new Color32(38,180,212,255):new Color32(18,42,76,255);
    if((x==y||x==15-y)&&x>1&&x<14)c=new Color32(248,191,66,255);
    if(x==0||x==15||y==0||y==15)c=new Color32(240,246,252,255);
    pixels[y*16+x]=c;
   }
   tex.SetPixels32(pixels);tex.Apply();var png=tex.EncodeToPNG();File.WriteAllBytes(A,png);File.WriteAllBytes(B,png);
  }finally{UnityEngine.Object.DestroyImmediate(tex);}
  AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
  Set(A,false,true,FilterMode.Point);Set(B,true,false,FilterMode.Bilinear);
  var preset=new Preset(Importer(B));AssetDatabase.CreateAsset(preset,PresetPath);AssetDatabase.SaveAssetIfDirty(preset);
  var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
  var camera=new GameObject("Practice Camera").AddComponent<Camera>();camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.065f,.095f,.15f);camera.orthographic=true;camera.transform.position=new Vector3(0,0,-10);
  var sample=new GameObject("Import Preset Practice").AddComponent<HprPresetPractice>();sample.existingTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(A);sample.referenceTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(B);
  Check(EditorSceneManager.SaveScene(scene,ScenePath),"save genuine lesson");AssetDatabase.SaveAssets();AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
  Clean();
  string archive=Environment.GetEnvironmentVariable("HPR_PRESET_ARCHIVE");Check(archive==Scope+"native/HPR_Import_Preset_Review_PRACTICE_PRIVATE.unitypackage"&&!File.Exists(archive),"exact native archive");
  AssetDatabase.ExportPackage(Root,archive,ExportPackageOptions.Recurse);Check(File.Exists(archive)&&new FileInfo(archive).Length>1000,"native package export");Write("author.txt","HPR_PRESET_PRACTICE_AUTHOR_PASS");
 }
 static PresetReviewReport Observe(string phase){
  var before=Hashes();var r=HprPresetReview.Scan(Exercise);
  Check(r.status=="DIFFERENCES"&&r.inspectedTextures==3&&r.matchedTextures==3&&r.differences.Count==3,"exact copied exercise differences "+r.status+" "+r.reason+" rows="+r.differences.Count);
  var rows=r.differences;Check(rows.All(x=>x.asset==Exercise+"/Existing.png"&&x.preset==PresetPath),"only old copied texture differs");
  Check(rows.Single(x=>x.property=="m_IsReadable").actual=="0"&&rows.Single(x=>x.property=="m_IsReadable").expected=="1","read/write difference");
  Check(rows.Single(x=>x.property=="m_EnableMipMap").actual=="1"&&rows.Single(x=>x.property=="m_EnableMipMap").expected=="0","mipmap difference");
  Check(rows.Single(x=>x.property=="m_TextureSettings.m_FilterMode").actual=="0"&&rows.Single(x=>x.property=="m_TextureSettings.m_FilterMode").expected=="1","filter difference");
  Check(before.SequenceEqual(Hashes()),"read-only original buyer assets");Write("report-"+phase+".json",JsonUtility.ToJson(r,true));return r;
 }
 public static void Run(){
  Guard();Clean();Check(!Directory.Exists(Exercise),"fresh exercise only");var originals=Hashes();
  Check(!string.IsNullOrEmpty(AssetDatabase.CreateFolder("Assets","HPRImportPresetExercise")),"native new exercise folder");
  Check(AssetDatabase.CopyAsset(A,Exercise+"/Existing.png")&&AssetDatabase.CopyAsset(B,Exercise+"/Reference.png"),"native copies preserve importer settings");
  AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
  Values(Exercise+"/Existing.png",false,true,FilterMode.Point);Values(Exercise+"/Reference.png",true,false,FilterMode.Bilinear);
  var p=AssetDatabase.LoadAssetAtPath<Preset>(PresetPath);Check(Preset.SetDefaultPresetsForType(p.GetPresetType(),new[]{new DefaultPreset("glob:\""+Exercise+"/*.png\"",p)}),"actual filtered default registration in isolated project");
  AssetDatabase.SaveAssets();AssetDatabase.ImportAsset(Exercise+"/Existing.png",ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
  Values(Exercise+"/Existing.png",false,true,FilterMode.Point);
  File.Copy(A,Exercise+"/Fresh.png");AssetDatabase.ImportAsset(Exercise+"/Fresh.png",ImportAssetOptions.ForceSynchronousImport);Values(Exercise+"/Fresh.png",true,false,FilterMode.Bilinear);
  Observe("current");Check(originals.SequenceEqual(Hashes()),"all originals unchanged");
  Write("original.sha256",string.Join("\n",originals));Write("result.txt","HPR_PRESET_PRACTICE_NATIVE_PASS "+Application.unityVersion+" checks="+checks);
 }
 public static void Reopen(){
  Guard();var before=Hashes();Check(File.ReadAllText(Path.Combine(Out,"original.sha256")).TrimEnd()==string.Join("\n",before),"exact original after reopen");
  Values(Exercise+"/Existing.png",false,true,FilterMode.Point);Values(Exercise+"/Reference.png",true,false,FilterMode.Bilinear);Values(Exercise+"/Fresh.png",true,false,FilterMode.Bilinear);
  Observe("reopened");Check(before.SequenceEqual(Hashes()),"fresh process preserves originals");
  Write("reopen.txt","HPR_PRESET_PRACTICE_REOPEN_PASS "+Application.unityVersion+" checks="+checks);
 }
}
#endif
