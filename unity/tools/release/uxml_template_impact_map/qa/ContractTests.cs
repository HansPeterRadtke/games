// Original private synthetic .NET core behavior checks, NOT Unity Editor acceptance.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using HPR.UxmlTemplateImpact;
using System.Reflection;
using UnityEditor;
using UnityEngine;
public static class ContractTests
{
  static int count;
  static void Check(bool ok,string detail) {if(!ok)throw new Exception("IMPACT_QA_FAILURE: "+detail); count++;}
  static string NewProject() {var p=Path.Combine("/data/tmp","hpr-template-impact-fixture-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(Path.Combine(p,"Assets"));return p;}
  static string Put(string p,string name,string text) {var full=Path.Combine(p,"Assets",name);Directory.CreateDirectory(Path.GetDirectoryName(full));File.WriteAllText(full,text,new UTF8Encoding(false));return full;}
  static TemplateImpactReport Run(string project,Func<string,string> guid=null,Func<int,bool> stop=null) =>
    TemplateImpactScanner.Scan(Path.Combine(project,"Assets"),guid,stop);
  static string Hash(string p) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(p)));
  static string Decl(string alias,string src) => "<Template name=\""+alias+"\" src=\""+src+"\"/>";
  static string Use(string alias) => "<Instance template=\""+alias+"\"/>";
  static string Uxml(params string[] nodes) => "<UXML>"+string.Join("",nodes)+"</UXML>";
  static TemplateImpactNode Node(TemplateImpactReport r,string path) => r.nodes.Single(n=>n.path==path);
  public static void Main()
  {
    var p=NewProject();
    try
    {
      string main=Put(p,"UI/Main.uxml",Uxml(Decl("row","../Shared/Row.uxml"),Use("row")));
      Put(p,"Shared/Row.uxml",Uxml("<Label />"));
      string mainHash=Hash(main);
      var one=Run(p);
      Check(one.status=="CLEAR_WITH_LIMITS" && one.edgesValidated==1,"valid used template exactly one edge");
      Check(Node(one,"Assets/Shared/Row.uxml").directConsumers==1 && Node(one,"Assets/Shared/Row.uxml").transitiveConsumers==1,"direct+transitive impact correctly counted");
      Check(Node(one,"Assets/UI/Main.uxml").transitiveConsumers==0,"consumer is not an ancestor of its provider");
      Check(Hash(main)==mainHash,"read-only scanner leaves source bytes unchanged");
      Put(p,"Shared/NotInstantiated.uxml",Uxml(Decl("unused","/Assets/UI/Main.uxml")));
      var unused=Run(p);
      Check(unused.edgesValidated==1 && unused.possibleCycles==0,"unused Template declaration not a real dependency cycle");
      Put(p,"Shared/Row.uxml",Uxml(Decl("sub","/Assets/Shared/Leaf.uxml"),Use("sub")));
      Put(p,"Shared/Leaf.uxml",Uxml("<Label />"));
      var chain=Run(p);
      Check(chain.status=="CLEAR_WITH_LIMITS" && chain.edgesValidated==2,"two-edge valid chain clear within scope");
      Check(Node(chain,"Assets/Shared/Leaf.uxml").directConsumers==1 && Node(chain,"Assets/Shared/Leaf.uxml").transitiveConsumers==2,"transitive consumer count includes grandparent");
      var affected=TemplateImpactScanner.AffectedConsumerPaths(chain,"Assets/Shared/Leaf.uxml",true);
      Check(affected.SequenceEqual(new[]{"Assets/Shared/Row.uxml","Assets/UI/Main.uxml"}),
          "actual affected source paths enumerate direct and indirect consumers in stable order");
      var directOnly=TemplateImpactScanner.AffectedConsumerPaths(chain,"Assets/Shared/Leaf.uxml",false);
      Check(directOnly.SequenceEqual(new[]{"Assets/Shared/Row.uxml"}),
          "direct-only consumer drilldown excludes indirect users");
      Check(TemplateImpactScanner.AffectedConsumerPaths(chain,"Assets/Shared/Leaf.uxml",true,1).Count==1,
          "affected path selection respects its visible-row safety bound");
      Put(p,"Shared/Leaf.uxml",Uxml(Decl("back","/Assets/UI/Main.uxml"),Use("back")));
      var cycle=Run(p);
      Check(cycle.status=="REVIEW_REQUIRED" && cycle.possibleCycles>=1,"real instantiated three-way cycle is reported");
      Check(cycle.findings.Any(f=>f.kind=="POTENTIAL_UXML_TEMPLATE_CYCLE"),"cycle is review not automatic edit");
      Check(!TemplateImpactScanner.AffectedConsumerPaths(cycle,"Assets/Shared/Leaf.uxml",true)
                .Contains("Assets/Shared/Leaf.uxml"),
          "reverse-consumer navigation stops safely at cyclic root without listing itself");
      Put(p,"Shared/Leaf.uxml",Uxml("<Label/>"));
      Put(p,"UI/Main.uxml",Uxml(Decl("self","Main.uxml"),Use("self")));
      var self=Run(p);
      Check(self.status=="REVIEW_REQUIRED" && self.possibleCycles>=1,"instantiated self dependency detected");
      Put(p,"UI/Main.uxml",Uxml(Decl("self","Main.uxml"),"<Label/>"));
      Check(Run(p).possibleCycles==0,"self declaration unused is not falsely reported as active cycle");
      Put(p,"UI/Main.uxml",Uxml(Use("notdeclared")));
      Check(Run(p).findings.Any(f=>f.kind=="INSTANCE_HAS_NO_DECLARATION_REVIEW"),"undeclared template Instance is review");
      Put(p,"UI/Main.uxml",Uxml(Decl("a","../Shared/Row.uxml"),Decl("a","../Shared/Leaf.uxml"),Use("a")));
      var duplicate=Run(p);
      Check(duplicate.findings.Any(f=>f.kind=="DUPLICATE_TEMPLATE_ALIAS_REVIEW"),"duplicate alias ambiguity reported");
      Check(!duplicate.edges.Any(e=>e.consumer=="Assets/UI/Main.uxml") &&
          duplicate.findings.Any(f=>f.kind=="AMBIGUOUS_TEMPLATE_USE_REVIEW"),
          "duplicate aliases do not create arbitrary edges from the ambiguous consumer");
      Put(p,"UI/Main.uxml",Uxml("<Template name=\"old\" path=\"LegacyResources\" />",Use("old")));
      Check(Run(p).findings.Any(f=>f.kind=="LEGACY_RESOURCES_TEMPLATE_NOT_INSPECTED"),"legacy Resources path not assumed file relative");
      Put(p,"UI/Main.uxml",Uxml(Decl("external","/Packages/com.example.ui/Templates/Row.uxml"),Use("external")));
      Check(Run(p).findings.Any(f=>f.kind=="PACKAGE_TEMPLATE_OUTSIDE_SCOPE"),
          "package template explicitly outside scoped graph");
      Put(p,"UI/Main.uxml",Uxml(Decl("external","project://database/Packages/com.example.ui/Templates/Row.uxml"),Use("external")));
      Check(Run(p).findings.Any(f=>f.kind=="PACKAGE_TEMPLATE_OUTSIDE_SCOPE"),
          "documented project://database/Packages root also treated as outside Assets graph");
      Put(p,"UI/Main.uxml",Uxml(Decl("outside","../../../Outside.uxml"),Use("outside")));
      Check(Run(p).findings.Any(f=>f.kind=="TEMPLATE_ESCAPES_ASSETS_REVIEW"),"traversal outside Assets not followed");
      Put(p,"UI/Main.uxml",Uxml(Decl("missing","../Shared/Deleted.uxml"),Use("missing")));
      Check(Run(p).findings.Any(f=>f.kind=="TEMPLATE_MISSING_OR_LINKED_REVIEW"),"missing used template reviewed");
      Put(p,"UI/Main.uxml",Uxml(Decl("guid","?fileID=1&amp;guid=abcdefabcdefabcdefabcdefabcdefab"),Use("guid")));
      Check(Run(p).findings.Any(f=>f.kind=="GUID_ONLY_TEMPLATE_NOT_VERIFIED"),"GUID-only unresolved if resolver absent");
      var guidOk=Run(p,g=>"Assets/Shared/Row.uxml");
      Check(guidOk.edgesValidated==1,"GUID-only with actual source resolver creates valid edge");
      Put(p,"UI/Main.uxml",Uxml(Decl("row","../Shared/Row.uxml"),Use("row")));
      var interrupted=Run(p,stop:i=>i>=1);
      Check(interrupted.status=="INCOMPLETE" && interrupted.findings.Any(f=>f.kind=="SCAN_CANCELLED"),"cancellation never gives clean result");
      Put(p,"UI/Main.uxml","<!DOCTYPE foo [<!ENTITY ext SYSTEM \"file:///etc/passwd\">]><UXML>&ext;</UXML>");
      Check(Run(p).status=="INCOMPLETE","DOCTYPE and XML external entities safely refused");
      Put(p,"UI/Main.uxml",Uxml(Decl("row","../Shared/Row.uxml"),Use("row")));
      string link=Path.Combine(p,"Assets","Linked");
      Directory.CreateSymbolicLink(link,Path.Combine(p,"Assets","Shared"));
      var linked=Run(p);
      Check(linked.status=="INCOMPLETE" && linked.findings.Any(f=>f.kind=="UNINSPECTED_LINKED_SOURCE"),"linked Assets source not traversed");
      Directory.Delete(link);
      var parentAlias=p+"-linked-project";
      Directory.CreateSymbolicLink(parentAlias,p);
      try
      {
        Check(TemplateImpactScanner.Scan(Path.Combine(parentAlias,"Assets")).status=="INCOMPLETE",
            "linked ancestor of an existing Assets source is refused");
      }
      finally {Directory.Delete(parentAlias);}
      string oversized=Path.Combine(p,"Assets","Shared","Row.uxml");
      File.WriteAllBytes(oversized,new byte[TemplateImpactScanner.MaximumFileBytes+1]);
      Check(Run(p).status=="INCOMPLETE","oversized UXML input never issues safe certification");
      // Under the file-size cap a malicious valid XML can still contain huge
      // numbers of tiny Template/Instance elements. Neither may grow without
      // a global in-memory record budget or yield a false all-clear result.
      var dense=NewProject();
      try
      {
        Put(dense,"Dense.uxml","<UXML>"+
            string.Concat(Enumerable.Range(0,TemplateImpactScanner.MaximumDeclarations+1)
                .Select(i=>"<Template name=\"t"+i+"\" src=\"missing.uxml\"/>"))+"</UXML>");
        var tooManyDeclarations=Run(dense);
        Check(tooManyDeclarations.status=="INCOMPLETE" &&
              tooManyDeclarations.findings.Any(f=>f.kind=="TEMPLATE_DECLARATION_LIMIT"),
            "Template declarations beyond the in-memory budget fail closed");
        Put(dense,"Dense.uxml","<UXML>"+
            string.Concat(Enumerable.Repeat("<Instance template=\"missing\"/>",
                TemplateImpactScanner.MaximumInstances+1))+"</UXML>");
        var tooManyInstances=Run(dense);
        Check(tooManyInstances.status=="INCOMPLETE" &&
              tooManyInstances.findings.Any(f=>f.kind=="TEMPLATE_INSTANCE_LIMIT"),
            "Template instance cardinality is bounded before building source edges");
      }
      finally {Directory.Delete(dense,recursive:true);}
      // Test original Editor-window rendering and safe create-only report
      // against shared private Unity API doubles (NOT a native GUI result).
      var uiProject=NewProject();
      var previous=Application.dataPath;
      Application.dataPath=Path.Combine(uiProject,"Assets");
      var output=Path.Combine(Path.GetDirectoryName(uiProject),"hpr-private-impact-export-"+
            Guid.NewGuid().ToString("N")+".json");
      try
      {
        // Use the already verified positive fixture, not the oversized
        // negative fixture left at the end of the core tests.
        var rendered=one;
        TemplateImpactWindow.ExportFreshJson(output,rendered);
        Check(File.Exists(output) && File.ReadAllText(output).Contains("transitiveConsumers"),
            "create-only impact report retains reverse dependency counts");
        bool rejected=false;
        try{TemplateImpactWindow.ExportFreshJson(output,rendered);}catch(IOException){rejected=true;}
        Check(rejected,"second write cannot overwrite existing evidence");
        rejected=false;
        try{TemplateImpactWindow.ExportFreshJson(Path.Combine(uiProject,"Assets","report.json"),rendered);}
        catch(IOException){rejected=true;}
        Check(rejected,"report inside Unity project is forbidden");
        string alias=Path.Combine(uiProject,"linked-report");
        Directory.CreateSymbolicLink(alias,Path.Combine(uiProject,"Assets"));
        rejected=false;
        try{TemplateImpactWindow.ExportFreshJson(Path.Combine(alias,"bad.json"),rendered);}
        catch(IOException){rejected=true;}
        Check(rejected && !File.Exists(Path.Combine(uiProject,"Assets","bad.json")),
            "symlinked report folder cannot redirect a write into Assets");
        Directory.Delete(alias);
        var win=TemplateImpactWindow.Open();
        var member=typeof(TemplateImpactWindow).GetField("report",BindingFlags.Instance|BindingFlags.NonPublic);
        var draw=typeof(TemplateImpactWindow).GetMethod("OnGUI",BindingFlags.Instance|BindingFlags.NonPublic);
        Check(member!=null && draw!=null,"private Editor-window source exposes testable display entrypoint");
        var large=new TemplateImpactReport{status="REVIEW_REQUIRED",uxmlFilesVisited=2};
        large.nodes.Add(new TemplateImpactNode{path="Assets/A.uxml",directConsumers=1,transitiveConsumers=2});
        large.nodes.Add(new TemplateImpactNode{path="Assets/B.uxml",directConsumers=0,transitiveConsumers=0});
        for(int k=0;k<100;k++)large.findings.Add(new TemplateImpactFinding{
            document=k%2==0?"Assets/A.uxml":"Assets/B.uxml",line=k+1,
            kind="POTENTIAL_UXML_TEMPLATE_CYCLE",detail="review"});
        member.SetValue(win,large);
        GUILayout.Buttons.Clear();EditorGUILayout.Labels.Clear();EditorGUILayout.HelpBoxes.Clear();
        draw.Invoke(win,null);
        Check(GUILayout.Buttons.Count(x=>x.StartsWith("Select UXML:"))==2,
            "each impacted UXML gets one selection control");
        Check(EditorGUILayout.Labels.Count(x=>x.StartsWith("POTENTIAL_UXML_TEMPLATE_CYCLE"))==80,
            "UI caps only rendered findings to eighty");
        Check(large.findings.Count==100 && EditorGUILayout.HelpBoxes.Any(x=>x.Contains("100")),
            "full findings retained with truncation warning");
        // Actual click on one ranked dependency source reveals precisely the
        // direct and transitive consuming source files, not only a count.
        var navigable=new TemplateImpactReport{status="CLEAR_WITH_LIMITS",uxmlFilesVisited=3};
        navigable.nodes.Add(new TemplateImpactNode{path="Assets/Shared/Leaf.uxml",directConsumers=1,transitiveConsumers=2});
        navigable.nodes.Add(new TemplateImpactNode{path="Assets/Shared/Row.uxml",directConsumers=1,transitiveConsumers=1});
        navigable.nodes.Add(new TemplateImpactNode{path="Assets/UI/Main.uxml",directConsumers=0,transitiveConsumers=0});
        navigable.edges.Add(new TemplateImpactEdge{consumer="Assets/UI/Main.uxml",template="Assets/Shared/Row.uxml"});
        navigable.edges.Add(new TemplateImpactEdge{consumer="Assets/Shared/Row.uxml",template="Assets/Shared/Leaf.uxml"});
        member.SetValue(win,navigable);
        GUILayout.Buttons.Clear();EditorGUILayout.Labels.Clear();
        GUILayout.NextClickedLabel="Show affected consumers: Assets/Shared/Leaf.uxml";
        draw.Invoke(win,null);
        Check(GUILayout.Buttons.Count(x=>x.StartsWith("Select consumer:"))==2,
            "clicked shared template displays both actual impacted document navigation buttons");
        Check(EditorGUILayout.Labels.Any(x=>x.Contains("Consumers of Assets/Shared/Leaf.uxml")),
            "active consumer drilldown names its selected template");
      }
      finally
      {
        if(File.Exists(output)) File.Delete(output);
        Application.dataPath=previous;
        Directory.Delete(uiProject,true);
      }
      Console.WriteLine("SIMULATED_TEMPLATE_IMPACT_GUI_READBACK nodes=2 visible=80 findings=100");
      Console.WriteLine("TEMPLATE_IMPACT_SOURCE_CONTRACT_PASS assertions="+count);
      Console.WriteLine("NOT_NATIVE_UNITY_EDITOR_IMPORT_OR_BUYER_ACCEPTANCE");
    }
    finally {Directory.Delete(p,recursive:true);}
  }
}
