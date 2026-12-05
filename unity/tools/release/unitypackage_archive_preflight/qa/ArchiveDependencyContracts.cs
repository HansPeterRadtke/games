using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using HPR.ArchivePreflight;

internal static class ArchiveDependencyContracts
{
    const string A = "11111111111111111111111111111111";
    const string B = "22222222222222222222222222222222";
    const string OMIT = "baa2b6a9f87513f868de71aecc7137ac";
    const string Header = "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n--- !u!114 &11400000\nMonoBehaviour:\n";
    static int checks;
    static void Check(bool value,string label)
    { if (!value) throw new Exception("FAIL: "+label); checks++; Console.WriteLine("PASS "+label); }
    static string Map(string guid, string id="1") => "  ref: {fileID: "+id+", guid: "+guid+", type: 3}\n";
    static HprArchiveInspection Read(string dir,string name,bool payloads=true) =>
        HprUnitypackageArchiveReader.Inspect(Path.Combine(dir,name+".unitypackage"),null,payloads);
    static HprArchivePayloadCoverage Payload(string text,int limit=100) =>
        HprArchiveSerializedDependencies.Read(Encoding.UTF8.GetBytes(Header+text),limit);
    static string Json(object value) => JsonSerializer.Serialize(value,new JsonSerializerOptions{IncludeFields=true,WriteIndented=true});
    static void Main(string[] args)
    {
        if(args.Length!=3)throw new ArgumentException("actual native archive, private synthetic fixture directory, new output required");
        string native=args[0], dir=args[1], output=args[2];
        var ordinary=HprUnitypackageArchiveReader.Inspect(native);
        Check(ordinary.status=="READABLE_STRICT_ARCHIVE" && ordinary.pathsChecked==161 &&
              !ordinary.serializedScanRequested && ordinary.serializedPayloads.Length==0,"old inventory behavior unchanged");
        Check(HprArchiveSerializedDependencies.Analyze(ordinary).incomplete,"non-opt-in snapshot cannot certify dependency scan");
        var actual=HprUnitypackageArchiveReader.Inspect(native,null,true);
        var report=HprArchiveSerializedDependencies.Analyze(actual);
        Check(actual.status=="READABLE_STRICT_ARCHIVE" && actual.pathsChecked==161,"actual historical Unity-exported gameplay archive");
        Console.WriteLine("ACTUAL_COUNTS "+report.status+" supported="+report.supportedPayloads+" scanned="+report.scannedPayloads+" included="+report.includedCandidates+" builtin="+report.builtinCandidates+" external="+report.externalCandidates+" unclassified="+report.unclassifiedMentions);
        Check(!report.incomplete && report.supportedPayloads==22 && report.scannedPayloads==22,"all 22 actual supported saved payloads covered");
        Check(report.includedCandidates==85 && report.builtinCandidates==68 && report.externalCandidates==0 &&
              report.unclassifiedMentions==0,"independent native archive oracle agrees on 153 candidates");
        Check(report.status=="NO_EXTERNAL_GUID_CANDIDATES_IN_CHECKED_TEXT" && report.unsupportedPayloads>0,
              "limited result explicitly excludes unsupported formats");
        Check(report.coverage.Any(x=>x.assetPath.EndsWith("GameplaySuiteShowcase.unity") && x.candidates.Length==129),
              "actual 129 scene candidates retained");
        var omitted=Read(dir,"omitted-grid-synthetic");
        var delta=HprArchiveSerializedDependencies.Analyze(omitted,actual);
        Check(!delta.incomplete && omitted.pathsChecked==160 && delta.scannedPayloads==21,"synthetic omit of one actual material");
        Check(delta.externalCandidates==14 && delta.baselineOnlyCandidates==14 &&
              delta.includedCandidates==71 && delta.builtinCandidates==67,"14 references to omitted material distinguished from built-ins");
        Check(delta.findings.All(f=>f.targetGuid==OMIT && f.kind=="GUID_ONLY_IN_BASELINE_ARCHIVE" &&
              f.baselinePath=="Assets/HPRGameplaySuite/Samples/ArenaGrid.mat" &&
              f.sourcePath.EndsWith("GameplaySuiteShowcase.unity") && f.line>0 && f.fileID=="2100000"),
              "exact source line and baseline target identified");
        Check(HprArchiveSerializedDependencies.Analyze(omitted).findings.All(f=>f.kind=="GUID_NOT_IN_PROPOSED_ARCHIVE" &&
              f.baselinePath==""),"without baseline external remains unresolved, not claimed missing");
        Check(HprArchiveSerializedDependencies.Analyze(actual,Read(dir,"ancestor-conflict")).incomplete,"invalid optional baseline fails closed");
        foreach(string name in new[]{"ancestor-conflict","implicit-case-conflict","explicit-case-conflict"})
            Check(Read(dir,name).status=="INCOMPLETE",name+" rejected as inconsistent hierarchy");
        var implicitGood=Read(dir,"valid-implicit");
        Check(implicitGood.status=="READABLE_STRICT_ARCHIVE","ordinary omitted directory entry accepted");
        Check(HprArchiveSerializedDependencies.Analyze(implicitGood).incomplete,"no supported saved payloads is not clean");
        var c=HprArchiveCoexistence.Compare(Read(dir,"single-file"),implicitGood);
        Check(!c.incomplete && c.hierarchyCollisions==1 &&
              c.findings.Any(f=>f.kind=="FILE_DIRECTORY_HIERARCHY_COLLISION") &&
              c.status=="REVIEW_INDEPENDENT_PACKAGE_COLLISIONS","independent file/ancestor collision");
        Check(HprArchiveCoexistence.Compare(implicitGood,Read(dir,"single-file")).hierarchyCollisions==1,
              "reverse independent hierarchy collision");
        c=HprArchiveCoexistence.Compare(implicitGood,Read(dir,"case-other"));
        Check(c.hierarchyCollisions==1 && c.findings.Any(f=>f.kind=="CASE_FOLDED_FOLDER_SPELLING_CONFLICT"),
              "implicit case-folded folder collision across archives");
        var one=HprArchiveSerializedDependencies.Analyze(Read(dir,"payload-first"));
        Check(!one.incomplete && one.includedCandidates==1 && one.coverage.Single().candidates.Single().fileID=="-9223372036854775808",
              "asset payload before pathname and signed 64-bit local identifier");
        foreach(string name in new[]{"oversized-text","binary-text-extension","unsupported-reference"})
            Check(HprArchiveSerializedDependencies.Analyze(Read(dir,name)).incomplete,name+" explicit incomplete coverage");
        var p=Payload("  content: |\n    "+Map(A).TrimStart()+"  ordinary: \""+B+"\"\n");
        Check(p.candidates.Length==0 && p.unclassifiedMentions==1 && p.status=="SCANNED_WITH_UNCLASSIFIED_MENTIONS",
              "block scalar reference-looking text is not certified");
        p=Payload(Map(A)+Map(B),1);
        Check(p.candidates.Length==1 && p.status=="PARTIAL_LIMIT","candidate cap does not pass");
        p=Payload(Map(A,"0"));
        Check(p.candidates.Length==0 && p.unclassifiedMentions==1,"null object with nonzero GUID remains unclassified");
        p=Payload("  ref: {fileID: 1,\n    guid: "+B+", type: 3}\n");
        Check(p.candidates.Length==0 && p.unclassifiedMentions==1,"multiline GUID remains unclassified");
        Check(HprUnitypackageArchiveReader.Inspect(native,()=>true,true).status=="INCOMPLETE","canceled archive scan cannot pass");
        var row=actual.serializedPayloads[0];
        string savedHash=row.sourceHash;row.sourceHash="bad";
        Check(HprArchiveSerializedDependencies.Analyze(actual).incomplete,"caller snapshot source identity mismatch rejected");
        row.sourceHash=savedHash;
        using(var stream=new FileStream(output,FileMode.CreateNew,FileAccess.Write,FileShare.None))
        using(var writer=new StreamWriter(stream,new UTF8Encoding(false)))
            writer.Write(Json(new { actual=report, omitted=delta }));
        Console.WriteLine("HPR_ARCHIVE_DEPENDENCY_CONTRACTS_PASS checks="+checks+" native_editor_executed=false");
    }
}
