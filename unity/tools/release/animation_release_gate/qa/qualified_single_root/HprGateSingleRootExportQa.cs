#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
public static class HprGateSingleRootExportQa
{
 const string Scope="/data/var/marketplace-account-setup/unity-producer-current/receipt-CALTASK_27b0384357e1ad3aa031/dual-native/";
 const string Root="Assets/HPRAnimationReleaseGate";
 static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
 static void Guard(){Check(Application.isBatchMode&&Application.dataPath.StartsWith(Scope,StringComparison.Ordinal),"exact private batch project");}
 public static void Export(){Guard();var p=Environment.GetEnvironmentVariable("HPR_GATE_ARCHIVE");Check(p==Scope+"HPR_Animation_Release_Gate_SINGLE_ROOT_DUAL_PRIVATE.unitypackage"&&!File.Exists(p),"exact fresh archive");Check(AssetDatabase.IsValidFolder(Root)&&AssetDatabase.IsValidFolder(Root+"/HPRAnimatorContract")&&AssetDatabase.IsValidFolder(Root+"/HPRAnimationEventAudit"),"single root includes both modules");Check(!AssetDatabase.IsValidFolder("Assets/HPRAnimatorContract")&&!AssetDatabase.IsValidFolder("Assets/HPRAnimationEventAudit"),"no duplicate root");AssetDatabase.ExportPackage(Root,p,ExportPackageOptions.Recurse);Check(File.Exists(p)&&new FileInfo(p).Length>8000,"native package");Debug.Log("HPR_GATE_SINGLE_ROOT_EXPORT_PASS");}
 public static void Move(){Guard();var outdir=Environment.GetEnvironmentVariable("HPR_GATE_OUT");Check(outdir==Scope+"upgrade-2022","exact migration project evidence");Check(Application.dataPath==outdir+"/project/Assets","exact migration project");var table=File.ReadAllLines(Path.Combine(outdir,"migration-guid-paths.tsv")).Select(x=>x.Split('\t')).ToArray();Check(table.Length==28&&table.All(x=>x.Length==3&&AssetDatabase.GUIDToAssetPath(x[0])==x[1]),"28 prior actual GUID/path identities");
 foreach(string n in new[]{"HPRAnimatorContract","HPRAnimationEventAudit"}){var a="Assets/"+n;var b=Root+"/"+n;Check(AssetDatabase.IsValidFolder(a)&&!AssetDatabase.IsValidFolder(b)&&!Directory.Exists(b)&&!File.Exists(b+".meta"),"create-only owned migration");var e=AssetDatabase.MoveAsset(a,b);Check(string.IsNullOrEmpty(e),"native move failed: "+e);}
 AssetDatabase.SaveAssets();AssetDatabase.Refresh();Check(table.All(x=>AssetDatabase.GUIDToAssetPath(x[0])==x[2]),"all 28 original GUIDs relocated correctly");Check(!AssetDatabase.IsValidFolder("Assets/HPRAnimatorContract")&&!AssetDatabase.IsValidFolder("Assets/HPRAnimationEventAudit"),"no old roots");File.WriteAllLines(Path.Combine(outdir,"migration-result.txt"),table.Select(x=>x[0]+" "+AssetDatabase.GUIDToAssetPath(x[0])).Prepend("HPR_GATE_GUID_MIGRATION_PASS"));
 }
}
#endif
