// PRIVATE author/buyer native fixture, never shipped with the original product.
#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using HPR.GitAssetIdentity;
using UnityEditor;
using UnityEngine;

public static class HprGitIdentityNativeQa
{
    const string Vendor="Assets/HPRGitAssetIdentity";
    const string PrefabPath="Assets/HprPrivateNativeIdentity.prefab";
    static string Out=>Environment.GetEnvironmentVariable("HPR_GIT_NATIVE_OUT");
    static string Fixture=>Environment.GetEnvironmentVariable("HPR_GIT_NATIVE_FIXTURE");
    static void Check(bool value,string what){if(!value)throw new Exception("HPR_NATIVE_GIT_IDENTITY_FAIL "+what);}
    static string Sha(string p)
    {
        using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(p)));
    }

    public static void Author()
    {
        Check(Directory.Exists(Out)&&Directory.Exists(Fixture),"private fixture directories exist");
        Check(AssetDatabase.LoadAssetAtPath<MonoScript>(Vendor+"/Editor/HprGitAssetIdentityCore.cs")!=null,
            "actual original C# asset imported");
        var robot=new GameObject("Private original native identity QA");
        robot.AddComponent<BoxCollider>();
        try
        {
            Check(PrefabUtility.SaveAsPrefabAsset(robot,PrefabPath)!=null,"native Unity prefab authored");
        }
        finally {UnityEngine.Object.DestroyImmediate(robot);}
        AssetDatabase.SaveAssets();
        string original=AssetDatabase.AssetPathToGUID(PrefabPath);
        Check(original.Length==32&&File.ReadAllText(PrefabPath+".meta").Contains("guid: "+original),"real Unity GUID verified");
        Directory.CreateDirectory(Path.Combine(Fixture,"Assets"));
        File.Copy(PrefabPath,Path.Combine(Fixture,"Assets/HprPrivateNativeIdentity.prefab"));
        File.Copy(PrefabPath+".meta",Path.Combine(Fixture,"Assets/HprPrivateNativeIdentity.prefab.meta"));
        string package=Path.Combine(Out,"HPR_Git_Asset_Identity_PRIVATE.unitypackage");
        Check(!File.Exists(package),"fresh output package");
        AssetDatabase.ExportPackage(Vendor,package,ExportPackageOptions.Recurse);
        Check(File.Exists(package)&&new FileInfo(package).Length>100,"native Unity archive exported");
        File.WriteAllText(Path.Combine(Out,"native-author-receipt.txt"),"HPR_NATIVE_GIT_IDENTITY_AUTHOR_PASS\n"+Application.unityVersion+"\n"+original+"\n");
        Debug.Log("HPR_NATIVE_GIT_IDENTITY_AUTHOR_PASS");
    }

    public static void Buyer()
    {
        Check(AssetDatabase.LoadAssetAtPath<MonoScript>(Vendor+"/Editor/HprGitAssetIdentityCore.cs")!=null,
            "actual independent buyer import compiled and loaded product C#");
        Check(AssetDatabase.LoadAssetAtPath<MonoScript>(Vendor+"/Editor/HprGitAssetIdentityWindow.cs")!=null,
            "actual buyer UI script imported");
        string meta=Path.Combine(Fixture,"Assets/HprPrivateNativeIdentity.prefab.meta");
        string prefab=Path.Combine(Fixture,"Assets/HprPrivateNativeIdentity.prefab");
        string index=Path.Combine(Fixture,".git/index");
        string m=Sha(meta),p=Sha(prefab),i=Sha(index);
        var report=HprGitAssetIdentityAudit.Run(Fixture);
        Check(report.status=="ISSUES_FOUND"&&!report.incomplete,"actual Unity managed runtime executed Git audit");
        Check(report.findings.Any(f=>f.code=="WORKING_GUID_DIFFERS_FROM_HEAD"&&f.path=="Assets/HprPrivateNativeIdentity.prefab.meta")&&
              report.findings.Any(f=>f.code=="WORKING_GUID_DIFFERS_FROM_INDEX"),
            "native-authored prefab changed local GUID detected against both Git states");
        Check(m==Sha(meta)&&p==Sha(prefab)&&i==Sha(index),"original prefab, metadata and Git index untouched");
        string output=Path.Combine(Out,"native-buyer-report.json");
        HprGitAssetIdentityWindow.ExportFresh(report,output,Fixture);
        Check(File.Exists(output)&&File.ReadAllText(output).Contains("WORKING_GUID_DIFFERS_FROM_HEAD"),
            "actual Unity JsonUtility and create-only report export");
        bool rejected=false;
        try{HprGitAssetIdentityWindow.ExportFresh(report,output,Fixture);}catch(IOException){rejected=true;}
        Check(rejected,"actual native export refuses overwrite");
        File.WriteAllText(Path.Combine(Out,"native-buyer-receipt.txt"),"HPR_NATIVE_GIT_IDENTITY_BUYER_PASS\n"+Application.unityVersion+"\noriginal_prefab_and_meta_and_index_unchanged=PASS\ncreate_only_report=PASS\n");
        Debug.Log("HPR_NATIVE_GIT_IDENTITY_BUYER_PASS");
    }

    public static void Preview()
    {
        EditorApplication.delayCall+=()=>
        {
            var w=EditorWindow.GetWindow<HprGitAssetIdentityWindow>();
            w.titleContent=new GUIContent("Git Asset Identity");
            w.ShowUtility();w.position=new Rect(120,90,1240,820);
            var field=typeof(HprGitAssetIdentityWindow).GetField("report",BindingFlags.NonPublic|BindingFlags.Instance);
            Check(field!=null,"actual report field");
            Debug.Log("HPR_GIT_IDENTITY_REAL_GUI_READY");
            EditorApplication.update+=Poll;
            void Poll()
            {
                if(w==null){EditorApplication.update-=Poll;return;}
                var result=field.GetValue(w) as HprGitIdentityReport;
                if(result==null)return;
                EditorApplication.update-=Poll;
                Check(result.status=="ISSUES_FOUND"&&result.findings.Any(f=>f.code=="WORKING_GUID_DIFFERS_FROM_HEAD"),
                    "real GUI run returned actual changed-GUID finding");
                Debug.Log("HPR_GIT_IDENTITY_REAL_MOUSE_SCAN_PASS");
                File.WriteAllText(Path.Combine(Out,"native-gui-click-receipt.txt"),
                    "HPR_GIT_IDENTITY_REAL_MOUSE_SCAN_PASS\n"+Application.unityVersion+"\n");
            }
        };
    }
}
#endif
