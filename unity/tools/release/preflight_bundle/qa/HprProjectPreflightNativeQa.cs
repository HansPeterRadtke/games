#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using HPR.InputReadiness;
using HPR.AnimatorContract;
using HPR.RenderReadiness;
using HPR.ProjectPreflight;
using UnityEditor;
using UnityEngine;

// PRIVATE test fixture only; must never be included in sale archive.
public static class HprProjectPreflightNativeQa
{
    private static void Check(bool condition, string message)
    { if (!condition) throw new InvalidOperationException("HPR_PREFLIGHT_QA: " + message); }

    public static void Run()
    {
        string output = Environment.GetEnvironmentVariable("HPR_PREFLIGHT_QA_OUT");
        Check(Application.isBatchMode && !string.IsNullOrWhiteSpace(output) &&
            output.StartsWith("/data/var/marketplace-account-setup/", StringComparison.Ordinal) &&
            !Directory.Exists(output) && !File.Exists(output), "fresh private QA output required");
        Directory.CreateDirectory(output);
        var report = HprProjectPreflightWindow.ScanBoth();
        Check(report != null && report.input != null && report.animator != null &&
              report.rendering != null && report.pipeline != null, "combined safety checks missing");
        Check(report.unityVersion == Application.unityVersion &&
            report.input.editorVersion == Application.unityVersion &&
            report.animator.unityVersion == Application.unityVersion &&
            report.rendering.unityVersion == Application.unityVersion &&
            report.pipeline.unityVersion == Application.unityVersion, "wrong editor version");
        Check(report.animator.controllersChecked >= 1, "real Animator assets were not scanned");
        Check(report.input.scriptsRead >= 1, "real runtime source was not scanned");
        // The exact four-module independent buyer must first save a real
        // Shader/Material and a prefab with one intentionally empty slot.
        // Its disposable source shader is then removed and Unity reopened.
        Check(AssetDatabase.IsValidFolder("Assets/HPRPrivateRenderQA"),
              "Required real saved broken-shader fixture absent");
        Check(report.rendering.status == "ERRORS_FOUND" &&
              report.rendering.definiteFailures == 1 &&
              report.rendering.reviews == 1 && report.rendering.unverified == 0 &&
              report.rendering.materialSubassetsInspected == 2 &&
              report.rendering.prefabPathsInspected == 1 &&
              report.rendering.findings.Any(f => f.code == "BROKEN_SHADER_REFERENCE" &&
                  f.assetPath == "Assets/HPRPrivateRenderQA/TemporaryShader.mat") &&
              report.rendering.findings.Any(f => f.code == "EMPTY_RENDERER_MATERIAL_SLOT" &&
                  f.assetPath == "Assets/HPRPrivateRenderQA/MissingSlot.prefab"),
              "Native genuine broken shader/Renderer slot missing from combined safety report");
        var selectedRendering = HprProjectPreflightWindow.ScanBoth("Assets/HPRPrivateRenderQA");
        Check(selectedRendering.rendering.materialPathsInspected == 2 &&
              selectedRendering.rendering.definiteFailures == 1 &&
              selectedRendering.rendering.reviews == 1 &&
              selectedRendering.animator.controllersChecked == report.animator.controllersChecked &&
              selectedRendering.status == report.status,
              "Rendering scope incorrectly narrowed Input/Animator or hid original shader risk");
        var invalidFolder = HprProjectPreflightWindow.ScanBoth("Packages");
        Check(invalidFolder.status == "INCOMPLETE" &&
              invalidFolder.rendering.status == "INCOMPLETE",
              "Unsupported material folder was wrongly reported complete despite Animator errors");

        Check(report.status == HprProjectPreflightWindow.Classify(report.input, report.animator,
              report.rendering, report.pipeline, report.unity7),
            "live combined status disagrees with independent classification");
        Check(HprProjectPreflightWindow.Classify(new InputAuditReport { result = "INCOMPLETE" },
                   new AnimatorContractReport { status = "NO_ISSUES_IN_CHECKED_CONTRACTS" }) == "INCOMPLETE",
                   "incomplete input did not fail closed");
        Check(HprProjectPreflightWindow.Classify(new InputAuditReport { result = "NO_OBVIOUS_RISK_DETECTED" },
                   new AnimatorContractReport { status = "INCOMPLETE" }) == "INCOMPLETE",
                   "incomplete animator did not fail closed");
        Check(HprProjectPreflightWindow.Classify(new InputAuditReport { result = "REVIEW_REQUIRED", uncertainRisks = 1 },
                   new AnimatorContractReport { status = "NO_ISSUES_IN_CHECKED_CONTRACTS" }) == "REVIEW_REQUIRED",
                   "uncertain input erroneously considered clean");
        Check(HprProjectPreflightWindow.Classify(new InputAuditReport { result = "NO_OBVIOUS_RISK_DETECTED" },
                   new AnimatorContractReport { status = "ISSUES_FOUND", definiteFindings = 1 }) == "ISSUES_FOUND",
                   "broken Animator contract omitted from combined status");
        Check(HprProjectPreflightWindow.Classify(new InputAuditReport { result = "NO_OBVIOUS_RISK_DETECTED" },
                  new AnimatorContractReport { status = "NO_ISSUES_IN_CHECKED_CONTRACTS" },
                  new HprRenderReadinessReport { status = "INCOMPLETE", unverified = 1 }) == "INCOMPLETE",
              "Unverified material risk incorrectly marked safe");
        Check(HprProjectPreflightWindow.Classify(new InputAuditReport { result = "NO_OBVIOUS_RISK_DETECTED" },
                  new AnimatorContractReport { status = "NO_ISSUES_IN_CHECKED_CONTRACTS" },
                  new HprRenderReadinessReport { status = "ERRORS_FOUND", definiteFailures = 1 }) == "ISSUES_FOUND",
              "Broken shader failed to make combined report a definite risk");
        Check(HprProjectPreflightWindow.Classify(new InputAuditReport { result = "NO_OBVIOUS_RISK_DETECTED" },
                  new AnimatorContractReport { status = "NO_ISSUES_IN_CHECKED_CONTRACTS" },
                  new HprRenderReadinessReport { status = "REVIEW_REQUIRED", reviews = 1 }) == "REVIEW_REQUIRED",
              "Optional empty Renderer slot did not require review");
        string target = Path.Combine(output, "combined-report.json");
        HprProjectPreflightWindow.SaveReportFresh(report, target);
        string first = File.ReadAllText(target);
        Check(first.Contains("inputHandling") && first.Contains("controllersChecked") &&
              first.Contains("unityVersion") && first.Contains("rendering") && first.Contains("pipeline") &&
              first.Contains("BROKEN_SHADER_REFERENCE") &&
              first.Contains("EMPTY_RENDERER_MATERIAL_SLOT"),
              "Combined JSON lost real rendering problems or original scanner evidence");
        bool overwriteBlocked = false;
        try { HprProjectPreflightWindow.SaveReportFresh(report, target); }
        catch (IOException) { overwriteBlocked = true; }
        Check(overwriteBlocked && File.ReadAllText(target) == first, "existing combined report overwritten");
        var forbidden = Path.GetFullPath("Assets/PrivateCombinedReportForbidden.json");
        bool inProjectBlocked = false;
        try { HprProjectPreflightWindow.SaveReportFresh(report, forbidden); }
        catch (IOException) { inProjectBlocked = true; }
        Check(inProjectBlocked && !File.Exists(forbidden),
              "Combined report wrote into original Unity buyer project");
        File.WriteAllText(Path.Combine(output, "receipt.txt"),
            "actual_both_audits_scanned=PASS\n" +
            "input_and_animator_versions=PASS\n" +
            "incomplete_input_fails_closed=PASS\n" +
            "incomplete_animator_fails_closed=PASS\n" +
            "uncertain_input_requires_review=PASS\n" +
            "animator_risk_propagates=PASS\n" +
            "create_only_json_export=PASS\n" +
            "json_contains_both_reports=PASS\n" +
            "real_saved_shader_and_empty_material_slot_in_combined_bundle=PASS\n" +
            "material_scope_does_not_narrow_input_animator=PASS\n" +
            "invalid_material_scope_fails_closed=PASS\n" +
            "combined_json_create_only_outside_project=PASS\n");
        Debug.Log("HPR_PROJECT_PREFLIGHT_NATIVE_QA_PASS " + report.status +
                  " scripts=" + report.input.scriptsRead +
                  " controllers=" + report.animator.controllersChecked +
                  " animator_findings=" + report.animator.definiteFindings +
                  " input_risks=" + report.input.definiteRisks);
    }
}
#endif
