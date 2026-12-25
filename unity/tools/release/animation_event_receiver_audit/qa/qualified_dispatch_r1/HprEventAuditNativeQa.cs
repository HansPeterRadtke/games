// PRIVATE source + real Unity integration fixture; excluded from exported product.
#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using HPR.AnimationEventAudit;

public static class HprEventAuditNativeQa
{
    private const string Root = "Assets/HPRPrivateEventAuditQA";
    private static string ExpectedReceipt => Environment.GetEnvironmentVariable("HPR_EVENT_AUDIT_RECEIPT");
    private static void Scope() { Require(Application.dataPath.StartsWith("/data/var/marketplace-account-setup/unity-producer-current/receipt-CALTASK_c222261c9cc28954fc66/native/",StringComparison.Ordinal), "Exact isolated private project"); }
    private static void Require(bool condition, string explanation)
    { if (!condition) throw new InvalidOperationException(explanation); }
    private static string Hash(string path) => Convert.ToBase64String(SHA256.Create().ComputeHash(File.ReadAllBytes(path)));

    public static void Export()
    {
        Scope(); Require(Application.isBatchMode, "Private native exporter only");
        string archive = Environment.GetEnvironmentVariable("HPR_EVENT_AUDIT_ARCHIVE");
        Require(!string.IsNullOrEmpty(archive) && !File.Exists(archive), "New private archive path required");

#if UNITY_6000_6_OR_NEWER
        UnityEditor.AssetPackage.Package.Export(new UnityEditor.AssetPackage.ExportPackageParameters("Assets/HPRAnimationEventAudit",archive,"",ExportPackageOptions.Recurse));
#else
        AssetDatabase.ExportPackage("Assets/HPRAnimationEventAudit", archive, ExportPackageOptions.Recurse);
#endif
        Require(new FileInfo(archive).Length > 4000, "Actual Unity package export unavailable");
        Debug.Log("HPR_ANIMATION_EVENT_EXPORT_PASS");
    }

