// Private executable QA of real archive reader and selected saved-text core.
// Headless core is identical to vendor source; real Editor API compilation is separate.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using HPR.ArchivePreflight;
internal static class SavedReferenceContracts
{
    const string A = "11111111111111111111111111111111";
    const string B = "22222222222222222222222222222222";
    const string C = "33333333333333333333333333333333";
    const string NativeGuid = "d001c525d65eab60420bfe1257bd82db";
    const string Header = "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n--- !u!114 &11400000\nMonoBehaviour:\n";
    static int checks;
    static void Check(bool value, string label)
    {
        if (!value) throw new Exception("FAIL: " + label);
        checks++; Console.WriteLine("PASS " + label);
    }
    static string Json(object value) => JsonSerializer.Serialize(value, new JsonSerializerOptions { IncludeFields = true, WriteIndented = true });
    static HprArchivedAsset Asset(string guid, string path, char source = 'a', char importer = 'b', bool folder = false)
        => new HprArchivedAsset { guid = guid, assetPath = path, sourceHash = folder ? "" : new string(source, 64),
            importerHash = new string(importer, 64), sourceBytes = folder ? 0 : 1, isFolder = folder };
    static HprArchiveInspection Inventory(params HprArchivedAsset[] assets)
        => new HprArchiveInspection { status = "READABLE_STRICT_ARCHIVE", assets = assets, pathsChecked = assets.Length, archiveFilename = "fixture" };
    static string Map(string guid, string id = "4900000")
        => "  referenced: {fileID: " + id + ", guid: " + guid + ", type: 3}\n";
    static HprSavedReferenceImpactReport Analyze(HprArchiveInspection old, HprArchiveInspection proposed,
        string project, params string[] paths) => HprArchiveSavedReferenceImpact.Analyze(old, proposed, project, paths);
    static void Main(string[] args)
    {
        if (args.Length != 3) throw new ArgumentException("scratch repo preserved native fixture root required");
        string scratch = args[0], repo = args[1], fixture = args[2];
        string project = Path.Combine(scratch, "fixture-project");
        Directory.CreateDirectory(Path.Combine(project, "Assets"));
        const string relative = "Assets/Reference.asset";
        string saved = Path.Combine(project, relative);
        void Write(string text) => File.WriteAllText(saved, Header + text, new UTF8Encoding(false));
        var old = Inventory(Asset(A, "Assets/Pack/A.txt"), Asset(B, "Assets/Pack/B.txt"));
        var changed = Inventory(Asset(A, "Assets/Pack/Moved.txt", 'c', 'd'), Asset(C, "Assets/Pack/B.txt"));
        Write(Map(A, "9223372036854775807") + Map(B, "-4900000"));
        var r = Analyze(old, changed, project, relative);
        Check(!r.incomplete && r.affectedCandidates == 2 && r.oldGuidCandidates == 2 &&
            r.scannedFiles == 1, "two distinct affected saved candidates");
        var moved = r.findings.Single(x => x.oldGuid == A);
        Check(moved.kind == "GUID_RETAINED_PATH_MOVED" && moved.pathChanged && moved.sourceChanged &&
            moved.importerChanged && moved.fileID == "9223372036854775807", "move and simultaneous source/import changes and 64-bit local ID");
        var replaced = r.findings.Single(x => x.oldGuid == B);
        Check(replaced.kind == "OLD_GUID_MISSING_PATH_REUSED" && replaced.oldPathOccupantGuid == C &&
            replaced.updatedGuid == "" && replaced.fileID == "-4900000", "missing GUID and path reuse distinguished");
        var diff = HprUnitypackageArchiveReader.Compare(old, changed);
        Check(!diff.incomplete && diff.movedPaths == 1 && diff.sourceChanges == 1 &&
            diff.importerChanges == 1 && diff.replacedGuids == 1, "upgrade comparison counts all simultaneous changes");
        var same = Analyze(old, old, project, relative);
        Check(!same.incomplete && same.stableCandidates == 2 && same.affectedCandidates == 0 &&
            same.status == "NO_AFFECTED_CANDIDATES_IN_CHECKED_TEXT", "same identities limited result");
        Check(same.oldInventoryFingerprint == r.oldInventoryFingerprint &&
            same.oldInventoryFingerprint != r.updatedInventoryFingerprint, "stable inventory provenance");

        var swapped = Inventory(Asset(A, "Assets/Pack/B.txt"), Asset(B, "Assets/Pack/A.txt"));
        r = Analyze(old, swapped, project, relative);
        Check(!r.incomplete && r.findings.All(x => x.kind == "OLD_PATH_REUSED_GUID_RETAINED" &&
            x.updatedGuid == x.oldGuid && x.pathChanged), "path swap retains both old GUIDs");
        diff = HprUnitypackageArchiveReader.Compare(old, swapped);
        Check(diff.movedPaths == 2 && diff.replacedGuids == 2, "path swap reports move and occupancy independently");
        var removed = Inventory(Asset(A, "Assets/Pack/A.txt"));
        r = Analyze(old, removed, project, relative);
        Check(r.findings.Single().kind == "OLD_GUID_NOT_IN_PROPOSED_ARCHIVE" &&
            r.findings.Single().guidance.Contains("not established"), "omission does not assert actual import deletion");
        var caseOnly = Inventory(Asset(A, "Assets/Pack/a.TXT"), Asset(B, "Assets/Pack/B.txt"));
        diff = HprUnitypackageArchiveReader.Compare(old, caseOnly);
        Check(diff.movedPaths == 1 && diff.replacedGuids == 0, "case-only retained GUID move");
        var kindChanged = Inventory(Asset(A, "Assets/Pack/A.txt", folder: true), Asset(B, "Assets/Pack/B.txt"));
        r = Analyze(old, kindChanged, project, relative);
        Check(r.findings.Single().kind == "ASSET_KIND_CHANGED" && r.findings.Single().assetKindChanged, "file folder identity change");
        var duplicate = Inventory(Asset(A, "Assets/Pack/A.txt"), Asset(A, "Assets/Pack/other.txt"));
        Check(HprUnitypackageArchiveReader.Compare(old, duplicate).incomplete &&
            Analyze(old, duplicate, project, relative).incomplete, "duplicate GUID snapshot rejected");
        duplicate = Inventory(Asset(A, "Assets/Pack/A.txt"), Asset(B, "Assets/pack/a.TXT"));
        Check(Analyze(old, duplicate, project, relative).incomplete, "case duplicate snapshot rejected");
        var invalid = Asset(A, "Assets/Pack/A.txt");
        invalid.sourceHash = new string('z',64);
        Check(Analyze(old, Inventory(invalid), project, relative).incomplete, "invalid snapshot hash refused");

        Write("  content: |\n    " + Map(A).TrimStart() + "  content2: \"" + B + "\"\n");
        r = Analyze(old, changed, project, relative);
        Check(r.incomplete && r.oldGuidCandidates == 0 && r.unclassifiedMentions == 2 &&
            r.findings.All(x => x.kind == "UNCLASSIFIED_OLD_GUID_MENTION"), "block scalar and quoted mention are not certified references");
        Write("  reference: {fileID: 4900000,\n    guid: " + A + ", type: 3}\n" + Map(B, "0"));
        r = Analyze(old, changed, project, relative);
        Check(r.incomplete && r.unclassifiedMentions == 2 && r.oldGuidCandidates == 0, "multiline and null object forms not guessed");
        Write(Map(C));
        r = Analyze(old, changed, project, relative);
        Check(!r.incomplete && r.oldGuidCandidates == 0 && r.findings.Length == 0, "unrelated identity ignored");
        File.WriteAllText(saved, "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n--- bad document\n" + Map(A));
        Check(Analyze(old, changed, project, relative).incomplete, "invalid document boundary refused");
        Write(Map(A));
        Check(Analyze(old, changed, project, relative, relative.ToUpperInvariant()).incomplete,
            "duplicate/case-conflicting selection refused");
        Check(Analyze(old, changed, project, "Assets/../Reference.asset").incomplete &&
            Analyze(old, changed, project, "Assets").incomplete &&
            Analyze(old, changed, project, "Assets/Reference.asset.meta").incomplete, "unsupported selections refused");
        Check(Analyze(old, changed, project, "Assets/Missing.asset").incomplete, "missing file not a clear result");
        File.WriteAllBytes(Path.Combine(project,"Assets/Binary.asset"),new byte[]{0xff,0x01,0x00});
        Check(Analyze(old, changed, project, "Assets/Binary.asset").incomplete, "binary/invalid UTF8 rejected");
        File.WriteAllText(Path.Combine(project,"Assets/NotUnity.asset"),"ordinary text");
        Check(Analyze(old, changed, project, "Assets/NotUnity.asset").incomplete, "missing Unity header rejected");
        File.CreateSymbolicLink(Path.Combine(project,"Assets/Linked.asset"), saved);
        Check(Analyze(old, changed, project, "Assets/Linked.asset").incomplete, "linked file refused");
        Directory.CreateSymbolicLink(Path.Combine(project,"Assets/LinkedFolder"), Path.Combine(project,"Assets"));
        Check(Analyze(old, changed, project, "Assets/LinkedFolder/Reference.asset").incomplete, "linked parent refused");
        File.WriteAllBytes(Path.Combine(project,"Assets/Huge.asset"),new byte[4*1024*1024+1]);
        Check(Analyze(old, changed, project, "Assets/Huge.asset").incomplete, "oversized source refused");
        Check(HprArchiveSavedReferenceImpact.Analyze(old,changed,project,new[]{relative},()=>true).incomplete, "cancel is not a pass");
        Write(string.Concat(Enumerable.Repeat(Map(A), 1100)));
        r = Analyze(old, changed, project, relative);
        Check(r.incomplete && r.findings.Length == 1000 && r.scannedFiles == 0, "finding limit retains partial evidence");
        Write(Map(A) + Map(B));
        byte[] before = File.ReadAllBytes(saved);
        r = Analyze(old, changed, project, relative);
        Check(before.SequenceEqual(File.ReadAllBytes(saved)) && r.files[0].sha256.Length == 64, "read-only bytes and saved-source digest");
        string export = Path.Combine(scratch, "new-report.json");
        HprArchiveSavedReferenceImpact.ExportNew(Json(r),export,project);
        Check(File.Exists(export) && File.ReadAllText(export).Contains("OLD_GUID_MISSING_PATH_REUSED"), "create-only report export");
        bool refused=false;
        try { HprArchiveSavedReferenceImpact.ExportNew("{}",export,project); } catch(IOException) { refused=true; }
        Check(refused && File.ReadAllText(export).Contains("OLD_GUID_MISSING_PATH_REUSED"),"existing report preserved");
        refused=false;
        try { HprArchiveSavedReferenceImpact.ExportNew("{}",Path.Combine(project,"new.json"),project); } catch(IOException){refused=true;}
        Check(refused && !File.Exists(Path.Combine(project,"new.json")), "project write refused");
        string linkRoot = Path.Combine(scratch, "linked-export");
        Directory.CreateSymbolicLink(linkRoot,project);
        refused=false;
        try { HprArchiveSavedReferenceImpact.ExportNew("{}",Path.Combine(linkRoot,"new.json"),project); } catch(IOException){refused=true;}
        Check(refused && !File.Exists(Path.Combine(project,"new.json")), "linked export parent refused");

        string sample = Path.Combine(repo, "unity/tools/release/unitypackage_archive_preflight/Assets/HPRArchivePreflight/Samples");
        var nativeOld = HprUnitypackageArchiveReader.Inspect(Path.Combine(sample,"HprExample-baseline.unitypackage"));
        var nativeChanged = HprUnitypackageArchiveReader.Inspect(Path.Combine(sample,"HprExample-changed_guid.unitypackage"));
        var nativeAdded = HprUnitypackageArchiveReader.Inspect(Path.Combine(sample,"HprExample-additions_only.unitypackage"));
        var nativeMoved = HprUnitypackageArchiveReader.Inspect(Path.Combine(fixture,"real-moved-guid-fixture/moved-path-same-guid.unitypackage"));
        var nativeCase = HprUnitypackageArchiveReader.Inspect(Path.Combine(fixture,"real-case-only-path-fixture/case-only-path-distinct-guid.unitypackage"));
        string linkedArchive = Path.Combine(scratch,"linked.unitypackage");
        File.CreateSymbolicLink(linkedArchive,Path.Combine(sample,"HprExample-baseline.unitypackage"));
        Check(HprUnitypackageArchiveReader.Inspect(linkedArchive).status=="INCOMPLETE", "linked archive refused");
        Check(new[]{nativeOld,nativeChanged,nativeAdded,nativeMoved,nativeCase}.All(x=>x.status=="READABLE_STRICT_ARCHIVE"),
            "five actual historical Unity-exported archives parsed");
        var realReports = new List<object>();
        foreach (string version in new[]{"2022-3-22f1","6000-6-8f1"})
        {
            string root = Path.Combine(fixture,"serialized-reference-case-only-"+version,"disposable-buyer-project");
            const string actual = "Assets/BuyerOwned/ExistingReference.asset";
            byte[] original = File.ReadAllBytes(Path.Combine(root,actual));
            var changedR = Analyze(nativeOld,nativeChanged,root,actual);
            var caseR = Analyze(nativeOld,nativeCase,root,actual);
            var moveR = Analyze(nativeOld,nativeMoved,root,actual);
            var addR = Analyze(nativeOld,nativeAdded,root,actual);
            // The included changed-GUID example actually changes README.md,
            // not Example.txt. The real saved buyer references Example.txt.
            // This is a valuable negative control, not a failing buyer asset.
            Check(!changedR.incomplete && changedR.stableCandidates==1 && changedR.affectedCandidates==0 &&
                HprUnitypackageArchiveReader.Compare(nativeOld,nativeChanged).replacedGuids==1,
                version+" unrelated real README GUID replacement leaves selected reference unaffected");
            Check(!caseR.incomplete && caseR.affectedCandidates==1 && caseR.findings.Single().oldGuid==NativeGuid &&
                caseR.findings.Single().fileID=="4900000" && caseR.findings.Single().kind=="OLD_GUID_MISSING_PATH_REUSED" &&
                caseR.findings.Single().oldPathOccupantGuid=="fd1ed8a371cc08957fc545b06e35db31",
                version+" actual saved reference and real case-only competing archive");
            Check(!moveR.incomplete && moveR.findings.Single().kind=="GUID_RETAINED_PATH_MOVED" &&
                moveR.findings.Single().updatedArchivePath.EndsWith("ExampleMoved.txt",StringComparison.Ordinal) &&
                !moveR.findings.Single().sourceChanged && !moveR.findings.Single().importerChanged,
                version+" actual saved reference and real retained-GUID move");
            Check(!addR.incomplete && addR.stableCandidates==1 && addR.affectedCandidates==0,
                version+" actual saved reference stable under additions-only example");
            Check(original.SequenceEqual(File.ReadAllBytes(Path.Combine(root,actual))),version+" original actual saved asset bytes unchanged");
            realReports.Add(new { version, changedR, caseR, moveR, addR });
        }
        HprArchiveSavedReferenceImpact.ExportNew(Json(realReports),Path.Combine(scratch,"actual-saved-reference-reports.json"),project);
        Console.WriteLine("HPR_SAVED_REFERENCE_CONTRACTS_PASS checks="+checks+" native_editor_executed=false");
    }
}
