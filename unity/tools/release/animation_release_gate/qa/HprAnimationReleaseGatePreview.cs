// PRIVATE genuine GUI and mouse-scan QA; never included in buyer package.
#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using HPR.AnimationReleaseGate;
public static class HprAnimationReleaseGatePreview
{
    private static HprAnimationReleaseGateWindow active;
    private static string originalTime;
    private static readonly FieldInfo ReportField = typeof(HprAnimationReleaseGateWindow)
        .GetField("report", BindingFlags.Instance | BindingFlags.NonPublic);

    private static void ConfirmClick()
    {
        if (active == null) { EditorApplication.update -= ConfirmClick; return; }
        var r = ReportField.GetValue(active) as HprAnimationReleaseReport;
        if (r == null || r.scannedUtc == originalTime) return;
        if (r.status != "ERRORS_FOUND" || r.animator == null || r.events == null ||
            r.animator.findings.FindAll(x => x.rule == "UNSATISFIABLE_TRANSITION_CONDITIONS").Count != 6 ||
            r.events.failures != 3 || r.events.reviews != 5)
            throw new InvalidOperationException("Mouse-click scan failed to reproduce actual combined QA results");
        EditorApplication.update -= ConfirmClick;
        Debug.Log("HPR_ANIMATION_RELEASE_GATE_REAL_MOUSE_RESCAN_PASS");
    }

    public static void Open()
    {
        var report = HprAnimationReleaseGateWindow.ScanBoth();
        if (report.status != "ERRORS_FOUND" ||
            report.animator == null || report.events == null ||
            report.animator.findings.FindAll(x => x.rule == "UNSATISFIABLE_TRANSITION_CONDITIONS").Count != 6 ||
            report.events.failures != 3 || report.events.reviews != 5)
            throw new InvalidOperationException("Actual native saved Controller/Prefab QA not imported");
        active = HprAnimationReleaseGateWindow.Open();
        if (active == null || ReportField == null)
            throw new InvalidOperationException("Combined native Editor UI not available");
        ReportField.SetValue(active, report);
        originalTime = report.scannedUtc;
        EditorApplication.update += ConfirmClick;
        active.position = new Rect(100, 85, 1210, 870);
        active.Focus(); active.Repaint();
        Debug.Log("HPR_ANIMATION_RELEASE_GATE_REAL_PREVIEW_READY");
    }
}
#endif
