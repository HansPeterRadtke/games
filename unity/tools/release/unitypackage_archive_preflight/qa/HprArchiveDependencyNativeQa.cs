#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Globalization;
using HPR.ArchivePreflight;
using UnityEditor;
using UnityEngine;

// Future licensed native acceptance, with actual exports and an independent
// disposable buyer. It is not executed by the source compatibility build.
public static class HprArchiveDependencyNativeQa
{
    const string Folder = "Assets/HprNativeArchiveDependencyFixture";
    const string Target = Folder + "/Target.txt";
    const string Holder = Folder + "/Holder.asset";
    const string Script = "Assets/HprArchiveDependencyFixture.cs";
    const string PrivateBase = "/data/var/marketplace-account-setup/unity-20261121-wave52/native-";

    [Serializable]
    sealed class Pins
    {
        public string unityVersion, targetGuid, scriptGuid, holderGuid, fileID, holderHash, targetHash, fullHash, omittedHash;
    }

    static void Check(bool condition, string what)
    {
        if (!condition) throw new InvalidOperationException("HPR_ARCHIVE_DEP_NATIVE_FAIL " + what);
    }

    static string Hash(string path)
    {
        using (var h = SHA256.Create())
        using (var f = File.OpenRead(path))
            return BitConverter.ToString(h.ComputeHash(f)).Replace("-", "").ToLowerInvariant();
    }

