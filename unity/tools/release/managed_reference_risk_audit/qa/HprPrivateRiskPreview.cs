// PRIVATE actual EditorWindow screenshot/real click acceptance, never exported.
#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using HPR.ManagedReferenceRisk;
public static class HprPrivateRiskPreview
{
    private static HprManagedReferenceRiskWindow active;
    private static string initialTime;
    private static readonly FieldInfo ReportField = typeof(HprManagedReferenceRiskWindow).GetField(
        "report", BindingFlags.Instance | BindingFlags.NonPublic);

    private static void CheckRealScanButton()
    {
        if (active == null) { EditorApplication.update -= CheckRealScanButton; return; }
        var current = ReportField.GetValue(active) as HprManagedRiskReport;
        if (current == null || current.scannedUtc == initialTime) return;
        if (current.status != "RISK" || current.missingTypeReferences != 2 ||
            current.prefabAssetsInspected != 1 || current.scriptableAssetPathsInspected != 2)
            throw new InvalidOperationException("Actual Editor scan-button result incorrect");
        EditorApplication.update -= CheckRealScanButton;
        Debug.Log("HPR_MANAGED_RISK_REAL_MOUSE_RESCAN_PASS");
    }

    public static void Open()
    {
        var report = HprManagedReferenceScanner.Scan("Assets/HPRPrivateManagedReferenceQA");
        if (report.status != "RISK" || report.missingTypeReferences != 2 ||
            report.prefabAssetsInspected != 1 || report.scriptableAssetPathsInspected != 2)
            throw new InvalidOperationException("Expected new saved missing SerializeReference assets unavailable");
        active = HprManagedReferenceRiskWindow.Open();
        if (active == null || ReportField == null)
            throw new InvalidOperationException("Actual Editor window/report field missing");
        ReportField.SetValue(active, report);
        initialTime = report.scannedUtc;
        EditorApplication.update += CheckRealScanButton;
        active.position = new Rect(100, 85, 1120, 850);
        active.Focus(); active.Repaint();
        Debug.Log("HPR_MANAGED_RISK_REAL_PREVIEW_READY");
    }
}
#endif
