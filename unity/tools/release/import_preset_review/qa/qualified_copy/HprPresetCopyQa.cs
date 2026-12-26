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
public static class HprPresetCopyQa
{
 const string Scope="/data/var/marketplace-account-setup/unity-producer-current/receipt-CALTASK_9fe7c0303293b0ce43d3/";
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
  Guard();Clean();
  string archive=Environment.GetEnvironmentVariable("HPR_PRESET_ARCHIVE");Check(archive==Scope+"native/HPR_Import_Preset_Review_PRACTICE_PRIVATE.unitypackage"&&!File.Exists(archive),"exact native archive");
  AssetDatabase.ExportPackage(Root,archive,ExportPackageOptions.Recurse);Check(File.Exists(archive)&&new FileInfo(archive).Length>1000,"native package export");Write("author.txt","HPR_PRESET_PRACTICE_AUTHOR_PASS");
 }
 static string[] Whole(){return Directory.GetFiles("Assets","*",SearchOption.AllDirectories).Concat(new[]{"Packages/manifest.json","Packages/packages-lock.json","ProjectSettings/PresetManager.asset"}).OrderBy(x=>x,StringComparer.Ordinal).Select(p=>{using(var h=SHA256.Create())using(var f=File.OpenRead(p))return p+" "+BitConverter.ToString(h.ComputeHash(f));}).ToArray();}
 static void CopyChecks(PresetReviewReport r,string phase){
  var before=Whole();
  Check(HprPresetReview.TryBuildCopy(r,"",out string text,out string reason),"full copy accepted "+reason);
  var full=JsonUtility.FromJson<PresetCopyReport>(text);
  Check(full.schema=="hpr.import-preset-review.v1"&&full.folder==r.folder&&full.activeTarget==r.activeTarget&&full.unityVersion==r.unityVersion&&full.status==r.status,"native copy identity");
  Check(full.inspectedTextures==r.inspectedTextures&&full.matchedTextures==r.matchedTextures&&full.unmatchedTextures==r.unmatchedTextures&&full.comparedFields==r.comparedFields&&full.unexaminedFields==r.unexaminedFields,"whole-scan counts remain exact");
  Check(full.totalDifferences==3&&full.includedDifferences==3&&full.differences.Count==3,"all three rows included");
  Check(full.warnings.Count==r.warnings.Count&&full.warnings.Zip(r.warnings,(a,b)=>JsonUtility.ToJson(a)==JsonUtility.ToJson(b)).All(v=>v),"review warnings preserved in copied JSON");
  Check(full.differences.Zip(r.differences,(a,b)=>JsonUtility.ToJson(a)==JsonUtility.ToJson(b)).All(v=>v),"every copied row exact");
  Check(HprPresetReview.TryBuildCopy(r,"M_FILTERMODE",out string filtered,out reason),"case insensitive property filter");
  var one=JsonUtility.FromJson<PresetCopyReport>(filtered);
  Check(one.filter=="M_FILTERMODE"&&one.totalDifferences==3&&one.includedDifferences==1&&
        one.totalWarnings==r.warnings.Count&&one.includedWarnings==one.warnings.Count&&
        one.differences.Single().property=="m_TextureSettings.m_FilterMode","filtered row and warning totals");
  Check(one.warnings.All(x=>HprPresetReview.MatchesFilter(x,"M_FILTERMODE")),"filtered copy keeps only matching warnings");
  Check(HprPresetReview.TryBuildCopy(r,"NO_SUCH_PROPERTY_HPR",out string empty,out reason),"zero match copy accepted");
  var zero=JsonUtility.FromJson<PresetCopyReport>(empty);
  Check(zero.status=="DIFFERENCES"&&zero.totalDifferences==3&&zero.includedDifferences==0&&zero.differences.Count==0,"zero filter explicitly not clean");
  Check(!HprPresetReview.TryBuildCopy(r,"",out string canceled,out reason,(a,b)=>true)&&canceled==null,"cancellation produces no payload");
  Check(!HprPresetReview.TryBuildCopy(null,"",out string absent,out reason)&&absent==null,"no snapshot no payload");
  Check(!HprPresetReview.TryBuildCopy(new PresetReviewReport(),"",out string incomplete,out reason)&&incomplete==null,"incomplete no payload");
  var altered=JsonUtility.FromJson<PresetReviewReport>(JsonUtility.ToJson(r));altered.differences[0].actual="999";
  Check(!HprPresetReview.TryBuildCopy(altered,"",out string mismatch,out reason)&&mismatch==null,"altered snapshot rejected");
  Check(before.SequenceEqual(Whole()),"copy preserves exact saved assets and settings bytes");
  Write("copy-"+phase+".json",text);Write("filtered-"+phase+".json",filtered);Write("zero-"+phase+".json",empty);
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
  var r=Observe("current");CopyChecks(r,"current");
  var fixture=Exercise+"/Existing.png";Set(fixture,false,true,FilterMode.Bilinear);
  Check(!HprPresetReview.TryBuildCopy(r,"",out string changed,out string why)&&changed==null,"actual changed native importer refused");
  Set(fixture,false,true,FilterMode.Point);
  Check(originals.SequenceEqual(Hashes()),"all originals unchanged");
  Write("original.sha256",string.Join("\n",originals));Write("result.txt","HPR_PRESET_PRACTICE_NATIVE_PASS "+Application.unityVersion+" checks="+checks);
 }
 public static void Reopen(){
  Guard();var before=Hashes();Check(File.ReadAllText(Path.Combine(Out,"original.sha256")).TrimEnd()==string.Join("\n",before),"exact original after reopen");
  Values(Exercise+"/Existing.png",false,true,FilterMode.Point);Values(Exercise+"/Reference.png",true,false,FilterMode.Bilinear);Values(Exercise+"/Fresh.png",true,false,FilterMode.Bilinear);
  var r=Observe("reopened");CopyChecks(r,"reopened");Check(before.SequenceEqual(Hashes()),"fresh process preserves originals");
  Write("reopen.txt","HPR_PRESET_PRACTICE_REOPEN_PASS "+Application.unityVersion+" checks="+checks);
 }
}
#endif
