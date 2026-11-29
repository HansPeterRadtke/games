// PRIVATE UNEXECUTED native Unity Editor author QA. Never ship with Assets.
// Only copy into Assets/Editor of a separately permitted disposable test project.
#if UNITY_EDITOR
using System;
using System.IO;
using System.Security.Cryptography;
using HPR.ProjectPreflightDelta;
using UnityEditor;
using UnityEngine;
public static class HprPreflightDeltaNativeQa
{
    static void Need(bool good,string why)
    {if(!good)throw new InvalidOperationException("HPR_DELTA_NATIVE_QA " + why);}
    static string Sha(string filename)
    {
        using(var stream=File.OpenRead(filename))
        using(var hash=SHA256.Create())
            return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-","");
    }
    public static void Run()
    {
        string previous=Environment.GetEnvironmentVariable("HPR_DELTA_QA_BASELINE");
        string current=Environment.GetEnvironmentVariable("HPR_DELTA_QA_CURRENT");
        string destination=Environment.GetEnvironmentVariable("HPR_DELTA_QA_OUT");
        Need(Application.isBatchMode && !string.IsNullOrWhiteSpace(previous) &&
             !string.IsNullOrWhiteSpace(current) &&
             !string.IsNullOrWhiteSpace(destination) &&
             Path.IsPathRooted(destination) &&
             destination.StartsWith("/data/var/marketplace-account-setup/unity-producer-current/",
                StringComparison.Ordinal) &&
             !Directory.Exists(destination) && !File.Exists(destination),
             "Use a new private evidence destination outside this disposable Unity test project");
        string previousSha=Sha(previous),currentSha=Sha(current);
        var oldReport=HprPreflightDeltaWindow.ReadSavedPreflight(previous);
        var newReport=HprPreflightDeltaWindow.ReadSavedPreflight(current);
        var delta=HprPreflightDeltaCore.Compare(oldReport,newReport);
        Need(delta.status!="NOT_COMPARED" && delta.status!="INCOMPLETE",
             "Genuine source snapshots could not be compared in native Unity");
        Need(delta.versionMismatch && delta.status=="REVIEW_REQUIRED" &&
             delta.newFindingsCount==0 && delta.clearedFindingsCount==0 &&
             delta.unchangedFindingsCount>=16,
             "Original Unity2022/Unity6 preflight snapshots require review but contain matching findings");
        Need(Sha(previous)==previousSha && Sha(current)==currentSha,
             "Snapshot comparison must not modify original private native QA reports");
        Directory.CreateDirectory(destination);
        string output=Path.Combine(destination,"native-preflight-delta-report.json");
        HprPreflightDeltaWindow.SaveNewResult(delta,output);
        Need(File.Exists(output) && Sha(previous)==previousSha && Sha(current)==currentSha,
             "Create-only JSON must not change original saved scan reports");
        File.WriteAllText(Path.Combine(destination,"native-delta-receipt.txt"),
             "NATIVE_PROJECT_PREFLIGHT_DELTA_QA=PASS\n"+
             "Editor="+Application.unityVersion+"\n"+
             "BaselineEditor="+oldReport.unityVersion+"\n"+
             "CurrentEditor="+newReport.unityVersion+"\n"+
             "Unchanged="+delta.unchangedFindingsCount+"\n"+
             "ORIGINAL_NATIVE_SNAPSHOT_SHA_UNCHANGED=PASS\n");
    }
}
#endif
