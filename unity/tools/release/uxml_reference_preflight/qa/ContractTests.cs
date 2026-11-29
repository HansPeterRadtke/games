// First-party isolated .NET behavior tests, NOT native Unity Editor acceptance.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using HPR.UxmlReferencePreflight;
using System.Reflection;
using UnityEngine;
using UnityEditor;
public static class ContractTests
{
    static int assertions;
    static void Expect(bool actual, string reason)
    {
        if (!actual) throw new InvalidOperationException("PRIVATE_UXML_QA_FAILED: " + reason);
        assertions++;
    }
    static string Assets(string root) => Path.Combine(root, "Assets");
    static string Create(string root, string path, string body)
    {
        string full = Path.Combine(Assets(root), path.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(full));
        File.WriteAllText(full, body, new UTF8Encoding(false));
        return full;
    }
    static string Sha(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
    static string StartFolder(string name)
    {
        string path = Path.Combine("/data/tmp", "hpr-uxml-qa-" + name + "-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Assets(path));
        return path;
    }
    static UxmlReferenceReport Scan(string project, string folder="Assets",
        Func<string,bool> packages=null, Func<string,string> guids=null,
        Func<int,bool> cancel=null) => UxmlReferenceCore.Scan(Assets(project),folder,packages,guids,cancel);
    static void Main()
    {
        string root=StartFolder("references");
        try
        {
            string existing=Create(root,"UI/Screen.uxml", """
                <ui:UXML xmlns:ui="UnityEngine.UIElements">
                    <Style src="../Theme/primary.uss" />
                    <Template src="project://database/Assets/UI/Entry.uxml" name="entry" />
                    <Style src="/Assets/Theme/secondary.tss" />
                </ui:UXML>
                """);
            Create(root,"Theme/primary.uss",".root { display: flex; }");
            Create(root,"Theme/secondary.tss","@import url(\"primary.uss\");");
            Create(root,"UI/Entry.uxml","<UXML><Label name=\"entry\" /></UXML>");
            string hash=Sha(existing);
            var clean=Scan(root);
            Expect(clean.status=="CLEAR_WITH_LIMITS", "all three relative and absolute reference paths resolve");
            Expect(clean.uxmlFilesVisited==2 && clean.referenceRecordsVisited==3, "two source UXML with three references inspected");
            Expect(clean.referencesWithTargets==3 && clean.reviews==0, "all references verified within limited scope");
            Expect(Sha(existing)==hash, "read-only scan did not change customer UXML bytes");
            Expect(Scan(root,"Assets/UI").status=="CLEAR_WITH_LIMITS", "bounded Assets subfolder inspection works");
            Expect(Scan(root,"Assets/../Other").status=="INCOMPLETE", "reject traversal in requested scan folder");
            Expect(Scan(root,"Packages").status=="INCOMPLETE", "refuse packages as scan root");
            Create(root,"UI/Broken.uxml","<UXML><Template path=\"MyLegacyResource\" name=\"legacy\" /></UXML>");
            var legacyPath=Scan(root);
            Expect(legacyPath.status=="REVIEW_REQUIRED" &&
                legacyPath.findings.Any(x=>x.kind=="LEGACY_RESOURCES_REFERENCE_REVIEW"),
                "legacy path Resources resolution is not falsely considered relative or broken");
            Expect(!legacyPath.findings.Any(x=>x.kind=="UNEXPECTED_REFERENCE_EXTENSION_REVIEW"),
                "legacy path without extension is legitimate Resources syntax");
            Create(root,"UI/Broken.uxml","<UXML><Style src=\"../Theme/absent_dir/file.uss\" /></UXML>");
            var nestedMissing=Scan(root);
            Expect(nestedMissing.findings.Any(x=>x.kind=="MISSING_REFERENCE_PATH_REVIEW") &&
                !nestedMissing.findings.Any(x=>x.kind=="UNSAFE_REFERENCE_LOCATION_REVIEW"),
                "missing ordinary parent directory is not misdiagnosed as a link");
            Create(root,"UI/Broken.uxml","<UXML><Template src=\"Broken.uxml\" name=\"self\" /></UXML>");
            Expect(Scan(root).findings.Any(x=>x.kind=="POSSIBLE_SELF_TEMPLATE_REFERENCE_REVIEW"),
                "self-reference declaration is conservatively flagged, not certified valid");
            Create(root,"UI/Broken.uxml","<UXML><Template src=\"project:/Assets/UI/Entry.uxml\" name=\"legacyproject\" /></UXML>");
            Expect(Scan(root).status=="CLEAR_WITH_LIMITS",
                "Unity 2022 project:/Assets absolute src remains supported");
            Create(root,"UI/Broken.uxml", "<UXML><Template src=\"?fileID=123&amp;guid=abcdefabcdefabcdefabcdefabcdefab\" name=\"byguid\" /></UXML>");
            var guidOnly=Scan(root,guids:g=>"Assets/UI/Entry.uxml");
            Expect(guidOnly.findings.Any(x=>x.kind=="GUID_ONLY_REFERENCE_REVIEW"),
                "GUID-only Unity UI Builder reference should be reviewed, not reported missing");
            Create(root,"UI/Broken.uxml","<UXML><Style src=\"../Theme/forgotten.uss\" /></UXML>");
            var absent=Scan(root);
            Expect(absent.status=="REVIEW_REQUIRED" && absent.findings.Any(x=>x.kind=="MISSING_REFERENCE_PATH_REVIEW"),
                "missing stylesheet marked review, not a proven Unity error");
            Create(root,"UI/Broken.uxml", "<UXML><Style src=\"project://database/Assets/Theme/deleted.uss?fileID=11&amp;guid=abcdefabcdefabcdefabcdefabcdefab\" /></UXML>");
            var guidMove=Scan(root,guids:g=>g=="abcdefabcdefabcdefabcdefabcdefab"?"Assets/Theme/renamed.uss":"");
            Expect(guidMove.findings.Any(x=>x.kind=="PATH_DIFFERS_FROM_GUID_REVIEW"),
                "stale text path with valid GUID mapping is review, not certain missing asset");
            Expect(!guidMove.findings.Any(x=>x.kind=="MISSING_REFERENCE_PATH_REVIEW"),
                "GUID mapping suppresses duplicate missing-file claim");
            Create(root,"UI/Broken.uxml", "<UXML><Style src=\"project://database/Assets/Theme/still-missing.uss?guid=abcdefabcdefabcdefabcdefabcdefab\" /></UXML>");
            var falselyMapped=Scan(root,guids:g=>"Assets/Theme/still-missing.uss");
            Expect(falselyMapped.status=="REVIEW_REQUIRED" &&
                falselyMapped.findings.Any(x=>x.kind=="MISSING_REFERENCE_PATH_REVIEW"),
                "matching GUID lookup cannot certify an actually missing physical Assets file");
            Create(root,"UI/Broken.uxml", "<UXML><Style src=\"project://database/Assets/Theme/primary.uss?guid=abcdefabcdefabcdefabcdefabcdefab\" /></UXML>");
            var existingGuid=Scan(root,guids:g=>"Assets/Theme/primary.uss");
            Expect(existingGuid.status=="CLEAR_WITH_LIMITS" && existingGuid.referencesWithTargets==4,
                "GUID and physically existing pathname both resolve without false reviews");
            Create(root,"UI/Broken.uxml","<UXML><Style src=\"/Packages/com.example.ui/Styles/pack.uss\" /></UXML>");
            var package=Scan(root,packages:p=>p=="Packages/com.example.ui/Styles/pack.uss");
            Expect(package.status=="CLEAR_WITH_LIMITS" && package.packageReferencesReviewed==1,
                "real package resolver callback can validate documented package reference path");
            var unknownPackage=Scan(root);
            Expect(unknownPackage.status=="REVIEW_REQUIRED" &&
                unknownPackage.findings.Any(x=>x.kind=="PACKAGE_REFERENCE_NOT_CHECKED"),
                "no AssetDatabase means package lookup must remain unverified");
            Create(root,"UI/Broken.uxml","<UXML><Template src=\"../../Outside.uxml\" /></UXML>");
            Expect(Scan(root).findings.Any(x=>x.kind=="REFERENCE_ESCAPES_ASSETS_REVIEW"),
                "relative path escaping Assets cannot be followed");
            Create(root,"UI/Broken.uxml","<UXML><Style src=\"http://example.com/a.uss\" /></UXML>");
            Expect(Scan(root).findings.Any(x=>x.kind=="UNSUPPORTED_REFERENCE_SCHEME_REVIEW"),
                "remote URL is not accessed and has explicit review");
            Create(root,"UI/Broken.uxml","<UXML><Style src=\"\" /></UXML>");
            Expect(Scan(root).findings.Any(x=>x.kind=="EMPTY_REFERENCE_REVIEW"),
                "empty reference is review");
            Create(root,"UI/Broken.uxml","<UXML><Style src=\"../Theme/primary.png\" /></UXML>");
            Expect(Scan(root).findings.Any(x=>x.kind=="UNEXPECTED_REFERENCE_EXTENSION_REVIEW"),
                "Style source extension mismatch is review");
            Create(root,"UI/Broken.uxml","<UXML><Style src=\"../Theme/primary.uss\" path=\"../Theme/secondary.tss\" /></UXML>");
            Expect(Scan(root).findings.Any(x=>x.kind=="AMBIGUOUS_SRC_AND_PATH_REVIEW"),
                "both src and path in same tag is review");
            Create(root,"UI/Broken.uxml","<UXML><Style src=\"../Theme/primary.uss\" />");
            var malformed=Scan(root);
            Expect(malformed.status=="INCOMPLETE" && malformed.malformedOrUninspectableXml==1,
                "malformed XML never yields a clean audit");
            Expect(malformed.findings.Any(x=>x.kind=="XML_PARSE_REVIEW"),
                "XML import candidate error captured as a private safe review");
            Create(root,"UI/Broken.uxml","<!DOCTYPE foo [<!ENTITY test SYSTEM \"file:///etc/passwd\">]><UXML><Style src=\"&test;\"/></UXML>");
            var entity=Scan(root);
            Expect(entity.status=="INCOMPLETE", "DTD and external XML entities never expanded");
            Expect(entity.findings.Any(x=>x.kind=="XML_PARSE_REVIEW"), "prohibited DTD has a diagnostic record");
            Create(root,"UI/Broken.uxml","<UXML><Style src=\"../Theme/primary.uss\" /></UXML>");
            var stop=Scan(root,cancel:visited=>visited>=1);
            Expect(stop.status=="INCOMPLETE" && stop.uxmlFilesVisited==1,
                "cancel between two files never certifies whole project");
            Expect(stop.findings.Any(x=>x.kind=="SCAN_CANCELLED"),"explicit cancel reason retained");
            var alias=Path.Combine(Assets(root),"LinkedStyles");
            Directory.CreateSymbolicLink(alias,Path.Combine(Assets(root),"Theme"));
            var linked=Scan(root);
            Expect(linked.status=="INCOMPLETE" && linked.findings.Any(x=>x.kind=="UNINSPECTED_LINKED_PATH"),
                "symlinked source folder is not traversed and does not certify completeness");
            Directory.Delete(alias);
            var oversized=Path.Combine(Assets(root),"UI/Broken.uxml");
            File.WriteAllBytes(oversized,new byte[UxmlReferenceCore.MaximumUxmlBytes+1]);
            Expect(Scan(root).status=="INCOMPLETE", "oversized UXML exceeds bounded reading limit");
            File.Delete(oversized);
            var noLinks=StartFolder("empty");
            try { Expect(Scan(noLinks).status=="REVIEW_REQUIRED", "no source files is not clean"); }
            finally { Directory.Delete(noLinks,recursive:true); }
            var unlinked=StartFolder("linkedroot");
            string linkedAssets=unlinked+"-aliased-Assets";
            try
            {
                Directory.CreateSymbolicLink(linkedAssets,Assets(unlinked));
                Expect(UxmlReferenceCore.Scan(linkedAssets).status=="INCOMPLETE",
                    "linked Assets root cannot be trusted");
            }
            finally { if(Directory.Exists(linkedAssets)) Directory.Delete(linkedAssets); Directory.Delete(unlinked,true); }
            // The private test-only Editor shell also covers create-only JSON,
            // folder symlink safety, and nontruncating grouped review UI.
            string uiProject=StartFolder("export");
            string oldDataPath=Application.dataPath;
            Application.dataPath=Assets(uiProject);
            try
            {
                var report=Scan(root);
                string output=Path.Combine(uiProject,"..","private-uxml-qa-export-"+Guid.NewGuid().ToString("N")+".json");
                output=Path.GetFullPath(output);
                // The export is outside the Unity test project and new-only.
                UxmlReferenceWindow.ExportFreshJson(output,report);
                Expect(File.Exists(output)&&File.ReadAllText(output).Contains("uxmlFilesVisited"),
                    "create-only JSON contains source audit metadata");
                bool rejected=false;
                try{UxmlReferenceWindow.ExportFreshJson(output,report);}catch(IOException){rejected=true;}
                Expect(rejected,"cannot overwrite an existing private report");
                rejected=false;
                try{UxmlReferenceWindow.ExportFreshJson(Path.Combine(Assets(uiProject),"no.json"),report);}
                catch(IOException){rejected=true;}
                Expect(rejected,"cannot export JSON into the Unity project");
                string link=Path.Combine(uiProject,"linked-output");
                Directory.CreateSymbolicLink(link,Assets(uiProject));
                rejected=false;
                try{UxmlReferenceWindow.ExportFreshJson(Path.Combine(link,"bad.json"),report);}
                catch(IOException){rejected=true;}
                Expect(rejected && !File.Exists(Path.Combine(Assets(uiProject),"bad.json")),
                    "symlinked output directory cannot route report into Assets");
                Directory.Delete(link);
                rejected=false;
                try{UxmlReferenceWindow.ExportFreshJson(Path.Combine(uiProject,"missing","bad.json"),report);}
                catch(IOException){rejected=true;}
                Expect(rejected,"missing directory is rejected instead of creating new project paths");
                var window=UxmlReferenceWindow.Open();
                var resultField=typeof(UxmlReferenceWindow).GetField("report",BindingFlags.NonPublic|BindingFlags.Instance);
                var onGui=typeof(UxmlReferenceWindow).GetMethod("OnGUI",BindingFlags.NonPublic|BindingFlags.Instance);
                Expect(resultField!=null && onGui!=null,"private UI test can inspect render method");
                var extensive=new UxmlReferenceReport {status="REVIEW_REQUIRED",uxmlFilesVisited=2};
                for(int i=0;i<101;i++)extensive.findings.Add(new UxmlReferenceFinding {
                    uxml=i%2==0?"Assets/UI/A.uxml":"Assets/UI/B.uxml",
                    kind="MISSING_REFERENCE_PATH_REVIEW",reference="Style"+i,
                    detail="Check the reference",line=i+1});
                resultField.SetValue(window,extensive);
                GUILayout.Buttons.Clear();EditorGUILayout.Labels.Clear();EditorGUILayout.HelpBoxes.Clear();
                onGui.Invoke(window,null);
                Expect(GUILayout.Buttons.Count(x=>x.StartsWith("Select UXML:"))==2,
                    "display groups review rows by two documents with one navigation per group");
                Expect(EditorGUILayout.Labels.Count(x=>x.StartsWith("MISSING_REFERENCE_PATH_REVIEW"))==80,
                    "UI renders eighty bounded findings without losing full report");
                Expect(extensive.findings.Count==101 && EditorGUILayout.HelpBoxes.Any(x=>x.Contains("101")),
                    "UI shows complete finding count and retains all 101 in export object");
                File.Delete(output);
            }
            finally {Application.dataPath=oldDataPath;Directory.Delete(uiProject,true);}
            Console.WriteLine("SIMULATED_UXML_EDITOR_GUI_READBACK grouped=2 displayed=80 total=101");
            Console.WriteLine("PRIVATE_UXML_SOURCE_CONTRACT_PASS assertions="+assertions);
            Console.WriteLine("NOT_NATIVE_UNITY_EDITOR_IMPORT_OR_BUYER_ACCEPTANCE");
        }
        finally { Directory.Delete(root,recursive:true); }
    }
}
