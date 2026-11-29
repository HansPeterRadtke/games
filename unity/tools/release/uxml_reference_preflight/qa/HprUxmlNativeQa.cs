// Private, UNEXECUTED Unity-native author acceptance fixture.
// Copy to Assets/Editor of an independent disposable project, NEVER buyer root.
#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using HPR.UxmlReferencePreflight;
using UnityEditor;
using UnityEngine;
public static class HprUxmlNativeQa
{
    const string Folder = "Assets/HPR_UXML_QA_PRIVATE";
    static void Require(bool good,string reason)
    { if(!good) throw new InvalidOperationException("HPR_UXML_NATIVE_QA: "+reason); }
    static string Sha(string file)
    {
        using(var stream=File.OpenRead(file))
        using(var hash=SHA256.Create())
            return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "");
    }
    public static void Run()
    {
        string evidence=Environment.GetEnvironmentVariable("HPR_UXML_QA_OUT");
        Require(Application.isBatchMode && !string.IsNullOrEmpty(evidence) &&
            Path.IsPathRooted(evidence) &&
            evidence.StartsWith("/data/var/marketplace-account-setup/unity-producer-current/",StringComparison.Ordinal) &&
            !File.Exists(evidence) && !Directory.Exists(evidence),
            "Use a new private evidence directory outside buyer project");
        Require(!Directory.Exists(Folder) && !AssetDatabase.IsValidFolder(Folder),
            "QA must not modify another existing folder");
        Directory.CreateDirectory(Folder);
        string style=Folder+"/Actual.uss";
        string valid=Folder+"/Healthy.uxml";
        string bad=Folder+"/Broken.uxml";
        File.WriteAllText(style,".root { display: flex; }");
        File.WriteAllText(valid,
            "<ui:UXML xmlns:ui=\"UnityEngine.UIElements\"><Style src=\"Actual.uss\" /></ui:UXML>");
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        var originalStyle=Sha(style);
        var originalHealthy=Sha(valid);
        var good=UxmlReferenceCore.Scan(Application.dataPath,Folder,
            p=>AssetDatabase.LoadMainAssetAtPath(p)!=null,
            guid=>AssetDatabase.GUIDToAssetPath(guid),null,Application.unityVersion);
        Require(good.status=="CLEAR_WITH_LIMITS" && good.uxmlFilesVisited==1 &&
            good.referencesWithTargets==1 && !good.incomplete,
            "Valid native UXML stylesheet path must pass limited scan");
        Require(Sha(style)==originalStyle && Sha(valid)==originalHealthy,
            "Read-only scan unexpectedly changed original authored UI source files");
        File.WriteAllText(bad,
            "<ui:UXML xmlns:ui=\"UnityEngine.UIElements\"><Style src=\"Deleted.uss\" /></ui:UXML>");
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        string badBefore=Sha(bad);
        var broken=UxmlReferenceCore.Scan(Application.dataPath,Folder,
            p=>AssetDatabase.LoadMainAssetAtPath(p)!=null,
            guid=>AssetDatabase.GUIDToAssetPath(guid),null,Application.unityVersion);
        Require(broken.status=="REVIEW_REQUIRED" && broken.uxmlFilesVisited==2 &&
            broken.findings.Any(x=>x.kind=="MISSING_REFERENCE_PATH_REVIEW"),
            "Deleted USS source path must be reported as review, not implicit auto-fix");
        Require(Sha(style)==originalStyle && Sha(valid)==originalHealthy && Sha(bad)==badBefore,
            "Read-only scan unexpectedly altered original UXML or USS bytes");
        Directory.CreateDirectory(evidence);
        UxmlReferenceWindow.ExportFreshJson(Path.Combine(evidence,"valid.json"),good);
        UxmlReferenceWindow.ExportFreshJson(Path.Combine(evidence,"missing-uss.json"),broken);
        File.WriteAllText(Path.Combine(evidence,"native-qa-receipt.txt"),
            "NATIVE_EDITOR_QA=PASS\nUnity="+Application.unityVersion+
            "\nDocuments="+broken.uxmlFilesVisited+
            "\nMissingReferences="+broken.reviews+
            "\nORIGINAL_UXML_USS_BYTES_UNCHANGED=PASS\n");
    }
}
#endif
