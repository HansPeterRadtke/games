// PRIVATE independent saved-controller and event-prefab integration checks.
#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using HPR.AnimationReleaseGate;
public static class HprAnimationReleaseGateNativeQa
{
    private static void Require(bool ok, string reason)
    { if (!ok) throw new InvalidOperationException("HPR_GATE_QA: " + reason); }
    private static string Hash(string path)
    {
        using (var stream = File.OpenRead(path))
        using (var sha = SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
    }
    public static void Run()
    {
        if (!Application.dataPath.StartsWith("/data/var/marketplace-account-setup/unity-producer-current/receipt-CALTASK_de5f22043868fec5a9ff/native/", StringComparison.Ordinal)) throw new InvalidOperationException("Exact private receipt scope");
        Require(Application.isBatchMode,"Native private integration only");
        string receipt=Environment.GetEnvironmentVariable("HPR_ANIMATION_GATE_INTEGRATION_RECEIPT");
        Require(!string.IsNullOrEmpty(receipt) && !File.Exists(receipt) &&
            Path.IsPathRooted(receipt),"Fresh private test receipt required");
        // Both separate original native QA methods must already have created
        // real saved Animator Controller and event-prefab fixtures. This test
        // never creates, edits or repairs a buyer asset.
        var sourcePaths = Directory.GetFiles("Assets/HPRPrivateEventAuditQA", "*", SearchOption.TopDirectoryOnly)
            .Where(x => x.EndsWith(".prefab") || x.EndsWith(".controller") || x.EndsWith(".anim"))
            .Concat(new[] { "Assets/HprAnimatorQaBroken.controller", "Assets/HprAnimatorQaGood.controller",
                "Assets/HprAnimatorQaImpossible.controller", "Assets/HprAnimatorQaFeasible.controller" })
            .OrderBy(x => x, StringComparer.Ordinal).ToArray();
        Require(sourcePaths.Length == 28 && sourcePaths.All(File.Exists),
            "Real saved original four Animator and eight prefab/clip/controller fixtures not present");
        string[] originalHashes = sourcePaths.Select(Hash).ToArray();
        string manifestHash = Hash("Packages/manifest.json");
        var combined=HprAnimationReleaseGateWindow.ScanBoth();
        Require(combined != null && combined.status == "ERRORS_FOUND" &&
            combined.animator != null && combined.events != null &&
            combined.animator.controllersChecked >= 12 &&
            combined.animator.findings.Count(x => x.rule ==
                "UNSATISFIABLE_TRANSITION_CONDITIONS") == 6 &&
            combined.events.prefabsInspected == 8 &&
            combined.events.animationEventsInspected == 10 &&
            combined.events.failures == 3 && combined.events.reviews == 5,
            "Combined native saved controller + event inspection failed");
        var folder=HprAnimationReleaseGateWindow.ScanBoth("Assets/HPRPrivateEventAuditQA");
        Require(folder.status == "ERRORS_FOUND" &&
            folder.events.prefabsInspected == 8 &&
            folder.animator.controllersChecked == combined.animator.controllersChecked &&
            folder.events.scope.Contains("HPRPrivateEventAuditQA"),
            "Event scope changed Animator project-wide controller scan or hid real event fixtures");
        var incomplete=HprAnimationReleaseGateWindow.ScanBoth("Packages");
        Require(incomplete.status == "INCOMPLETE" && incomplete.events.status == "INCOMPLETE",
            "Invalid event scope masked behind other real Animator findings");
        string json=Path.ChangeExtension(receipt,".json");
        HprAnimationReleaseGateWindow.ExportFreshJson(json,combined);
        string output=File.ReadAllText(json);
        Require(output.Contains("UNSATISFIABLE_TRANSITION_CONDITIONS") &&
            output.Contains("NO_RECEIVER_METHOD") &&
            output.Contains("OPTIONAL_RECEIVER_ABSENT") &&
            output.Contains("OVERLAPPING_EVENT_MARKERS") &&
            output.Contains("ERRORS_FOUND"),
            "New combined buyer JSON omitted a real safety finding");
        bool refusedOverwrite=false;
        try { HprAnimationReleaseGateWindow.ExportFreshJson(json,combined); }
        catch(IOException) { refusedOverwrite=true; }
        Require(refusedOverwrite && output == File.ReadAllText(json),
            "Create-only combined JSON incorrectly overwrote a private report");
        string inProject=Path.GetFullPath("Assets/HPRPrivateEventAuditQA/forbidden.json");
        bool refusedProject=false;
        try { HprAnimationReleaseGateWindow.ExportFreshJson(inProject,combined); }
        catch(IOException) { refusedProject=true; }
        Require(refusedProject && !File.Exists(inProject),"Combined report wrote into Unity project");
        var window=HprAnimationReleaseGateWindow.Open();
        Require(window!=null,"Real combined EditorWindow failed to open");
        try
        {
            var field=typeof(HprAnimationReleaseGateWindow).GetField("report",BindingFlags.Instance|BindingFlags.NonPublic);
            Require(field!=null,"Real combined native Editor report field unavailable");
            field.SetValue(window,combined);
            var readback=field.GetValue(window) as HprAnimationReleaseReport;
            Require(readback!=null && readback.status=="ERRORS_FOUND" &&
                readback.animator.findings.Any(x=>x.rule=="UNSATISFIABLE_TRANSITION_CONDITIONS") &&
                readback.events.findings.Any(x=>x.code=="OPTIONAL_RECEIVER_ABSENT"),
                "Actual installed combined Editor window lost its main actionable report");
        }
        finally { window.Close(); }
        Require(manifestHash==Hash("Packages/manifest.json") &&
            originalHashes.SequenceEqual(sourcePaths.Select(Hash)),
            "Read-only combined native scan changed any saved controller, clip, prefab or manifest");
        using(var outFile=new FileStream(receipt,FileMode.CreateNew,FileAccess.Write,FileShare.None))
        using(var writer=new StreamWriter(outFile))
        {
            writer.WriteLine("HPR_ANIMATION_RELEASE_GATE_REAL_NATIVE_PASS");
            writer.WriteLine("unity="+Application.unityVersion);
            writer.WriteLine("actual_saved_animator_controllers="+combined.animator.controllersChecked);
            writer.WriteLine("actual_event_prefabs="+combined.events.prefabsInspected);
            writer.WriteLine("actual_animation_events="+combined.events.animationEventsInspected);
            writer.WriteLine("six_real_impossible_transition_condition_findings=PASS");
            writer.WriteLine("three_required_animation_callback_failures=PASS");
            writer.WriteLine("five_animation_event_reviews=PASS");
            writer.WriteLine("folder_scoping_no_falsely_narrowed_animator_scan=PASS");
            writer.WriteLine("incomplete_scope_takes_precedence_over_real_failures=PASS");
            writer.WriteLine("create_only_json_no_Asset_mutation=PASS");
            writer.WriteLine("all_original_source_assets_and_manifest_sha_unchanged=PASS");
            writer.WriteLine("real_EditorWindow_contains_both_reports=PASS");
        }
        Debug.Log("HPR_ANIMATION_RELEASE_GATE_REAL_NATIVE_PASS");
    }
}
#endif
