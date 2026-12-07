#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
public static class HprMaterialCompareExport
{
    public static void Run()
    {
        string output=Environment.GetEnvironmentVariable("HPR_MATERIAL_COMPARE_EXPORT");
        if(!UnityEngine.Application.isBatchMode || string.IsNullOrEmpty(output) || !Path.IsPathRooted(output) || File.Exists(output))
            throw new InvalidOperationException("New private export path required.");
        if(!AssetDatabase.IsValidFolder("Assets/HPRMaterialAssignmentCompare"))
            throw new InvalidOperationException("Original vendor root missing.");
#pragma warning disable 0618
        AssetDatabase.ExportPackage("Assets/HPRMaterialAssignmentCompare", output, ExportPackageOptions.Recurse);
#pragma warning restore 0618
        if(!File.Exists(output))throw new IOException("Native export missing.");
        UnityEngine.Debug.Log("HPR_MATERIAL_COMPARE_NATIVE_EXPORT_PASS");
    }
}
#endif
