#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Presets;
using UnityEngine;
using HPR.ImportPresetReview;

public static class HprImportPresetQa
{
 const string Scope="/data/var/marketplace-account-setup/unity-producer-current/receipt-CALTASK_511377c007c83801dcab/r1/";
 const string Vendor="Assets/HPRImportPresetReview", Root="Assets/HprPrivateImportPresetQA", Target=Root+"/Target", Other=Root+"/Other", Templates=Root+"/Templates";
 const string NormalOld=Target+"/NormalOld.png", SpecialOld=Target+"/SpecialOld.png", NormalNew=Target+"/NormalNew.png", SpecialNew=Target+"/SpecialNew.png", Unmatched=Other+"/Unmatched.png";
 const string BasePath=Templates+"/Base.preset", OverridePath=Templates+"/Special.preset", DisabledPath=Templates+"/Disabled.preset";
 static string Out=>Environment.GetEnvironmentVariable("HPR_PRESET_OUT");
 static int checks;
 static void Check(bool v,string m){checks++;if(!v)throw new InvalidOperationException("Preset QA: "+m);}
 static void Guard(bool batch){Check(Application.isBatchMode==batch&&Directory.Exists(Out)&&Out.StartsWith(Scope,StringComparison.Ordinal)&&Application.dataPath==Out+"/project/Assets","exact private project");}
 static void Write(string name,string text){using(var w=new StreamWriter(new FileStream(Path.Combine(Out,name),FileMode.CreateNew)))w.WriteLine(text);}
 static string Hash(string p){using(var f=File.OpenRead(p))using(var h=SHA256.Create())return Convert.ToBase64String(h.ComputeHash(f));}
 static string[] Hashes()=>Directory.GetFiles("Assets","*",SearchOption.AllDirectories).Concat(new[]{"Packages/manifest.json","Packages/packages-lock.json","ProjectSettings/PresetManager.asset"}).OrderBy(p=>p,StringComparer.Ordinal).Select(p=>p+"="+Hash(p)).ToArray();
 static TextureImporter Importer(string path){var i=AssetImporter.GetAtPath(path) as TextureImporter;Check(i!=null,"native texture importer "+path);return i;}
 static void Image(string path){
  Check(path.StartsWith(Root+"/",StringComparison.Ordinal)&&!File.Exists(path),"new owned image");
  var tex=new Texture2D(16,16,TextureFormat.RGBA32,false);
  try{var pixels=Enumerable.Range(0,256).Select(x=>new Color32((byte)(x*17),(byte)(x*37),(byte)(255-x),255)).ToArray();tex.SetPixels32(pixels);tex.Apply();File.WriteAllBytes(path,tex.EncodeToPNG());}
  finally{UnityEngine.Object.DestroyImmediate(tex);}
  AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
  Importer(path);
 }
 static void Set(string path,bool readable,bool mip,FilterMode filter){
  var i=Importer(path);i.isReadable=readable;i.mipmapEnabled=mip;i.filterMode=filter;i.SaveAndReimport();
 }
 static Preset Make(string path,string source){
  Check(!File.Exists(path),"new owned preset");var preset=new Preset(Importer(source));AssetDatabase.CreateAsset(preset,path);AssetDatabase.SaveAssetIfDirty(preset);return preset;
 }
 static string Field(Preset preset,string ending){
  var rows=preset.PropertyModifications.Where(x=>x.propertyPath.EndsWith(ending,StringComparison.OrdinalIgnoreCase)).ToArray();
  Check(rows.Length==1,"unique native field "+ending+" observed="+string.Join(",",rows.Select(x=>x.propertyPath)));return rows[0].propertyPath;
 }
 static void VerifyValues(string path,bool read,bool mip,FilterMode mode){
  var i=Importer(path);Check(i.isReadable==read&&i.mipmapEnabled==mip&&i.filterMode==mode,"native actual importer values "+path+" "+i.isReadable+" "+i.mipmapEnabled+" "+i.filterMode);
 }
 static void Match(string path,params string[] want){
  var found=Preset.GetDefaultPresetsForObject(Importer(path));Check(found!=null&&found.Select(AssetDatabase.GetAssetPath).SequenceEqual(want),"actual matching order "+path+" => "+string.Join(",",found.Select(AssetDatabase.GetAssetPath)));
 }
 static void Setup(){
  Check(!Directory.Exists(Root),"fresh private fixture");Directory.CreateDirectory(Target);Directory.CreateDirectory(Other);Directory.CreateDirectory(Templates);AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
  string baseTex=Templates+"/BaseSource.png", specialTex=Templates+"/SpecialSource.png";
  Image(baseTex);Image(specialTex);Image(NormalOld);Image(SpecialOld);Image(Unmatched);
  Set(baseTex,true,false,FilterMode.Point);Set(specialTex,false,true,FilterMode.Bilinear);
  Set(NormalOld,false,true,FilterMode.Trilinear);Set(SpecialOld,false,true,FilterMode.Trilinear);
  var b=Make(BasePath,baseTex);var s=Make(OverridePath,specialTex);var d=Make(DisabledPath,specialTex);
  string filter=Field(s,"m_FilterMode"), readable=Field(b,"m_IsReadable"),mip=Field(b,"m_EnableMipMap");
  Check(Preset.GetDefaultPresetsForType(b.GetPresetType()).Length==0,"no existing defaults in exact isolated project");
  // Native partial preset: include only the filter field; never exclude its ancestor.
  s.excludedProperties=s.PropertyModifications.Select(x=>x.propertyPath).Distinct().Where(x=>x!=filter&&!filter.StartsWith(x+".",StringComparison.Ordinal)).ToArray();
  EditorUtility.SetDirty(s);AssetDatabase.SaveAssetIfDirty(s);
  var disabled=new DefaultPreset("glob:\""+Target+"/*.png\"",d);disabled.enabled=false;
  Check(Preset.SetDefaultPresetsForType(b.GetPresetType(),new[]{
    new DefaultPreset("glob:\""+Target+"/*.png\"",b),
    new DefaultPreset("glob:\""+Target+"/Special*.png\"",s),disabled}),"native default preset registration");
  AssetDatabase.SaveAssets();
  // Existing textures and fresh imports constitute the independent native oracle.
  AssetDatabase.ImportAsset(NormalOld,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
  AssetDatabase.ImportAsset(SpecialOld,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
  VerifyValues(NormalOld,false,true,FilterMode.Trilinear);VerifyValues(SpecialOld,false,true,FilterMode.Trilinear);
  Image(NormalNew);Image(SpecialNew);
  VerifyValues(NormalNew,true,false,FilterMode.Point);VerifyValues(SpecialNew,true,false,FilterMode.Bilinear);
  Match(NormalOld,BasePath);Match(SpecialOld,BasePath,OverridePath);Match(NormalNew,BasePath);Match(SpecialNew,BasePath,OverridePath);Match(Unmatched);
  AssetDatabase.SaveAssets();AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
  Write("fields.txt",readable+"\n"+mip+"\n"+filter);
  Write("oracle.txt","Actual old normal Reimport: readable=0 mip=1 filter=2\nActual old special Reimport: readable=0 mip=1 filter=2\nActual fresh normal: readable=1 mip=0 filter=0\nActual fresh special: readable=1 mip=0 filter=1");
 }
 static PresetReviewReport Verify(string phase){
  var paths=File.ReadAllLines(Path.Combine(Out,"fields.txt"));Check(paths.Length==3,"exact native field names");
  var before=Hashes();var report=HprPresetReview.Scan(Target);
  Write("report-"+phase+".json",JsonUtility.ToJson(report,true));
  Check(report.status=="DIFFERENCES"&&report.inspectedTextures==4&&report.matchedTextures==4&&report.unmatchedTextures==0,"native report "+report.status+" "+report.reason+" "+report.inspectedTextures+" "+report.matchedTextures);
  Check(report.comparedFields>0&&report.unexaminedFields>0,"compared and excluded scope visible");
  Check(report.warnings.Count>=1&&report.warnings.Any(x=>x.property==paths[2]&&x.message.Contains("Multiple matching default presets")),"overlapping preset conflict is surfaced without changing native winner");
  foreach(string p in new[]{NormalOld,SpecialOld}){
   var rows=report.differences.Where(x=>x.asset==p).ToArray();
   Check(rows.Single(x=>x.property==paths[0]).actual=="0"&&rows.Single(x=>x.property==paths[0]).expected=="1"&&rows.Single(x=>x.property==paths[0]).preset==BasePath,"readable difference correct");
   Check(rows.Single(x=>x.property==paths[1]).actual=="1"&&rows.Single(x=>x.property==paths[1]).expected=="0"&&rows.Single(x=>x.property==paths[1]).preset==BasePath,"mipmap difference and partial exclusion correct");
   var filter=rows.Single(x=>x.property==paths[2]);Check(filter.actual=="2"&&filter.expected==(p==NormalOld?"0":"1")&&filter.preset==(p==NormalOld?BasePath:OverridePath),"native per-field winning preset");
  }
  Check(!report.differences.Any(x=>x.asset==NormalNew||x.asset==SpecialNew),"fresh imports have no reported scalar mismatch");
  Check(!report.differences.Any(x=>x.preset==DisabledPath),"disabled preset ignored");
  var no=HprPresetReview.Scan(Other);Check(no.status=="NO_MATCHED_DEFAULTS"&&no.inspectedTextures==1&&no.unmatchedTextures==1&&no.comparedFields==0,"unmatched explicitly reported");
  Check(HprPresetReview.Scan(Target,(a,b)=>true).status=="INCOMPLETE"&&HprPresetReview.Scan("Packages").status=="INCOMPLETE","canceled and out-of-scope refusal");
  Check(before.SequenceEqual(Hashes()),"actual scan preserves all source, preset and settings bytes");
  return report;
 }
 public static void Export(){
  Guard(true);var a=Environment.GetEnvironmentVariable("HPR_PRESET_ARCHIVE");
  Check(a==Scope+"native/HPR_Import_Preset_Review_PRIVATE.unitypackage"&&!File.Exists(a),"exact fresh archive");
  AssetDatabase.ExportPackage(Vendor,a,ExportPackageOptions.Recurse);
  Check(File.Exists(a)&&new FileInfo(a).Length>1000,"actual native export");Debug.Log("HPR_IMPORT_PRESET_EXPORT_PASS");
 }
 public static void Run(){
  Guard(true);Setup();var report=Verify("current");
  Write("saved.sha256",string.Join("\n",Hashes()));
  Write("result.txt","HPR_IMPORT_PRESET_NATIVE_PASS "+Application.unityVersion+" checks="+checks+" rows="+report.differences.Count);
 }
 public static void Reopen(){
  Guard(true);var before=Hashes();Check(File.ReadAllText(Path.Combine(Out,"saved.sha256")).TrimEnd()==string.Join("\n",before),"fresh process preserves saved sources");
  VerifyValues(NormalOld,false,true,FilterMode.Trilinear);VerifyValues(SpecialOld,false,true,FilterMode.Trilinear);
  VerifyValues(NormalNew,true,false,FilterMode.Point);VerifyValues(SpecialNew,true,false,FilterMode.Bilinear);
  Match(SpecialOld,BasePath,OverridePath);Match(Unmatched);
  var r=Verify("reopened");Check(before.SequenceEqual(Hashes()),"reopened scan read-only");
  Write("reopen.txt","HPR_IMPORT_PRESET_REOPEN_PASS "+Application.unityVersion+" checks="+checks+" rows="+r.differences.Count);
 }
}
#endif