    private static void Make(string label, string function, string secondFunction = null,
        bool requireReceiver = true)
    {
        var clip = new AnimationClip { name = label, frameRate = 60f };
        clip.SetCurve("", typeof(Transform), "m_LocalPosition.x",
            AnimationCurve.Linear(0f, 0f, 1f, 0.1f));
        string clipPath = Root + "/" + label + ".anim";
        AssetDatabase.CreateAsset(clip, clipPath);
        var one = new AnimationEvent { functionName = function, time = .25f,
            messageOptions = requireReceiver ? SendMessageOptions.RequireReceiver :
                SendMessageOptions.DontRequireReceiver };
        AnimationUtility.SetAnimationEvents(clip, secondFunction != null ?
            new[] { one, new AnimationEvent { functionName = secondFunction, time = .25f } } : new[] { one });
        string controllerPath = Root + "/" + label + ".controller";
        var controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
        Require(controller != null && controller.layers.Length > 0, "Unity did not create Animator controller");
        var state = controller.layers[0].stateMachine.AddState(label);
        state.motion = clip;
        EditorUtility.SetDirty(controller);
        var go = new GameObject(label + "-Animator");
        try
        {
            var animator = go.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            go.AddComponent<HprEventAuditFixtureReceiver>();
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, Root + "/" + label + ".prefab");
            Require(prefab != null, "Actual prefab save failed");
        }
        finally { UnityEngine.Object.DestroyImmediate(go); }
    }

    public static void Run()
    {
        Scope(); Require(Application.isBatchMode, "Native private QA uses batch mode");
        Require(!AssetDatabase.IsValidFolder(Root), "Use a fresh private buyer project without prior fixture");
        Require(!string.IsNullOrEmpty(ExpectedReceipt) && !File.Exists(ExpectedReceipt),
            "New test receipt required");
        Directory.CreateDirectory(Root);
        AssetDatabase.Refresh();
        // Independent method signature checks against compiled real attached
        // MonoBehaviour receiver type, including Unity 6.6 event info type.
        var receiverMethods = typeof(HprEventAuditFixtureReceiver).GetMethods(
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        Require(HprEventReceiverScanner.ReceiverSignatureStatus(receiverMethods, "OnStep") == "FOUND" &&
            HprEventReceiverScanner.ReceiverSignatureStatus(receiverMethods, "OnHiddenValid") == "FOUND" &&
            HprEventReceiverScanner.ReceiverSignatureStatus(receiverMethods, "TakesFloat") == "FOUND" &&
            HprEventReceiverScanner.ReceiverSignatureStatus(receiverMethods, "TakesEvent") == "FOUND" &&
            HprEventReceiverScanner.ReceiverSignatureStatus(receiverMethods, "TwoArguments") == "BAD_SIGNATURE" &&
            HprEventReceiverScanner.ReceiverSignatureStatus(receiverMethods, "ReturnsAValue") == "BAD_SIGNATURE" &&
            HprEventReceiverScanner.ReceiverSignatureStatus(receiverMethods, "DoesNotExist") == "MISSING" &&
            HprEventReceiverScanner.ReceiverSignatureStatus(receiverMethods, "") == "EMPTY",
            "Compiled real receiver method signature classification failed");
#if UNITY_6000_6_OR_NEWER
        Require(HprEventReceiverScanner.ReceiverSignatureStatus(receiverMethods, "TakesEventInfo") == "FOUND",
            "Valid current Unity AnimationEventInfo ref struct receiver not recognized");
#endif
        Require(HprEventReceiverScanner.HasReceiverOverloadReview(receiverMethods, "OverloadedProbe"),
            "overloaded receiver names are detected");
        Require(!HprEventReceiverScanner.HasReceiverOverloadReview(receiverMethods, "OnStep"),
            "single receiver names do not produce overload review");
        Make("Good", "OnStep");
        Make("Missing", "DoesNotExist");
        Make("Signature", "TwoArguments");
        Make("Duplicate", "OnStep", "OnStep");
        // A different callback name at the SAME timestamp is the actual
        // hidden marker reported by users; unlike identical events this
        // fixture also has an otherwise-missing second receiver.
        Make("HiddenOtherName", "OnStep", "DoesNotExist");
        // Real saved clip explicitly opts out of Unity's missing-receiver
        // warning. It must NOT be called a definite broken required callback.
        Make("OptionalMissing", "IntentionallyUnimplemented", requireReceiver: false);
        Make("OptionalEmpty", "", requireReceiver: false);
        // A named function exists, but its two-argument method cannot receive
        // native Animation Events. DontRequireReceiver still suppresses errors.
        Make("OptionalBadSignature", "TwoArguments", requireReceiver: false);
        AssetDatabase.SaveAssets();
        // Verify Unity saved the send-message option in real clip assets,
        // instead of proving only that the C# initializer accepted it.
        foreach (string optionalClipName in new[] { "OptionalMissing", "OptionalEmpty", "OptionalBadSignature" })
        {
            var savedClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Root + "/" + optionalClipName + ".anim");
            Require(savedClip != null, "Missing saved optional-receiver AnimationClip " + optionalClipName);
            var savedEvents = AnimationUtility.GetAnimationEvents(savedClip);
            Require(savedEvents.Length == 1 &&
                savedEvents[0].messageOptions == SendMessageOptions.DontRequireReceiver,
                "Unity did not preserve DontRequireReceiver in the saved clip " + optionalClipName);
        }
        var requiredClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Root + "/Signature.anim");
        var requiredEvents = AnimationUtility.GetAnimationEvents(requiredClip);
        Require(requiredEvents.Length == 1 &&
            requiredEvents[0].messageOptions == SendMessageOptions.RequireReceiver,
            "Unity lost the required-receiver flag from the actual saved clip");
        string[] protectedPaths = Directory.GetFiles(Root, "*", SearchOption.TopDirectoryOnly)
            .Where(p => p.EndsWith(".anim") || p.EndsWith(".prefab") ||
                p.EndsWith(".controller")).OrderBy(p => p).ToArray();
        Require(protectedPaths.Length == 24, "Expected eight real prefabs, clips and controllers");
        string[] before = protectedPaths.Select(Hash).ToArray();
        string manifestBefore = Hash("Packages/manifest.json");
        var report = HprEventReceiverScanner.Scan();
        Require(report.status == "FAIL" && report.prefabsInspected == 8 &&
            report.animatorsWithControllers == 8 && report.animationEventsInspected == 10,
            "Actual native scan failed to cover eight saved prefab/controller/event fixtures");
        var folderReport = HprEventReceiverScanner.Scan(Root);
        Require(folderReport.status == report.status && folderReport.prefabsInspected == 8 &&
            folderReport.findings.Count == report.findings.Count &&
            folderReport.scope.Contains(Root),
            "Folder-scoped native scan failed to match project-wide real prefab results");
        var invalidScope = HprEventReceiverScanner.Scan("Packages");
        Require(invalidScope.status == "INCOMPLETE" &&
                invalidScope.findings.Any(x => x.code == "SCAN_UNVERIFIED"),
            "Unsupported non-Assets folder was incorrectly reported as successfully scanned");
        Require(report.findings.Count(x => x.code == "NO_RECEIVER_METHOD") == 2 &&
            report.findings.Count(x => x.code == "INVALID_RECEIVER_SIGNATURE") == 1 &&
            report.findings.Count(x => x.code == "OVERLAPPING_EVENT_MARKERS") == 2 &&
            report.findings.Any(x => x.code == "OVERLAPPING_EVENT_MARKERS" &&
                x.prefabPath.EndsWith("/HiddenOtherName.prefab") &&
                x.explanation.Contains("'OnStep'")),
            "Native scan missed hidden differently named event or other receiver contracts");
        Require(report.findings.Count(x => x.code == "OPTIONAL_RECEIVER_ABSENT") == 3 &&
            report.findings.Any(x => x.prefabPath.EndsWith("/OptionalMissing.prefab") &&
                x.code == "OPTIONAL_RECEIVER_ABSENT") &&
            report.findings.Any(x => x.prefabPath.EndsWith("/OptionalEmpty.prefab") &&
                x.code == "OPTIONAL_RECEIVER_ABSENT") &&
            report.findings.Any(x => x.prefabPath.EndsWith("/OptionalBadSignature.prefab") &&
                x.code == "OPTIONAL_RECEIVER_ABSENT") &&
            !report.findings.Any(x => x.severity == "FAIL" &&
                (x.prefabPath.EndsWith("/OptionalMissing.prefab") ||
                 x.prefabPath.EndsWith("/OptionalEmpty.prefab") ||
                 x.prefabPath.EndsWith("/OptionalBadSignature.prefab"))),
            "Unity DontRequireReceiver optional events falsely classified as definite failures");
        Require(report.findings.Count == 8 && report.failures == 3 && report.reviews == 5,
            "Actual real prefab finding classification/count incorrect");
        var reportPath = Path.ChangeExtension(ExpectedReceipt, ".json");
        HprEventReceiverScanner.ExportNewJson(reportPath, report);
        string reportText = File.ReadAllText(reportPath);
        Require(reportText.Contains("NO_RECEIVER_METHOD") &&
            reportText.Contains("OVERLAPPING_EVENT_MARKERS") &&
            reportText.Contains("HPRPrivateEventAuditQA"), "Reported JSON lost native prefab evidence");
        string reportBefore = Hash(reportPath);
        bool refusedOverwrite = false;
        try { HprEventReceiverScanner.ExportNewJson(reportPath, report); }
        catch (IOException) { refusedOverwrite = true; }
        Require(refusedOverwrite && Hash(reportPath) == reportBefore, "Audit overwrote existing JSON output");
        string illegalOutput = "ProjectSettings/HprForbiddenEventAudit.json";
        bool refusedProjectWrite = false;
        try { HprEventReceiverScanner.ExportNewJson(illegalOutput, report); }
        catch (IOException) { refusedProjectWrite = true; }
        Require(refusedProjectWrite && !File.Exists(illegalOutput), "Audit allowed writing inside Unity project");
        var window = HprAnimationEventAuditWindow.Open();
        Require(window != null, "Real installed EditorWindow failed to open");
        try
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(HprAnimationEventAuditWindow).GetField("report", flags).SetValue(window, report);
            var current = (HprEventAuditReport)typeof(HprAnimationEventAuditWindow)
                .GetField("report", flags).GetValue(window);
            Require(current != null && current.failures == 3 && current.reviews == 5,
                "Native Editor window lost its receiver findings");
        }
        finally { window.Close(); }
        Require(manifestBefore == Hash("Packages/manifest.json") &&
            before.SequenceEqual(protectedPaths.Select(Hash)),
            "Read-only scan/report/window changed a prefab/clip/controller or package manifest");
