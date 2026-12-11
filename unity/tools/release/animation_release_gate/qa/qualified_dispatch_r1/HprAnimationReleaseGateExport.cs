// PRIVATE fixed-scope three first-party module exporter, not a buyer asset.
#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;
public static class HprAnimationReleaseGateExport
{
    public static void Run()
    {
        if (!Application.dataPath.StartsWith("/data/var/marketplace-account-setup/unity-producer-current/receipt-CALTASK_de5f22043868fec5a9ff/native/", StringComparison.Ordinal)) throw new InvalidOperationException("Exact private receipt scope");
        string destination = Environment.GetEnvironmentVariable("HPR_ANIMATION_GATE_ARCHIVE");
        if (!Application.isBatchMode || string.IsNullOrEmpty(destination) ||
            !Path.IsPathRooted(destination) || File.Exists(destination) || Directory.Exists(destination))
            throw new InvalidOperationException("Private unique absolute bundle destination required");
        string[] roots = { "Assets/HPRAnimatorContract", "Assets/HPRAnimationEventAudit",
                           "Assets/HPRAnimationReleaseGate" };
        foreach (var root in roots)
            if (!AssetDatabase.IsValidFolder(root))
                throw new InvalidOperationException("Missing one expected first-party buyer module: " + root);
        AssetDatabase.ExportPackage(roots, destination, ExportPackageOptions.Recurse);
        if (!File.Exists(destination) || new FileInfo(destination).Length < 8000)
            throw new InvalidOperationException("Combined native bundle is absent or unexpectedly small");
        Debug.Log("HPR_ANIMATION_RELEASE_GATE_NATIVE_EXPORT_PASS");
    }
}
#endif
