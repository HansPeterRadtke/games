// Private dependency-absent clean buyer fixture; never shipped.
#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEngine;
using HPR.InputActionContracts;
public static class HprInputActionV5AbsentQa
{
    public static void Verify()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Private batch fixture only.");
        string output=Environment.GetEnvironmentVariable("HPR_INPUT_CONSUMER_NATIVE_OUT");
        if (string.IsNullOrEmpty(output)||!Path.IsPathRooted(output)||
            !Path.GetFullPath(output).StartsWith("/data/var/marketplace-account-setup/unity-producer-current/",StringComparison.Ordinal)||
            !Directory.Exists(output))throw new InvalidOperationException("Private output required.");
        var manifest=File.ReadAllBytes("Packages/manifest.json");
        var legacy=Scanner.Scan("Assets");
        var optional=Scanner.Scan("Assets",null,true);
        foreach (var report in new[]{legacy,optional})
            if (report.status!="INCOMPLETE"||report.unverified!=1||report.findings.Count!=1||
                report.findings[0].code!="SCAN_INCOMPLETE"||
                !report.findings[0].message.Contains("Installed Input System")||
                report.consumerComponentsInspected!=0||report.consumerFieldsInspected!=0)
                throw new InvalidOperationException("Missing dependency must fail closed in both scan modes.");
        if(legacy.consumerFieldsRequested||!optional.consumerFieldsRequested)
            throw new InvalidOperationException("Requested optional scope not retained.");
        Scanner.Export(legacy,Path.Combine(output,"input-v5-absent-default.json"));
        Scanner.Export(optional,Path.Combine(output,"input-v5-absent-consumer.json"));
        if(!manifest.SequenceEqual(File.ReadAllBytes("Packages/manifest.json")))
            throw new InvalidOperationException("Audit changed package manifest.");
        Debug.Log("HPR_INPUT_V5_ABSENT_PASS");
    }
}
#endif
