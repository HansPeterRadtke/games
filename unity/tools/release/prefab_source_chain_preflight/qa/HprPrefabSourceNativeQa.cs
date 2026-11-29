// PRIVATE UNEXECUTED native Unity author QA, not vendor source or a buyer file.
// Operate ONLY in a newly admitted disposable Unity Editor test project.
#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using HPR.PrefabSourceChain;
using UnityEditor;
using UnityEngine;

public static class HprPrefabSourceNativeQa
{
    const string Folder="Assets/HPR_PREFAB_SOURCE_QA_PRIVATE";
    const string Base="Assets/HPR_PREFAB_SOURCE_QA_PRIVATE/Base.prefab";
    const string Nested="Assets/HPR_PREFAB_SOURCE_QA_PRIVATE/Nested.prefab";
    const string Variant="Assets/HPR_PREFAB_SOURCE_QA_PRIVATE/Variant.prefab";

    static void Need(bool valid,string why)
    { if(!valid) throw new InvalidOperationException("HPR_SOURCE_CHAIN_NATIVE_QA: "+why); }
    static string Hash(string path)
    {
        using(var input=File.OpenRead(path))
        using(var digest=SHA256.Create())
            return BitConverter.ToString(digest.ComputeHash(input)).Replace("-","");
    }
    public static void Run()
    {
        string evidence=Environment.GetEnvironmentVariable("HPR_PREFAB_SOURCE_QA_OUT");
        Need(Application.isBatchMode && !string.IsNullOrWhiteSpace(evidence) &&
            Path.IsPathRooted(evidence) &&
            evidence.StartsWith("/data/var/marketplace-account-setup/unity-producer-current/",StringComparison.Ordinal) &&
            !Directory.Exists(evidence) && !File.Exists(evidence),
            "Expected a new private evidence folder outside the disposable project");
        Need(!Directory.Exists(Folder) && !AssetDatabase.IsValidFolder(Folder),
            "Refusing to modify an existing asset or QA fixture folder");
        Directory.CreateDirectory(Folder);
        var original=new GameObject("Original base prefab");
        try
        {
            Need(PrefabUtility.SaveAsPrefabAsset(original,Base)!=null,
                "Could not save original base source prefab");
        }
        finally {UnityEngine.Object.DestroyImmediate(original);}
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        var baseAsset=AssetDatabase.LoadAssetAtPath<GameObject>(Base);
        Need(baseAsset!=null,"Original prefab did not import");
        var variant=PrefabUtility.InstantiatePrefab(baseAsset) as GameObject;
        Need(variant!=null,"Variant author fixture could not instantiate source");
        try
        {
            variant.name="Private variant source test";
            PrefabUtility.RecordPrefabInstancePropertyModifications(variant);
            Need(PrefabUtility.SaveAsPrefabAsset(variant,Variant)!=null,
                "Could not create serialized prefab variant test");
        }
        finally {UnityEngine.Object.DestroyImmediate(variant);}
        var wrapper=new GameObject("Nested prefab wrapper");
        try
        {
            var inner=PrefabUtility.InstantiatePrefab(baseAsset) as GameObject;
            Need(inner!=null,"Nested source prefab could not instantiate");
            inner.transform.SetParent(wrapper.transform,false);
            Need(PrefabUtility.SaveAsPrefabAsset(wrapper,Nested)!=null,
                "Could not create original nested prefab test");
        }
        finally {UnityEngine.Object.DestroyImmediate(wrapper);}
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        Need(File.Exists(Base) && File.Exists(Nested) && File.Exists(Variant),
            "An original saved prefab is missing");
        string baseBefore=Hash(Base),nestedBefore=Hash(Nested),variantBefore=Hash(Variant);
        var result=PrefabSourceScanner.Scan(Application.dataPath,
            guid=>AssetDatabase.GUIDToAssetPath(guid),null,Application.unityVersion);
        Need(!result.incomplete && result.edgesValidated>=2 &&
            result.nestedInstancesObserved>=1 && result.variantsObserved>=1,
            "Real author prefab YAML source variants/nesting were not verified");
        Need(result.nodes.Any(n=>n.prefab==Base && n.directDependents>=2),
            "Source importer dependency map did not identify both original children");
        Need(baseBefore==Hash(Base) && nestedBefore==Hash(Nested) &&
            variantBefore==Hash(Variant),
            "Read-only source scan changed original prefab bytes");
        Directory.CreateDirectory(evidence);
        PrefabSourceChainWindow.ExportFreshJson(
            Path.Combine(evidence,"native-author-source-chain.json"),result);
        File.WriteAllText(Path.Combine(evidence,"native-qa-receipt.txt"),
            "NATIVE_PREFAB_SOURCE_CHAIN_QA=PASS\nUnity="+Application.unityVersion+
            "\nEdges="+result.edgesValidated+
            "\nVariants="+result.variantsObserved+
            "\nNested="+result.nestedInstancesObserved+
            "\nORIGINAL_PREFAB_SOURCE_SHA_UNCHANGED=PASS\n");
    }
}
#endif
