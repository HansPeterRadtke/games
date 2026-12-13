#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using HPR.PackageLockReview;
public static class PackageLockNativeQa
{
 const string Vendor="Assets/HPRPackageLockReview";
 static string Out=>Environment.GetEnvironmentVariable("HPR_LOCK_OUT");
 static string Archive=>Environment.GetEnvironmentVariable("HPR_LOCK_ARCHIVE");
 static string Current=>Path.Combine(Directory.GetParent(Application.dataPath).FullName,"Packages");
 static string Baseline=>Path.Combine(Out,"baseline");
 static string Other=>Path.Combine(Out,"external-current");
 static string Sentinel="HPR_PRIVATE_CLIPBOARD_UNCHANGED";
 static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
 static void Guard(){Check(Application.dataPath==Out+"/project/Assets","isolated exact private project");}
 static void Write(string n,string s){using(var w=new StreamWriter(new FileStream(Path.Combine(Out,n),FileMode.CreateNew)))w.WriteLine(s);}
 static string Hash(string p){using(var h=SHA256.Create())using(var f=File.OpenRead(p))return Convert.ToBase64String(h.ComputeHash(f));}
 static string[] OriginalHashes()=>Directory.GetFiles("Assets","*",SearchOption.AllDirectories)
    .Concat(Directory.GetFiles(Current,"*",SearchOption.AllDirectories))
    .Concat(new[]{"ProjectSettings/ProjectSettings.asset","ProjectSettings/GraphicsSettings.asset","ProjectSettings/QualitySettings.asset","ProjectSettings/EditorSettings.asset"})
    .OrderBy(x=>x,StringComparer.Ordinal).Select(p=>p+"="+Hash(p)).ToArray();
 static bool Has(List<Finding> f,string n,string c)=>f.Any(x=>x.Name==n&&x.Code==c);
 static string SafeSummary(SavedPair p,List<Finding> rows,string title)
 {
  var s=LockReview.Summary(p,rows,title);Check(!s.Contains("/data/")&&!s.Contains("file:")&&!s.Contains("https://")&&!s.Contains(p.CaptureIdentity),"actual summary redaction");return s;
 }
 public static void Export()
 {
  Guard();Check(Application.isBatchMode&&!File.Exists(Archive),"new native export");
  AssetDatabase.ExportPackage(Vendor,Archive,ExportPackageOptions.Recurse);
  Check(File.Exists(Archive)&&new FileInfo(Archive).Length>2000,"native package created");
  Write("author-result.txt","HPR_PACKAGE_LOCK_NATIVE_EXPORT_PASS");
 }
 public static void Verify()
 {
  Guard();Check(Application.isBatchMode,"native batch buyer");
  var original=OriginalHashes();
  var current=SavedPackageFiles.Read(Current,out var i);
  var baseline=SavedPackageFiles.Read(Baseline,out _);
  Check(current.DirectCount>0&&current.LockCount>=current.DirectCount&&baseline.DirectCount>0,"actual saved resolved package states");
  Check(SavedPackageFiles.SameCapture(current,SavedPackageFiles.Read(Current,out _)),"stable exact capture identity");
  var obs=LockReview.Inspect(current,i);
  Check(Has(obs,"com.unity.inputsystem","MUTABLE_OR_LOCAL_SOURCE"),"actual local tarball observation");
  var diff=LockReview.Compare(baseline,current);
  Check(Has(diff,"com.unity.inputsystem","REQUEST_ADDED")&&Has(diff,"com.unity.inputsystem","LOCK_ADDED"),"actual native saved baseline difference");
  Write("actual-observations.txt",SafeSummary(current,obs,"Saved lock review"));
  Write("actual-differences.txt",SafeSummary(current,diff,"Saved lock comparison"));
  var external=SavedPackageFiles.Read(Other,out _);
  Check(SavedPackageFiles.SameCapture(current,external),"exact external copy of resolved current");
  var mp=Path.Combine(Other,"manifest.json");var originalBytes=File.ReadAllBytes(mp);
  File.AppendAllText(mp,"\n");
  var edited=SavedPackageFiles.Read(Other,out _);
  Check(LockReview.Compare(external,edited).Count==0&&!SavedPackageFiles.SameCapture(external,edited),"actual byte-only change, same findings");
  File.WriteAllBytes(mp,originalBytes);
  Check(SavedPackageFiles.SameCapture(external,SavedPackageFiles.Read(Other,out _)),"restored exact source identity");
  File.WriteAllText(mp,"{malformed");
  bool refused=false;try{SavedPackageFiles.Read(Other,out _);}catch(FormatException){refused=true;}Check(refused,"actual malformed saved input rejected");
  File.WriteAllBytes(mp,originalBytes);
  Check(SavedPackageFiles.SameCapture(external,SavedPackageFiles.Read(Other,out _)),"exact restored fixture");
  Check(original.SequenceEqual(OriginalHashes()),"all buyer assets, packages and checked settings unchanged");
  Write("original-before.sha256",string.Join("\n",original));Write("original-after.sha256",string.Join("\n",OriginalHashes()));
  Write("result.txt","HPR_PACKAGE_LOCK_NATIVE_PASS "+Application.unityVersion);
 }
}
#endif
