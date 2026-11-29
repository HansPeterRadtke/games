// Original first-party synthetic C# / simulated Editor source tests.
// This deliberately does NOT run or import a Unity project.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using HPR.PrefabSourceChain;
using UnityEngine;
using UnityEditor;

public static class ContractTests
{
    static int checks;
    static readonly string A = new string('a',32);
    static readonly string B = new string('b',32);
    static readonly string C = new string('c',32);
    static readonly string D = new string('d',32);
    static readonly string E = new string('e',32);

    static void Expect(bool yes,string reason)
    {if(!yes) throw new InvalidOperationException("PREFAB_SOURCE_CONTRACT_FAILED: "+reason);checks++;}
    static string NewProject()
    {
        string path=Path.Combine("/data/tmp","hpr-prefab-chain-fixture-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(path,"Assets"));
        return path;
    }
    static string Put(string project,string relative,string text)
    {
        string file=Path.Combine(project,"Assets",relative);
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        File.WriteAllText(file,text,new UTF8Encoding(false));
        return file;
    }
    static string Meta(string project,string relative,string guid,string appendix="")
        =>Put(project,relative+".meta","fileFormatVersion: 2\nguid: "+guid+"\n"+appendix);
    static string Prefab(string sourceGuid,long parent=0,string handle="100100000",string type="3")
        =>"%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n"+
          "--- !u!1001 &567\nPrefabInstance:\n  m_ObjectHideFlags: 0\n  m_Modification:\n"+
          "    m_TransformParent: {fileID: "+parent+"}\n"+
          "  m_SourcePrefab: {fileID: "+handle+", guid: "+sourceGuid+", type: "+type+"}\n";
    static string Normal()
        =>"%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n"+
          "--- !u!1 &100\nGameObject:\n  m_Name: Original Base\n"+
          "  m_CorrespondingSourceObject: {fileID: 0}\n";
    static PrefabSourceReport Scan(string project,Func<string,string> external=null,
        Func<int,bool> cancel=null,string scope="Assets") =>
        PrefabSourceScanner.Scan(Path.Combine(project,"Assets"),external,cancel,
            "source-only",scope);
    static string Hash(string file)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)));
    static PrefabSourceNode Node(PrefabSourceReport r,string path)=>r.nodes.Single(n=>n.prefab==path);

    public static void Main(string[] args)
    {
        // Optional supplemental replay against genuine first-party original
        // Unity-prefab/FBX source samples, never synthetic source generated
        // for sale. No files are changed by this production scanner.
        if (args.Length == 2 && args[0] == "--first-party-assets")
        {
            string originalAssets = args[1];
            Expect(Directory.Exists(originalAssets) &&
                Path.GetFileName(originalAssets) == "Assets",
                "an existing first-party source Assets root is required");
            var actual = PrefabSourceScanner.Scan(originalAssets);
            Console.WriteLine("ORIGINAL_SOURCE_REPORT status=" + actual.status +
                " prefabFiles=" + actual.prefabFilesVisited +
                " sourceInstances=" + actual.sourceInstancesVisited +
                " importedSourceAssets=" + actual.importedSourceAssets +
                " edges=" + actual.edgesValidated + " reviews=" + actual.reviews);
            foreach (var warning in actual.findings)
                Console.WriteLine("ORIGINAL_SOURCE_REVIEW " + warning.kind +
                    " " + warning.prefab + " line " + warning.line);
            Expect(actual.prefabFilesVisited == 2 &&
                   actual.sourceInstancesVisited == 2 &&
                   actual.importedSourceAssets == 2,
                   "two original first-party FBX-derived prefab sources are recognized");
            Expect(actual.status == "REVIEW_REQUIRED" && !actual.incomplete,
                "imported FBX subasset handles require native importer inspection, not a false clean certificate");
            Expect(actual.findings.Count(f=>f.kind=="IMPORTED_SOURCE_ASSET_REVIEW" && f.line==191)==2,
                "actual first-party Unity FBX prefab diagnostics identify exact source line 191");
            Expect(!actual.findings.Any(f=>f.kind=="UNRESOLVED_SOURCE_GUID_REVIEW" ||
                f.kind=="SOURCE_READ_INCOMPLETE" ||
                f.kind=="DUPLICATE_META_GUID"),
                "authentic first-party source GUIDs resolve with no false broken links");
            Console.WriteLine("FIRST_PARTY_REAL_PREFAB_SOURCE_REPLAY_PASS");
            return;
        }
        var project=NewProject();
        try
        {
            string basePrefab=Put(project,"Base.prefab",Normal());
            Meta(project,"Base.prefab",A);
            string nested=Put(project,"Nested.prefab",Prefab(A,8633585163051765685L));
            Meta(project,"Nested.prefab",B);
            string before=Hash(nested);
            string originalBaseBefore=Hash(basePrefab);
            var good=Scan(project);
            Expect(good.status=="CLEAR_WITH_LIMITS" && good.sourceInstancesVisited==1,
                "valid nested prefab source chain is clear within limited scope");
            Expect(good.edgesValidated==1 && good.nestedInstancesObserved==1,
                "large 64-bit nested transform parent is valid");
            Put(project,"NegativeParent.prefab",Prefab(A,-333111222444999L));
            Meta(project,"NegativeParent.prefab",new string('1',32));
            var negativeParent=Scan(project);
            Expect(negativeParent.status=="CLEAR_WITH_LIMITS" &&
                negativeParent.nestedInstancesObserved==2 &&
                negativeParent.edgesValidated==2,
                "signed negative 64-bit nested parent is a valid Unity YAML fileID");
            File.Delete(Path.Combine(project,"Assets","NegativeParent.prefab"));
            File.Delete(Path.Combine(project,"Assets","NegativeParent.prefab.meta"));
            Expect(Node(good,"Assets/Base.prefab").directDependents==1,
                "base prefab has one directly depending prefab");
            Expect(Hash(nested)==before && Hash(basePrefab)==originalBaseBefore,
                "source checker leaves both original prefab byte sequences unchanged");
            Put(project,"Variant.prefab",Prefab(A,0));Meta(project,"Variant.prefab",C);
            var variant=Scan(project);
            Expect(variant.status=="CLEAR_WITH_LIMITS" && variant.variantsObserved==1 &&
                variant.nestedInstancesObserved==1 && variant.edgesValidated==2,
                "variant and nested source links counted independently");
            Expect(Node(variant,"Assets/Base.prefab").directDependents==2,
                "both import chains depend on original base");
            Put(project,"SecondVariant.prefab",Prefab(C,0));Meta(project,"SecondVariant.prefab",D);
            var transit=Scan(project);
            Expect(Node(transit,"Assets/Base.prefab").transitiveDependents==3 &&
                Node(transit,"Assets/Variant.prefab").directDependents==1,
                "grandchild variant contributes to full inverse import impact");
            // Native Unity prevents normal nested prefab cycles, but corrupted
            // or conflicted text sources can contain them.
            Put(project,"Base.prefab",Prefab(D,0));
            var cycle=Scan(project);
            Expect(cycle.status=="REVIEW_REQUIRED" && cycle.possibleCycles>=1 &&
                cycle.findings.Any(f=>f.kind=="POTENTIAL_PREFAB_SOURCE_CYCLE"),
                "source-cycle is review, not a claim that Unity imported it");
            Put(project,"Base.prefab",Normal());

            string unknown=Put(project,"Broken.prefab",Prefab(E,0));
            Meta(project,"Broken.prefab",new string('f',32));
            var missing=Scan(project);
            Expect(missing.status=="REVIEW_REQUIRED" &&
                missing.findings.Any(f=>f.kind=="UNRESOLVED_SOURCE_GUID_REVIEW"),
                "unknown local source GUID is a review not invented corruption");
            Expect(missing.findings.Any(f=>f.kind=="UNRESOLVED_SOURCE_GUID_REVIEW" &&
                f.line==8),
                "synthetic unresolved prefab source warning reports exact m_SourcePrefab line");
            var external=Scan(project,g=>g==E?"Packages/com.example.base/Models/Base.fbx":"");
            Expect(external.findings.Any(f=>f.kind=="SOURCE_OUTSIDE_LOCAL_INDEX_REVIEW") &&
                !external.findings.Any(f=>f.kind=="UNRESOLVED_SOURCE_GUID_REVIEW"),
                "package-supplied source GUID is distinct from missing source");
            Put(project,"Broken.prefab",Prefab(new string('0',32),0));
            Expect(Scan(project).findings.Any(f=>f.kind=="ZERO_SOURCE_GUID_REVIEW"),
                "zero source GUID is reported");
            Put(project,"Broken.prefab",Prefab(A,0,"100100001"));
            Expect(Scan(project).status=="INCOMPLETE" &&
                Scan(project).findings.Any(f=>f.kind=="UNEXPECTED_SOURCE_HANDLE_REVIEW"),
                "unexpected Unity source handle fails closed");
            Put(project,"Broken.prefab",Prefab(A,0,"100100000","2"));
            Expect(Scan(project).status=="INCOMPLETE",
                "unexpected Unity imported artifact type fails closed");
            Put(project,"Broken.prefab",Prefab(A,0).Replace("m_SourcePrefab:",
                "m_UnsupportedSourcePrefab:"));
            Expect(Scan(project).status=="INCOMPLETE" &&
                Scan(project).findings.Any(f=>f.kind=="UNREADABLE_SOURCE_PREFAB_RECORD"),
                "prefab instance without m_SourcePrefab cannot be certified");
            Put(project,"Broken.prefab",Prefab(A,0).Replace("type: 3","sourceType: 3"));
            Expect(Scan(project).status=="INCOMPLETE",
                "unparsable YAML source link fails closed");

            Put(project,"Broken.prefab",Prefab(A,0)+
                "--- !u!4 &392 stripped\nTransform:\n  m_SourcePrefab: {fileID: 100100000, guid: "+
                E+", type: 3}\n");
            var stripped=Scan(project);
            Expect(stripped.sourceInstancesVisited==4 &&
                !stripped.findings.Any(f=>f.kind=="UNRESOLVED_SOURCE_GUID_REVIEW"),
                "source-like fields in non-PrefabInstance YAML headers do not invent dependency edges");
            Put(project,"Broken.prefab",Prefab(A,0)+
                "  m_SourcePrefab: {fileID: 100100000, guid: "+B+", type: 3}\n");
            Expect(Scan(project).status=="INCOMPLETE",
                "two source handles in one prefab instance are ambiguous and fail closed");
            Put(project,"Broken.prefab",Prefab(A,0));
            Put(project,"Broken.prefab.meta","fileFormatVersion: 2\nguid: "+A+"\n");
            Expect(Scan(project).status=="INCOMPLETE" &&
                Scan(project).findings.Any(f=>f.kind=="DUPLICATE_META_GUID"),
                "duplicate local GUIDs are not arbitrarily linked");
            Meta(project,"Broken.prefab",new string('f',32));

            Put(project,"Broken.prefab",Prefab(A,0));
            File.Delete(Path.Combine(project,"Assets","Broken.prefab.meta"));
            Expect(Scan(project).findings.Any(f=>f.kind=="PREFAB_META_MISSING_REVIEW"),
                "missing original .meta identity is not silently clean");
            Meta(project,"Broken.prefab",new string('f',32));

            // A legitimate imported FBX can be an actual prefab variant source.
            Put(project,"Broken.prefab",Prefab(E,0));
            string modelMeta=Meta(project,"Model.fbx",E,new string('z',1024*128));
            var imported=Scan(project);
            Expect(imported.importedSourceAssets==1 &&
                imported.findings.Any(f=>f.kind=="IMPORTED_SOURCE_ASSET_REVIEW"),
                "large original FBX metadata is indexed by GUID prefix and classified as importer dependency");
            File.Delete(modelMeta);

            Put(project,"Broken.prefab","This is binary/unrecognized importer format");
            Expect(Scan(project).status=="INCOMPLETE" &&
                Scan(project).findings.Any(f=>f.kind=="NOT_UNITY_YAML_SOURCE"),
                "non ForceText content cannot be source-certified");
            Put(project,"Broken.prefab",Prefab(A,0));
            var stopped=Scan(project,cancel:n=>n>=1);
            Expect(stopped.status=="INCOMPLETE" &&
                stopped.findings.Any(f=>f.kind=="SCAN_CANCELLED"),
                "cancellation after first prefab fails closed");

            string link=Path.Combine(project,"Assets","UnexpectedLinkedSource");
            Directory.CreateSymbolicLink(link,Path.Combine(project,"Assets"));
            var linked=Scan(project);
            Expect(linked.status=="INCOMPLETE" &&
                linked.findings.Any(f=>f.kind=="LINKED_SOURCE_UNINSPECTED"),
                "symlinked source subtree is not traversed or certified");
            Directory.Delete(link);
            var empty=NewProject();
            try
            {
                Expect(Scan(empty).status=="REVIEW_REQUIRED",
                    "an empty prefab collection must not be certified as a clean source chain");
            }
            finally {Directory.Delete(empty,recursive:true);}
            var oversized=Put(project,"Broken.prefab",Prefab(A,0));
            File.WriteAllBytes(oversized,new byte[PrefabSourceScanner.MaximumPrefabBytes+1]);
            Expect(Scan(project).status=="INCOMPLETE",
                "oversized source cannot silently bypass the safety size limits");
            Put(project,"Broken.prefab",Prefab(A,0));

            // A narrow folder is valuable on large projects, but must not
            // quietly omit parent variants outside the selected scope.
            var scoped=NewProject();
            try
            {
                string guid = new string('6',32);
                Put(scoped,"Sections/One/Base.prefab",Normal());
                Meta(scoped,"Sections/One/Base.prefab",guid);
                Put(scoped,"Sections/One/Nested.prefab",Prefab(guid,900000000000001L));
                Meta(scoped,"Sections/One/Nested.prefab",new string('7',32));
                Put(scoped,"Other/Unrelated.prefab",Normal());
                Meta(scoped,"Other/Unrelated.prefab",new string('8',32));
                var narrow=Scan(scoped,scope:"Assets/Sections/One");
                Expect(narrow.status=="CLEAR_WITH_LIMITS" && narrow.prefabFilesVisited==2 &&
                    narrow.edgesValidated==1 && narrow.selectedAssetsFolder=="Assets/Sections/One",
                    "selected folder scans only nested local prefab chain without unrelated file");
                Expect(Scan(scoped,scope:"Packages/Other").status=="INCOMPLETE" &&
                    Scan(scoped,scope:"Assets/../Other").status=="INCOMPLETE" &&
                    Scan(scoped,scope:"Assets/NoSuchFolder").status=="INCOMPLETE",
                    "invalid or missing selected Assets scopes cannot certify safely");
                Put(scoped,"Sections/One/Outside.prefab",Prefab(new string('8',32)));
                Meta(scoped,"Sections/One/Outside.prefab",new string('9',32));
                var cross=Scan(scoped,scope:"Assets/Sections/One");
                Expect(cross.status=="INCOMPLETE" &&
                    cross.findings.Any(x=>x.kind=="SOURCE_NOT_SCANNED"),
                    "source links outside selected Assets folder are explicitly incomplete");
                var symlink=Path.Combine(scoped,"Assets","ExternalShortcut");
                Directory.CreateSymbolicLink(symlink,Path.Combine(scoped,"Assets","Sections"));
                Expect(Scan(scoped,scope:"Assets/ExternalShortcut/One").status=="INCOMPLETE",
                    "symlinked selected directory cannot bypass root safety");
                Directory.Delete(symlink);
                Put(scoped,"Empty/placeholder.txt","nothing to inspect");
                Expect(Scan(scoped,scope:"Assets/Empty").status=="REVIEW_REQUIRED",
                    "empty selected scope is not considered source-clear");
            }
            finally {Directory.Delete(scoped,recursive:true);}

            // Native Editor GUI is not run: only test its read-only rendering
            // against private simulated Unity API controls.
            string ui=NewProject();
            string previous=Application.dataPath;
            Application.dataPath=Path.Combine(ui,"Assets");
            string output=Path.Combine("/data/tmp","hpr-prefab-chain-export-"+Guid.NewGuid().ToString("N")+".json");
            try
            {
                PrefabSourceChainWindow.ExportFreshJson(output,variant);
                Expect(File.Exists(output) && File.ReadAllText(output).Contains("directDependents"),
                    "create-only JSON contains source dependency counts");
                bool denied=false;
                try{PrefabSourceChainWindow.ExportFreshJson(output,variant);}catch(IOException){denied=true;}
                Expect(denied,"existing source report cannot be overwritten");
                denied=false;
                try{PrefabSourceChainWindow.ExportFreshJson(
                    Path.Combine(ui,"Assets","blocked.json"),variant);}catch(IOException){denied=true;}
                Expect(denied,"never export report within customer Unity project");
                string alias=Path.Combine(ui,"linked-report");
                Directory.CreateSymbolicLink(alias,Path.Combine(ui,"Assets"));
                denied=false;
                try{PrefabSourceChainWindow.ExportFreshJson(Path.Combine(alias,"blocked.json"),variant);}
                catch(IOException){denied=true;}
                Expect(denied && !File.Exists(Path.Combine(ui,"Assets","blocked.json")),
                    "a symlinked report output cannot redirect writes into customer Assets");
                Directory.Delete(alias);
                var window=PrefabSourceChainWindow.Open();
                var field=typeof(PrefabSourceChainWindow).GetField("report",BindingFlags.NonPublic|BindingFlags.Instance);
                var onGui=typeof(PrefabSourceChainWindow).GetMethod("OnGUI",BindingFlags.NonPublic|BindingFlags.Instance);
                Expect(field!=null && onGui!=null,"private fake Editor window has inspectable entrypoint");
                var display=new PrefabSourceReport{status="REVIEW_REQUIRED"};
                display.nodes.Add(new PrefabSourceNode{prefab="Assets/Base.prefab",transitiveDependents=2});
                display.nodes.Add(new PrefabSourceNode{prefab="Assets/Variant.prefab",transitiveDependents=1});
                for(int i=0;i<101;i++)display.findings.Add(new PrefabSourceFinding{
                    prefab=i%2==0?"Assets/Base.prefab":"Assets/Variant.prefab",
                    kind="UNRESOLVED_SOURCE_GUID_REVIEW",detail="Review",line=i+1});
                field.SetValue(window,display);
                GUILayout.Buttons.Clear(); EditorGUILayout.Labels.Clear(); EditorGUILayout.HelpBoxes.Clear();
                onGui.Invoke(window,null);
                Expect(GUILayout.Buttons.Count(x=>x.StartsWith("Select source:"))==2,
                    "source graph presents two original Unity asset selection controls");
                Expect(EditorGUILayout.Labels.Count(x=>x.StartsWith("UNRESOLVED_SOURCE_GUID_REVIEW"))==80,
                    "display limits visible findings to 80 without truncating data");
                Expect(display.findings.Count==101 && EditorGUILayout.HelpBoxes.Any(x=>x.Contains("101")),
                    "full bounded findings retained and display explains overflow");
            }
            finally
            {
                if(File.Exists(output))File.Delete(output);
                Application.dataPath=previous;
                Directory.Delete(ui,recursive:true);
            }
            Console.WriteLine("PREFAB_SOURCE_CHAIN_CONTRACT_PASS assertions="+checks);
            Console.WriteLine("NOT_NATIVE_UNITY_EDITOR_IMPORT_OR_BUYER_ACCEPTANCE");
        }
        finally {Directory.Delete(project,recursive:true);}
    }
}
