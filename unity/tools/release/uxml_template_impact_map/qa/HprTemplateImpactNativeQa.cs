// PRIVATE UNEXECUTED native Unity author fixture. Copy only to Assets/Editor
// inside a NEW disposable project with original buyer root. Not buyer code.
#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using HPR.UxmlTemplateImpact;
using UnityEditor;
using UnityEngine;
public static class HprTemplateImpactNativeQa
{
    private const string Folder="Assets/HPR_TEMPLATE_IMPACT_PRIVATE_QA";
    private const string Parent="Assets/HPR_TEMPLATE_IMPACT_PRIVATE_QA/Parent.uxml";
    private const string Child="Assets/HPR_TEMPLATE_IMPACT_PRIVATE_QA/Child.uxml";
    private static void Need(bool okay,string message)
    {if(!okay)throw new InvalidOperationException("HPR_TEMPLATE_IMPACT_NATIVE_QA: "+message);}
    private static string Hash(string p)
    {
        using(var file=File.OpenRead(p))
        using(var hash=SHA256.Create())
            return BitConverter.ToString(hash.ComputeHash(file)).Replace("-","");
    }
    public static void Run()
    {
        string evidence=Environment.GetEnvironmentVariable("HPR_TEMPLATE_IMPACT_QA_OUT");
        Need(Application.isBatchMode && !string.IsNullOrWhiteSpace(evidence) &&
            Path.IsPathRooted(evidence) &&
            evidence.StartsWith("/data/var/marketplace-account-setup/unity-producer-current/",StringComparison.Ordinal) &&
            !Directory.Exists(evidence) && !File.Exists(evidence),
            "Evidence folder must be fresh and under private producer storage");
        Need(!Directory.Exists(Folder) && !AssetDatabase.IsValidFolder(Folder),
            "Original fixture folder collision, refusing to write");
        Directory.CreateDirectory(Folder);
        File.WriteAllText(Parent,
            "<UXML xmlns=\"UnityEngine.UIElements\"><Template name=\"row\" src=\"Child.uxml\"/><Instance template=\"row\"/></UXML>");
        File.WriteAllText(Child,"<UXML xmlns=\"UnityEngine.UIElements\"><Label name=\"leaf\"/></UXML>");
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        string parentBefore=Hash(Parent);string childBefore=Hash(Child);
        var good=TemplateImpactScanner.Scan(Application.dataPath,
            guid=>AssetDatabase.GUIDToAssetPath(guid),null,Application.unityVersion);
        Need(good.status=="CLEAR_WITH_LIMITS" && good.edgesValidated>=1 &&
            good.nodes.Any(n=>n.path==Child && n.transitiveConsumers>=1),
            "Native source must report a valid real used template and inverse parent impact");
        Need(Hash(Parent)==parentBefore && Hash(Child)==childBefore,
            "Read-only scan modified original UXML source bytes");
        File.WriteAllText(Child,
            "<UXML xmlns=\"UnityEngine.UIElements\"><Template name=\"parent\" src=\"Parent.uxml\"/><Instance template=\"parent\"/></UXML>");
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        string childCyclicBefore=Hash(Child);
        var cyclic=TemplateImpactScanner.Scan(Application.dataPath,
            guid=>AssetDatabase.GUIDToAssetPath(guid),null,Application.unityVersion);
        Need(cyclic.status=="REVIEW_REQUIRED" && cyclic.possibleCycles>=1 &&
            cyclic.findings.Any(f=>f.kind=="POTENTIAL_UXML_TEMPLATE_CYCLE"),
            "A deliberately used two-file cycle must generate an independent caution");
        Need(Hash(Parent)==parentBefore && Hash(Child)==childCyclicBefore,
            "Read-only cycle inspection changed original authored UXML files");
        Directory.CreateDirectory(evidence);
        TemplateImpactWindow.ExportFreshJson(Path.Combine(evidence,"valid-map.json"),good);
        TemplateImpactWindow.ExportFreshJson(Path.Combine(evidence,"cycle-map.json"),cyclic);
        File.WriteAllText(Path.Combine(evidence,"native-qa-receipt.txt"),
            "NATIVE_TEMPLATE_IMPACT_QA=PASS\nEditor="+Application.unityVersion+
            "\nValidEdges="+good.edgesValidated+
            "\nPossibleCycles="+cyclic.possibleCycles+
            "\nSOURCE_UXML_BYTES_UNCHANGED=PASS\n");
    }
}
#endif
