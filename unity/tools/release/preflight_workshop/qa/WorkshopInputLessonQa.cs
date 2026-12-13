#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using HPR.PreflightWorkshop;
using HPR.InputReadiness;
public static class WorkshopInputLessonQa {
 const string Vendor="Assets/HPRProjectPreflightSuite",Name="NativeInputLesson",Pair="OriginalPairCheck",Unrelated="Assets/UnrelatedInputSentinel.cs";
 static string Root=>HprWorkshop.InputFolder(Name);
 static string PairRoot=>HprWorkshop.Folder(Pair);
 static string Out=>Environment.GetEnvironmentVariable("HPR_INPUT_LESSON_OUT");
 static string Archive=>Environment.GetEnvironmentVariable("HPR_INPUT_LESSON_ARCHIVE");
 static string PackageVersion=>Application.unityVersion.StartsWith("2022.")?"1.7.0":"1.20.1";
 static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
 static void Write(string n,string s){using(var w=new StreamWriter(new FileStream(Path.Combine(Out,n),FileMode.CreateNew)))w.Write(s);}
 static void Guard(){Check(Application.isBatchMode&&Application.dataPath==Out+"/project/Assets","isolated native fixture");}
 static void Refuse(Action a,string label){bool refused=false;try{a();}catch(ArgumentException){refused=true;}catch(IOException){refused=true;}catch(InvalidOperationException){refused=true;}Check(refused,label);}
 static string Hash(string p){using(var h=SHA256.Create())using(var f=File.OpenRead(p))return Convert.ToBase64String(h.ComputeHash(f));}
 static string[] OriginalHashes()=>Directory.GetFiles("Assets","*",SearchOption.AllDirectories)
 .Where(x=>!x.StartsWith(Root+"/",StringComparison.Ordinal)&&x!=Root+".meta"&&!x.StartsWith(PairRoot+"/",StringComparison.Ordinal)&&x!=PairRoot+".meta")
 .Concat(new[]{"Packages/manifest.json","Packages/packages-lock.json","ProjectSettings/ProjectSettings.asset","ProjectSettings/GraphicsSettings.asset","ProjectSettings/QualitySettings.asset","ProjectSettings/EditorSettings.asset"})
 .OrderBy(x=>x,StringComparer.Ordinal).Select(p=>p+"="+Hash(p)).ToArray();
 static void OriginalUnchanged(){Check(File.ReadAllLines(Path.Combine(Out,"original-before.sha256")).SequenceEqual(OriginalHashes()),"all saved original files and settings unchanged");}
 static void Mode(){
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
  Check(true,"actual new-only compiler defines");
#else
  throw new InvalidOperationException("expected actual New-only compiled domain");
#endif
  var p=UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages().Single(x=>x.name=="com.unity.inputsystem");
  Check(p.version==PackageVersion,"actual resolved local Input System package");
 }
 static InputLessonResult Good(){
  Mode();var r=HprWorkshop.ReviewInputLesson(Name);
  Check(!r.incomplete&&r.expectedCasesObserved&&r.root==Root&&!string.IsNullOrEmpty(r.savedIdentity)&&r.resolvedPackageVersion==PackageVersion,"actual paired input review: "+r.reason);
  Check(r.unguardedFindings==1&&r.guardedFindings==0&&r.report.inputHandling=="New only"&&r.report.result=="RISKS_FOUND","actual paired risk counts");
  Check(r.report.definiteRisks>=2&&r.report.findings.Any(x=>x.asset==Unrelated&&x.rule=="LEGACY_API_IN_NEW_ONLY"),"unrelated global finding retained");
  var p=r.report.findings.Single(x=>x.asset==Root+"/Unguarded.cs");
  Check(p.rule=="LEGACY_API_IN_NEW_ONLY"&&p.severity=="RISK"&&p.line>0,"exact source finding");
  return r;
 }
 static void SelectGood(InputLessonResult r){
  foreach(string n in new[]{"Unguarded.cs","Guarded.cs"}){
   Selection.activeObject=AssetDatabase.LoadAssetAtPath<MonoScript>(Unrelated);
   HprWorkshop.SelectReviewedInputSource(r,Name,n);
   Check(AssetDatabase.GetAssetPath(Selection.activeObject)==Root+"/"+n,"actual exact selected source "+n);
  }
  OriginalUnchanged();
 }
 public static void Author(){
  Guard();Check(!string.IsNullOrEmpty(Archive)&&!File.Exists(Archive),"new archive");
  string folder=HprWorkshop.InputFolder("LegacyRefused");
  Check(!Directory.Exists(folder),"fresh refusal fixture");
  Refuse(()=>HprWorkshop.CreateInputLesson("LegacyRefused"),"Legacy mode must refuse creation");
  var r=HprWorkshop.ReviewInputLesson("LegacyRefused");Check(r.incomplete&&!r.expectedCasesObserved&&!Directory.Exists(folder)&&!File.Exists(folder+".meta"),"legacy refusal wrote nothing");
  Write("legacy-refusal.json",JsonUtility.ToJson(r,true));
  AssetDatabase.ExportPackage(Vendor,Archive,ExportPackageOptions.Recurse);
  Check(File.Exists(Archive)&&new FileInfo(Archive).Length>2000,"native package export");
  Write("author.txt","HPR_WORKSHOP_INPUT_LESSON_NATIVE_EXPORT_PASS\n");
 }
 public static void Create(){
  Guard();Mode();Check(!Directory.Exists(Root)&&!Directory.Exists(PairRoot)&&File.Exists(Unrelated),"new exact lesson fixture");
  Write("original-before.sha256",string.Join("\n",OriginalHashes())+"\n");
  Check(HprWorkshop.Create(Pair)==PairRoot,"existing two-lesson API unchanged");
  Check(!Directory.GetFiles(PairRoot,"*.cs",SearchOption.AllDirectories).Any(),"earlier lesson creates no source");
  Check(HprWorkshop.CreateInputLesson(Name)==Root,"actual separate opt-in create");
  Check(File.Exists(Root+"/Guarded.cs")&&File.Exists(Root+"/Unguarded.cs"),"both actual saved scripts");
  OriginalUnchanged();Write("created.txt","HPR_WORKSHOP_INPUT_LESSON_CREATED\n");
 }
 public static void Verify(){
  Guard();var r=Good();OriginalUnchanged();
  var pair=HprWorkshop.Review(Pair);
  Check(!pair.incomplete&&pair.expectedCasesObserved,"previous Animator and Rendering lesson remains usable: "+pair.reason);
  var classes=AppDomain.CurrentDomain.GetAssemblies().SelectMany(a=>{try{return a.GetTypes();}catch(ReflectionTypeLoadException e){return e.Types.Where(x=>x!=null).ToArray();}}).Where(t=>t.Namespace!=null&&t.Namespace.StartsWith("HPR.PreflightWorkshop.Generated.N",StringComparison.Ordinal)).ToArray();
  Check(classes.Length==2&&classes.Select(t=>t.Name).OrderBy(x=>x).SequenceEqual(new[]{"Guarded","Unguarded"}),"actual compiled unattached teaching types");
  foreach(var t in classes){var m=t.GetMethod("NeverCalled",BindingFlags.Static|BindingFlags.NonPublic);Check(t.IsAbstract&&t.IsSealed&&m!=null&&m.IsPrivate&&m.ReturnType==typeof(bool),"compiled private method never invoked");}
  string[] before=Directory.GetFiles(Root,"*",SearchOption.AllDirectories).Concat(new[]{Root+".meta"}).OrderBy(x=>x).Select(x=>x+"="+Hash(x)).ToArray();
  Refuse(()=>HprWorkshop.CreateInputLesson(Name),"existing folder duplicate refused");
  Refuse(()=>HprWorkshop.CreateInputLesson("../Bad"),"invalid suffix refused");
  Check(before.SequenceEqual(Directory.GetFiles(Root,"*",SearchOption.AllDirectories).Concat(new[]{Root+".meta"}).OrderBy(x=>x).Select(x=>x+"="+Hash(x))),"duplicate attempt did not change saved lesson");
  SelectGood(r);
  Write("review.json",JsonUtility.ToJson(r,true));Write("previous-pair.json",JsonUtility.ToJson(pair,true));
  Write("source-before.sha256",string.Join("\n",before)+"\n");
  string source=Root+"/Unguarded.cs";Write("original-guid.txt",AssetDatabase.AssetPathToGUID(source)+"\n");
  using(var f=new FileStream(Path.Combine(Out,"original-unguarded.cs"),FileMode.CreateNew)){var bytes=File.ReadAllBytes(source);f.Write(bytes,0,bytes.Length);}
  File.AppendAllText(source,"\n// Deliberate private QA saved-byte change.\n");
  AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
  OriginalUnchanged();
  Write("changed-fixture.txt","HPR_WORKSHOP_INPUT_LESSON_CHANGED_FIXTURE\n");
 }
 public static void Changed(){
  Guard();Mode();string source=Root+"/Unguarded.cs";
  Check(AssetDatabase.AssetPathToGUID(source)==File.ReadAllText(Path.Combine(Out,"original-guid.txt")).Trim(),"same GUID changed bytes");
  var r=HprWorkshop.ReviewInputLesson(Name);Check(r.incomplete&&!r.expectedCasesObserved&&r.reason.Contains("differs from"),"actual changed saved source refused: "+r.reason);
  var prior=JsonUtility.FromJson<InputLessonResult>(File.ReadAllText(Path.Combine(Out,"review.json")));
  Selection.activeObject=AssetDatabase.LoadAssetAtPath<MonoScript>(Unrelated);
  Refuse(()=>HprWorkshop.SelectReviewedInputSource(prior,Name,"Unguarded.cs"),"stale source navigation refused");
  Check(AssetDatabase.GetAssetPath(Selection.activeObject)==Unrelated,"selection unchanged on refusal");
  Write("changed-review.json",JsonUtility.ToJson(r,true));
  Check(File.ReadAllText(source).EndsWith("// Deliberate private QA saved-byte change.\n"),"exact owned modified fixture");
  using(var f=new FileStream(source,FileMode.Truncate)){var bytes=File.ReadAllBytes(Path.Combine(Out,"original-unguarded.cs"));f.Write(bytes,0,bytes.Length);}
  AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);OriginalUnchanged();
  Write("changed-result.txt","HPR_WORKSHOP_INPUT_LESSON_STALE_REFUSAL_PASS\n");
 }
 public static void Reopen(){
  Guard();var r=Good();var prior=JsonUtility.FromJson<InputLessonResult>(File.ReadAllText(Path.Combine(Out,"review.json")));
  Check(r.savedIdentity==prior.savedIdentity,"restored exact source and metadata identity");
  SelectGood(r);
  var after=Directory.GetFiles(Root,"*",SearchOption.AllDirectories).Concat(new[]{Root+".meta"}).OrderBy(x=>x).Select(x=>x+"="+Hash(x)).ToArray();
  Check(File.ReadAllLines(Path.Combine(Out,"source-before.sha256")).SequenceEqual(after),"same exact lesson files and metadata after restore");
  Write("source-after.sha256",string.Join("\n",after)+"\n");Write("original-after.sha256",string.Join("\n",OriginalHashes())+"\n");
  Write("reopen-review.json",JsonUtility.ToJson(r,true));Write("result.txt","HPR_WORKSHOP_INPUT_LESSON_NATIVE_PASS "+Application.unityVersion+"\n");
 }
}
#endif