    static void WriteNew(string path, string value)
    {
        using (var f = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        using (var w = new StreamWriter(f, new UTF8Encoding(false))) w.Write(value);
    }

    static string Project(bool author)
    {
        string project = Path.GetFullPath(Directory.GetParent(Application.dataPath).FullName);
        Check(Application.isBatchMode &&
            Path.GetFileName(project) == (author ? "author-project" : "fresh-independent-buyer-project") &&
            Directory.GetParent(project).FullName.StartsWith(PrivateBase, StringComparison.Ordinal) &&
            AssetDatabase.IsValidFolder("Assets/HPRArchivePreflight"),
            "fresh_private_author_or_buyer_scope");
        return project;
    }

    static string Evidence(string project)
    {
        string evidence = Path.Combine(Directory.GetParent(project).FullName, "native-dependency-fixture");
        Check(Environment.GetEnvironmentVariable("HPR_ARCHIVE_DEP_NATIVE_EVIDENCE") == evidence,
            "exact_private_evidence_scope");
        return evidence;
    }

    static Pins ReadPins(string evidence)
    {
        var p = JsonUtility.FromJson<Pins>(File.ReadAllText(Path.Combine(evidence,"pins.json")));
        Check(p != null && p.unityVersion == Application.unityVersion &&
            !string.IsNullOrEmpty(p.targetGuid) && !string.IsNullOrEmpty(p.scriptGuid) &&
            !string.IsNullOrEmpty(p.holderGuid) && !string.IsNullOrEmpty(p.fileID) &&
            p.fullHash == Hash(Path.Combine(evidence,"full.unitypackage")) &&
            p.omittedHash == Hash(Path.Combine(evidence,"omitted.unitypackage")),
            "pinned_native_archive_inputs");
        return p;
    }

    public static void PrepareAuthor()
    {
        string project = Project(true), evidence = Evidence(project);
        Check(!Directory.Exists(evidence) && !File.Exists(evidence) &&
            !Directory.Exists(Path.Combine(project,Folder)) && !File.Exists(Path.Combine(project,Folder)) &&
            !File.Exists(Path.Combine(project,Folder+".meta")) && File.Exists(Path.Combine(project,Script)),
            "new_fixture_and_evidence_only");
        Check(!string.IsNullOrEmpty(AssetDatabase.CreateFolder("Assets","HprNativeArchiveDependencyFixture")),
            "native_fixture_folder_created");
        WriteNew(Path.Combine(project,Target),"Original private dependency acceptance target.\n");
        AssetDatabase.ImportAsset(Target,ImportAssetOptions.ForceSynchronousImport);
        var target = AssetDatabase.LoadAssetAtPath<TextAsset>(Target);
        string guid; long id;
        Check(target != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(target,out guid,out id) &&
            id != 0 && guid == AssetDatabase.AssetPathToGUID(Target),"native_target_identity");
        // Definite assignment separately established after the guard above.
        Check(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(target,out guid,out id),"read_target_identity");
        var holder = ScriptableObject.CreateInstance<HprArchiveDependencyFixture>();
        holder.target = target;
        var mode = EditorSettings.serializationMode;
        try
        {
            EditorSettings.serializationMode = SerializationMode.ForceText;
            AssetDatabase.CreateAsset(holder,Holder);
            EditorUtility.SetDirty(holder);
            AssetDatabase.SaveAssets();
        }
        finally { EditorSettings.serializationMode = mode; }
        Check(AssetDatabase.GetAssetPath(MonoScript.FromScriptableObject(holder))==Script,
            "private_runtime_fixture_script");
        var p = new Pins { unityVersion = Application.unityVersion, targetGuid = guid,
            fileID = id.ToString(CultureInfo.InvariantCulture), scriptGuid = AssetDatabase.AssetPathToGUID(Script),
            holderGuid = AssetDatabase.AssetPathToGUID(Holder), holderHash = Hash(Path.Combine(project,Holder)),
            targetHash = Hash(Path.Combine(project,Target)) };
        Check(!string.IsNullOrEmpty(p.holderGuid) && !string.IsNullOrEmpty(p.scriptGuid) &&
            p.holderGuid != p.targetGuid && p.holderGuid != p.scriptGuid && p.targetGuid != p.scriptGuid,
            "distinct_native_fixture_identities");
        Directory.CreateDirectory(evidence);
        string full = Path.Combine(evidence,"full.unitypackage");
        string omitted = Path.Combine(evidence,"omitted.unitypackage");
        Check(!File.Exists(full) && !File.Exists(omitted),"fresh_native_fixture_exports");
        // The private fixture deliberately exercises the classic local
        // export contract in both installed generations. Unity 6.6 marks
        // this existing API obsolete in favor of an organization-oriented
        // export API. No organization/signing or publisher effect is needed.
#pragma warning disable 0618
        AssetDatabase.ExportPackage(new[]{Holder,Script,Target},full,ExportPackageOptions.Default);
        AssetDatabase.ExportPackage(new[]{Holder,Script},omitted,ExportPackageOptions.Default);
#pragma warning restore 0618
        p.fullHash = Hash(full); p.omittedHash = Hash(omitted);
        Check(p.fullHash != p.omittedHash && p.holderHash == Hash(Path.Combine(project,Holder)) &&
            p.targetHash == Hash(Path.Combine(project,Target)),"real_distinct_exports_source_unchanged");
        WriteNew(Path.Combine(evidence,"pins.json"),JsonUtility.ToJson(p,true));
        Debug.Log("HPR_ARCHIVE_DEP_NATIVE_AUTHOR_PREPARED");
    }

    static void CheckSavedHolder(string project, Pins p)
    {
        Check(AssetDatabase.AssetPathToGUID(Holder) == p.holderGuid &&
            AssetDatabase.AssetPathToGUID(Script) == p.scriptGuid &&
            Hash(Path.Combine(project,Holder)) == p.holderHash,"holder_and_script_identity_and_saved_bytes");
    }

    static void CheckResolvedTarget(Pins p, HprArchiveDependencyFixture holder)
    {
        Check(holder != null && holder.target != null,"loaded_holder_resolves_native_target");
        string guid; long id;
        Check(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(holder.target,out guid,out id) &&
            guid == p.targetGuid && id.ToString(CultureInfo.InvariantCulture) == p.fileID &&
            AssetDatabase.GetAssetPath(holder.target) == Target,"resolved_native_guid_and_fileID");
    }

    static void CheckReports(string project, string evidence, Pins p, string prefix)
    {
        var full = HprUnitypackageArchiveReader.Inspect(Path.Combine(evidence,"full.unitypackage"),null,true);
        var omitted = HprUnitypackageArchiveReader.Inspect(Path.Combine(evidence,"omitted.unitypackage"),null,true);
        Check(full.status == "READABLE_STRICT_ARCHIVE" && omitted.status == "READABLE_STRICT_ARCHIVE" &&
            full.assets.Any(a=>a.guid==p.targetGuid && a.assetPath==Target && a.sourceHash==p.targetHash) &&
            !omitted.assets.Any(a=>a.guid==p.targetGuid || a.assetPath==Target),
            "genuine_native_archive_membership");
        Check(new[]{full,omitted}.All(r=>r.assets.Any(a=>a.guid==p.holderGuid &&
            a.assetPath==Holder && a.sourceHash==p.holderHash) &&
            r.assets.Any(a=>a.guid==p.scriptGuid && a.assetPath==Script)),"both_native_exports_preserve_exact_holder_and_script");
        var complete = HprArchiveSerializedDependencies.Analyze(full);
        var missing = HprArchiveSerializedDependencies.Analyze(omitted,full);
        Check(!complete.incomplete && complete.scannedPayloads==1 && complete.externalCandidates==0 &&
            complete.coverage.Single().candidates.Any(c=>c.guid==p.targetGuid && c.fileID==p.fileID),
            "native_complete_export_reference_candidates");
        Check(!missing.incomplete && missing.scannedPayloads==1 && missing.externalCandidates==1 &&
            missing.baselineOnlyCandidates==1 && missing.findings.Single().kind=="GUID_ONLY_IN_BASELINE_ARCHIVE" &&
            missing.findings.Single().targetGuid==p.targetGuid && missing.findings.Single().fileID==p.fileID &&
            missing.findings.Single().sourcePath==Holder && missing.findings.Single().baselinePath==Target,
            "native_omitted_export_reference_identified");
        var saved = HprArchiveSavedReferenceImpact.Analyze(full,omitted,project,new[]{Holder});
        Check(!saved.incomplete && saved.scannedFiles==1 && saved.affectedCandidates==1 &&
            saved.findings.Single().kind=="OLD_GUID_NOT_IN_PROPOSED_ARCHIVE" &&
            saved.findings.Single().oldGuid==p.targetGuid && saved.findings.Single().fileID==p.fileID &&
            saved.files.Single().sha256==p.holderHash,"saved_reference_impact_of_actual_native_exports");
        HprArchiveSavedReferenceImpact.ExportNew(JsonUtility.ToJson(complete,true),
            Path.Combine(evidence,prefix+"-complete-review.json"),project);
        HprArchiveSavedReferenceImpact.ExportNew(JsonUtility.ToJson(missing,true),
            Path.Combine(evidence,prefix+"-omitted-review.json"),project);
        HprArchiveSavedReferenceImpact.ExportNew(JsonUtility.ToJson(saved,true),
            Path.Combine(evidence,prefix+"-saved-reference-review.json"),project);
        CheckSavedHolder(project,p);
        ReadPins(evidence);
    }

    public static void PreviewAuthor()
    {
        string project=Project(true), evidence=Evidence(project);
        var p=ReadPins(evidence);
        CheckSavedHolder(project,p);
        CheckResolvedTarget(p,AssetDatabase.LoadAssetAtPath<HprArchiveDependencyFixture>(Holder));
        CheckReports(project,evidence,p,"author");
        WriteNew(Path.Combine(evidence,"author-preview-pass.txt"),"author_native_archive_and_saved_reference_review=PASS\n");
        Debug.Log("HPR_ARCHIVE_DEP_NATIVE_AUTHOR_PREVIEW_PASS");
    }

    public static void AuditBuyerOmitted()
    {
        string project=Project(false), evidence=Evidence(project);
        var p=ReadPins(evidence);
        CheckSavedHolder(project,p);
        var holder=AssetDatabase.LoadAssetAtPath<HprArchiveDependencyFixture>(Holder);
        Check(holder!=null && holder.target==null && !File.Exists(Path.Combine(project,Target)) &&
            string.IsNullOrEmpty(AssetDatabase.GUIDToAssetPath(p.targetGuid)),
            "independent_buyer_import_of_omitted_archive_has_missing_target");
        CheckReports(project,evidence,p,"buyer");
        WriteNew(Path.Combine(evidence,"buyer-omitted-pass.txt"),"independent_buyer_omitted_archive_reference_missing=PASS\n");
        Debug.Log("HPR_ARCHIVE_DEP_NATIVE_BUYER_OMITTED_PASS");
    }

    public static void AuditBuyerRestored()
    {
        string project=Project(false), evidence=Evidence(project);
        var p=ReadPins(evidence);
        Check(File.Exists(Path.Combine(evidence,"buyer-omitted-pass.txt")),"previous_omitted_buyer_stage_verified");
        CheckSavedHolder(project,p);
        CheckResolvedTarget(p,AssetDatabase.LoadAssetAtPath<HprArchiveDependencyFixture>(Holder));
        Check(Hash(Path.Combine(project,Target))==p.targetHash,"actual_imported_target_bytes_match");
        WriteNew(Path.Combine(evidence,"buyer-restored-pass.txt"),"independent_buyer_complete_archive_reference_resolves=PASS\n");
        Debug.Log("HPR_ARCHIVE_DEP_NATIVE_BUYER_RESTORED_PASS");
    }
}
#endif
