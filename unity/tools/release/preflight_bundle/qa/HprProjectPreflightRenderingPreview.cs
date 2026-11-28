// PRIVATE native GUI mouse-driven QA, excluded from all buyer archives.
#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using HPR.ProjectPreflight;
public static class HprProjectPreflightRenderingPreview
{
    private static HprProjectPreflightWindow active;
    private static HprProjectPreflightReport before;
    private static readonly FieldInfo LastReport = typeof(HprProjectPreflightWindow).GetField(
        "last", BindingFlags.Instance | BindingFlags.NonPublic);
    private static void DetectActualMouseRescan()
    {
        if (active == null) { EditorApplication.update -= DetectActualMouseRescan; return; }
        var readback = LastReport.GetValue(active) as HprProjectPreflightReport;
        if (readback == null || System.Object.ReferenceEquals(readback, before)) return;
        if (readback.rendering == null ||
            readback.rendering.definiteFailures != 1 ||
            readback.rendering.reviews != 1 ||
            readback.status != "ISSUES_FOUND" ||
            readback.animator == null ||
            readback.animator.findings.FindAll(x =>
                x.rule == "UNSATISFIABLE_TRANSITION_CONDITIONS").Count != 6)
            throw new InvalidOperationException("Actual Project Preflight Rendering mouse scan returned wrong findings");
        EditorApplication.update -= DetectActualMouseRescan;
        Debug.Log("HPR_PROJECT_PREFLIGHT_RENDER_MOUSE_RESCAN_PASS");
    }
    public static void Open()
    {
        before=HprProjectPreflightWindow.ScanBoth();
        if (before == null || before.rendering == null ||
            before.rendering.definiteFailures != 1 || before.rendering.reviews != 1 ||
            before.animator == null ||
            before.animator.findings.FindAll(x=>x.rule ==
                "UNSATISFIABLE_TRANSITION_CONDITIONS").Count != 6)
            throw new InvalidOperationException("Actual saved shader and Animator native QA not available");
        HprProjectPreflightWindow.Open();
        active=EditorWindow.GetWindow<HprProjectPreflightWindow>("HPR Project Preflight");
        if (active == null || LastReport == null)
            throw new InvalidOperationException("Real Project Preflight Window could not be inspected");
        LastReport.SetValue(active,before);
        EditorApplication.update += DetectActualMouseRescan;
        active.position = new Rect(90, 85, 1230, 880);
        active.Focus(); active.Repaint();
        Debug.Log("HPR_PROJECT_PREFLIGHT_RENDER_REAL_GUI_READY");
    }
}
#endif
