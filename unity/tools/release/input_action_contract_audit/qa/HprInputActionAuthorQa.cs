#if UNITY_EDITOR
// Private author only. Never shipped.
using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using HPR.InputActionContracts;
public static class HprInputActionAuthorQa
{
    public static void Export()
    {
        var report=Scanner.Scan("Assets");
        if(report.status!="INCOMPLETE"||report.findings.Count!=1||
           report.findings[0].code!="SCAN_INCOMPLETE"||
           !report.findings[0].message.Contains("Installed Input System"))
            throw new Exception("Missing optional package did not fail closed");
        var output=Environment.GetEnvironmentVariable("HPR_INPUT_ACTION_NATIVE_ARCHIVE");
        if(!Path.IsPathRooted(output)||File.Exists(output))throw new Exception("Expected new archive");
        AssetDatabase.ExportPackage("Assets/HPRInputActionContracts",output,ExportPackageOptions.Recurse);
        if(!File.Exists(output)||new FileInfo(output).Length<1024)throw new Exception("Missing native archive");
        Debug.Log("HPR_INPUT_ACTION_NO_PACKAGE_AND_NATIVE_EXPORT_PASS");
    }
}
#endif