#if UNITY_6000_6_OR_NEWER
        const string eventInfoStatus = "current_unity_event_info_receiver=PASS\n";
#else
        const string eventInfoStatus = "current_unity_event_info_receiver=NOT_APPLICABLE_ON_THIS_EDITOR\n";
#endif
        File.WriteAllText(ExpectedReceipt,
            "HPR_ANIMATION_EVENT_REAL_NATIVE_PASS\n" +
            "Unity=" + Application.unityVersion + "\n" +
            "real_prefabs=8\nreal_clips=8\nevents_scanned=10\n" +
            "missing_receiver=2\ninvalid_signature=1\noverlapping_same_time=2\n" +
            "overlap_with_different_name=PASS\nscoped_folder_scan=PASS\n" +
            "non_assets_scope_rejected=PASS\n" +
            "optional_missing_receiver_is_review_not_failure=PASS\n" +
            "optional_empty_event_is_review_not_failure=PASS\n" +
            "optional_bad_signature_is_review_not_failure=PASS\n" +
            "saved_message_options_roundtrip=PASS\n" +
            "actual_editor_window=PASS\nreceiver_signatures=PASS\n" +
            eventInfoStatus +
            "create_only_json=PASS\nproject_write_rejected=PASS\n" +
            "real_asset_hashes_and_manifest_unchanged=PASS\n");
        Debug.Log("HPR_ANIMATION_EVENT_REAL_NATIVE_PASS");
    }
}
#endif
