// Private author-only native export. Never include this fixture in the archive.
#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;
public static class HprNativeCandidateAuthorQa
{
    public static void Export()
    {
        string kind=Environment.GetEnvironmentVariable("HPR_NATIVE_CANDIDATE_KIND");
        string root=(kind=="optional-preflight"||kind=="optional-preflight-v6")?"Assets/HPRProjectPreflightSuite":
            (kind=="production-flow"||kind=="production-flow-v011"||kind=="production-flow-v012")?"Assets/HPRProductionFlowLab":
            (kind=="input-contracts-v5"||kind=="input-contracts-v6")?"Assets/HPRInputActionContracts":null;
        string target=Environment.GetEnvironmentVariable("HPR_NATIVE_CANDIDATE_ARCHIVE");
        if (!Application.isBatchMode || root==null || !AssetDatabase.IsValidFolder(root) ||
            string.IsNullOrEmpty(target) || !Path.IsPathRooted(target) ||
            !target.StartsWith("/data/var/marketplace-account-setup/unity-producer-current/",StringComparison.Ordinal) ||
            File.Exists(target))
            throw new InvalidOperationException("Expected a fresh private author and output.");
        AssetDatabase.ExportPackage(root,target,ExportPackageOptions.Recurse);
        if (!File.Exists(target) || new FileInfo(target).Length<1000)
            throw new InvalidOperationException("Native candidate archive missing.");
        Debug.Log("HPR_NATIVE_CANDIDATE_AUTHOR_EXPORT_PASS");
    }
}
#endif
