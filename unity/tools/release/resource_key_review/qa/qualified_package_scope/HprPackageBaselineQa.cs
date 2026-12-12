#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.PackageManager;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;
using UnityEngine;
using HPR.ResourceKeyReview;
public static class HprPackageBaselineQa
{
 const string Project="/data/var/marketplace-account-setup/unity-producer-current/receipt-CALTASK_71da5cea34e2f60c0377/native/upgrade-2022/project/Assets";
 const string A="Packages/com.hpr.resourcekey.fixture.a/Resources/HPRResourcePackageQA/Unique.txt";
 public static void Run(){
  if(!Application.isBatchMode||Application.dataPath!=Project)throw new InvalidOperationException("private baseline project only");
  var info=PackageInfo.FindForAssetPath(A);
  var asset=Resources.Load<TextAsset>("HPRResourcePackageQA/Unique");
  if(info==null||info.name!="com.hpr.resourcekey.fixture.a"||asset==null||asset.text.Trim()!="package-a unique"||AssetDatabase.GetAssetPath(asset)!=A)
    throw new InvalidOperationException("actual registered package resource missing");
  var x=HprResourceKeys.Scan();if(x.status!="CLEAR_WITH_LIMITS"||x.assets.Count!=3||x.assets.Any(a=>a.path.StartsWith("Packages/")))
    throw new InvalidOperationException("unexpected exact earlier Assets-only baseline "+x.status+" "+x.reason+" count="+x.assets.Count);
  string outdir=Environment.GetEnvironmentVariable("HPR_KEY_OUT");
  if(outdir!=Project.Substring(0,Project.Length-"/project/Assets".Length))throw new InvalidOperationException("exact private output");
  File.WriteAllText(Path.Combine(outdir,"old-actual.json"),JsonUtility.ToJson(x,true));
  File.WriteAllText(Path.Combine(outdir,"old-baseline.txt"),"HPR_RESOURCE_PACKAGE_PRIOR_OMISSION_REPRODUCED\n"+AssetDatabase.GetAssetPath(asset)+"\n");
 }
}
#endif
