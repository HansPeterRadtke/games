// Private executable tests of the exact pure vendor observation comparator.
using System;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using HPR.ClipBindingMatrix;

static class SnapshotContracts
{
    static int checks;
    static readonly string[] Codes={"RESOLVED","PATH_MISSING","COMPONENT_MISSING","AMBIGUOUS_PATH","AMBIGUOUS_COMPONENT",
        "SCOPE_REVIEW","BINDING_REVIEW","NATIVE_UNRESOLVED","NATIVE_TARGET_REVIEW","NATIVE_REVIEW"};
    const string Editor="2022.3.22f1";
    static string G(int n)=>n.ToString("x32",CultureInfo.InvariantCulture);
    static SnapshotAsset Clip(long id=long.MaxValue)=>new SnapshotAsset(G(1),id,"Assets/Shared.fbx","Shared");
    static SnapshotAsset Root(int n,long id=long.MinValue,string path=null)
        =>new SnapshotAsset(G(n),id,path??("Assets/Prefab"+n+".prefab"),"Root"+n);
    static SnapshotAsset[] Roots()=>new[]{Root(2),Root(3)};
    static SnapshotCurve Row(string property,string[] codes,string path="Arm/Tip",string assembly="Game",string type="Example.Transform",string kind="Numeric",int flags=0)
        =>new SnapshotCurve(path,assembly,type,property,kind,flags,codes);
    static BindingSnapshot Make(IEnumerable<SnapshotCurve> rows,SnapshotAsset[] roots=null,SnapshotAsset clip=null,string editor=Editor)
        =>BindingSnapshots.Create(editor,clip??Clip(),roots??Roots(),rows);
    static void Check(bool yes,string why)
    {checks++;if(!yes)throw new Exception(why);}
    static void Refuses(Action action,string why)
    {
        checks++;
        try{action();}catch(FormatException){return;}
        throw new Exception("Accepted invalid input: "+why);
    }
    static void ScopeRefused(BindingSnapshot a,BindingSnapshot b,string why)
    {
        var c=BindingSnapshots.Compare(a,b);
        Check(!c.Comparable&&c.Count==0&&c.Unchanged==0&&!string.IsNullOrEmpty(c.Error),why);
    }
    static bool Missing(string s)=>s=="PATH_MISSING"||s=="COMPONENT_MISSING";
    static string Expected(string a,string b)
    {
        // Independent expected transition table by category, tested for every concrete pair.
        int x=a=="RESOLVED"?0:Missing(a)?1:2;
        int y=b=="RESOLVED"?0:Missing(b)?1:2;
        string[,] table={{"","RESOLUTION_LOST","RESOLUTION_UNCERTAIN"},
                         {"NOW_RESOLVED","MISSING_CHANGED","REVIEW_CHANGED"},
                         {"NOW_RESOLVED","MISSING_CHANGED","REVIEW_CHANGED"}};
        return a==b?"":table[x,y];
    }
    static void Main()
    {
        foreach(string a in Codes)foreach(string b in Codes)
        {
            var old=Make(new[]{Row("position",new[]{a,"SCOPE_REVIEW"})});
            var now=Make(new[]{Row("position",new[]{b,"SCOPE_REVIEW"})});
            var d=BindingSnapshots.Compare(old,now);
            string expected=Expected(a,b);
            Check(d.Comparable,"same scope");
            Check(d.Count==(expected==""?0:1),"transition count "+a+" "+b);
            Check(d.Unchanged==(a==b?2:1),"unchanged count");
            Check(d.UnchangedNonResolved==1+(a==b&&a!="RESOLVED"?1:0),"remaining problems not hidden");
            if(expected!="")
            {
                var c=d.At(0);
                Check(c.Change==expected&&c.Before==a&&c.After==b&&c.Root.Key==Roots()[0].Key,"transition identity");
            }
        }
        var original=Make(new[]{Row("P",new[]{"RESOLVED","PATH_MISSING"}),Row("Q",new[]{"NATIVE_REVIEW","RESOLVED"})});
        var swapped=Make(new[]{Row("Q",new[]{"RESOLVED","NATIVE_REVIEW"}),Row("P",new[]{"PATH_MISSING","RESOLVED"})},
            Roots().Reverse().ToArray());
        var canonical=BindingSnapshots.Write(original);
        Check(canonical==BindingSnapshots.Write(swapped),"stable root/row ordering and cell association");
        var again=BindingSnapshots.Read(canonical);
        Check(canonical==BindingSnapshots.Write(again),"exact canonical roundtrip");
        Check(canonical==BindingSnapshots.Write(BindingSnapshots.Read(canonical.Replace("\n","\r\n"))),"CRLF roundtrip");
        Check(canonical==BindingSnapshots.Write(BindingSnapshots.Read(canonical.TrimEnd('\n'))),"optional final newline");
        var renamed=Make(new[]{Row("P",new[]{"RESOLVED","PATH_MISSING"}),Row("Q",new[]{"NATIVE_REVIEW","RESOLVED"})},
            new[]{Root(2,path:"Assets/Folder/Renamed.prefab"),Root(3)},new SnapshotAsset(G(1),long.MaxValue,"Assets/Moved.fbx","New name"));
        var moved=BindingSnapshots.Compare(original,renamed);
        Check(moved.Comparable&&moved.Count==0&&moved.UnchangedNonResolved==2,"asset path/name move does not change identities");
        ScopeRefused(original,Make(new[]{Row("P",new[]{"RESOLVED","RESOLVED"})},clip:Clip(5)),"same GUID but changed imported local ID");
        ScopeRefused(original,Make(new[]{Row("P",new[]{"RESOLVED","RESOLVED"})},roots:new[]{Root(2,7),Root(3)}),"changed prefab local ID");
        ScopeRefused(original,Make(new[]{Row("P",new[]{"RESOLVED","RESOLVED"})},roots:new[]{Root(2),Root(4)}),"different prefab identity");
        ScopeRefused(original,Make(new[]{Row("P",new[]{"RESOLVED","RESOLVED"})},editor:"6000.6.8f1"),"different Editor");
        ScopeRefused(original,null,"missing current scan");
        var none=Make(Array.Empty<SnapshotCurve>());
        var removed=BindingSnapshots.Compare(original,none);
        Check(removed.Comparable&&removed.CountChange("CURVE_REMOVED")==4&&removed.CountChange("RESOLUTION_LOST")==0,"all curves removed, not inferred lost target");
        Check(BindingSnapshots.Compare(none,original).CountChange("CURVE_ADDED")==4,"added curves");
        Check(BindingSnapshots.Read(BindingSnapshots.Write(none)).CurveCount==0,"empty observation distinct");
        var diff=Make(new[]{Row("P",new[]{"RESOLVED","PATH_MISSING"},path:"Changed"),Row("Q",new[]{"NATIVE_REVIEW","RESOLVED"},assembly:"Other")});
        var d2=BindingSnapshots.Compare(original,diff);
        Check(d2.CountChange("CURVE_ADDED")==4&&d2.CountChange("CURVE_REMOVED")==4,"paths and full component identity are separate, no guessed rename");
        var distinct=Make(new[]{Row("P",new[]{"RESOLVED","RESOLVED"}),Row("P",new[]{"RESOLVED","RESOLVED"},type:"Other.Transform"),
            Row("P",new[]{"RESOLVED","RESOLVED"},flags:2),Row("P",new[]{"RESOLVED","RESOLVED"},kind:"Object reference",flags:1)});
        Check(distinct.CurveCount==4&&BindingSnapshots.Read(BindingSnapshots.Write(distinct)).CurveCount==4,"full namespace and mode identity");
        string unusual="Slash\\literal\\t\tName\r\nUnicode-ä-😀";
        var special=Make(new[]{Row("Prop"+unusual,new[]{"RESOLVED","PATH_MISSING"},path:unusual)});
        var special2=BindingSnapshots.Read(BindingSnapshots.Write(special));
        Check(special2.Curve(0).Path==unusual&&special2.Curve(0).Property=="Prop"+unusual,"escaped Unicode and literal backslashes");
        var oldCulture=CultureInfo.CurrentCulture;
        try{CultureInfo.CurrentCulture=CultureInfo.GetCultureInfo("de-DE");Check(BindingSnapshots.Write(original)==canonical,"culture-independent local IDs");}
        finally{CultureInfo.CurrentCulture=oldCulture;}
        Refuses(()=>Make(new[]{Row("P",new[]{"RESOLVED","RESOLVED"})},new[]{Root(2),Root(2,path:"Assets/Duplicate.prefab")}),"duplicate root identity");
        Refuses(()=>Make(new[]{Row("P",new[]{"RESOLVED","RESOLVED"}),Row("P",new[]{"PATH_MISSING","RESOLVED"})}),"duplicate curve");
        Refuses(()=>Make(new[]{Row("P",new[]{"RESOLVED"})}),"missing cell");
        Refuses(()=>Make(new[]{Row("P",new[]{"RESOLVED","invented"})}),"unknown cell");
        Refuses(()=>Make(new[]{Row("P",new[]{"RESOLVED","RESOLVED"},assembly:null)}),"missing full type identity");
        Refuses(()=>Make(new[]{Row("P",new[]{"RESOLVED","RESOLVED"},flags:8)}),"unknown mode flag");
        Refuses(()=>Make(new[]{Row("P",new[]{"RESOLVED","RESOLVED"},flags:1)}),"numeric row with object flag");
        Refuses(()=>Make(new[]{Row("P",new[]{"RESOLVED","RESOLVED"},kind:"Object reference")}),"object row without object flag");
        Refuses(()=>BindingSnapshots.Read(canonical.Replace("\tNumeric\t0\t","\tNumeric\t1\t")),"malformed imported mode identity");
        Refuses(()=>Make(new[]{Row("P",new[]{"RESOLVED","RESOLVED"},path:new string('a',513))}),"path limit");
        Refuses(()=>Make(new[]{Row("P",new[]{"RESOLVED","RESOLVED"},path:"x\u0000")}),"raw control");
        Refuses(()=>Make(new[]{Row("P",new[]{"RESOLVED","RESOLVED"},path:"\ud800")}),"invalid UTF-16");
        Refuses(()=>Make(Array.Empty<SnapshotCurve>(),new[]{Root(2,path:"Assets/../Bad.prefab"),Root(3)}),"noncanonical path");
        Refuses(()=>Make(Array.Empty<SnapshotCurve>(),new[]{Root(2,0),Root(3)}),"zero local ID");
        Refuses(()=>Make(Array.Empty<SnapshotCurve>(),new[]{Root(0),Root(3)}),"zero GUID");
        Refuses(()=>Make(Array.Empty<SnapshotCurve>(),new[]{Root(2)}),"one root");
        Refuses(()=>Make(Array.Empty<SnapshotCurve>(),Enumerable.Range(2,7).Select(n=>Root(n)).ToArray()),"too many roots");
        Refuses(()=>Make(Enumerable.Range(0,257).Select(i=>Row("P"+i,new[]{"RESOLVED","RESOLVED"}))),"too many curves");
        foreach(var bad in new[]{null,"","HPR_CLIP_BINDING_OBSERVATIONS\t2\n",
            canonical.Replace("\t1\n","\t9\n"),canonical.Replace("ROOTS\t2","ROOTS\t02"),
            canonical.Replace("ROOTS\t2","ROOTS\t7"),canonical.Replace("CURVES\t2","CURVES\t257"),
            canonical.Replace("CURVES\t2","CURVES\t1"),canonical+"EXTRA\n",
            canonical.Replace("NATIVE_REVIEW","NOT_A_STATE"),canonical.Replace("Arm/Tip","Arm\\qTip"),
            canonical.Replace("Arm/Tip","Arm\\"),
            canonical.Replace("CURVE\tArm/Tip","CURVE\r\tArm/Tip"),
            canonical.Replace("9223372036854775807","9223372036854775808"),
            canonical.Replace("-9223372036854775808","-9223372036854775809"),
            canonical.Replace("CURVE\t","CURVE\t\t"),canonical.Substring(0,canonical.Length/2),
            new string('x',BindingSnapshots.MaxText+1),new string('\n',5000)})
            Refuses(()=>BindingSnapshots.Read(bad),"malformed portable text");
        var six=Enumerable.Range(2,6).Select(n=>Root(n)).ToArray();
        var all=Enumerable.Range(0,256).Select(i=>Row("prop"+i,Enumerable.Repeat("RESOLVED",6).ToArray())).ToArray();
        var large=Make(all,six);var largeText=BindingSnapshots.Write(large);
        Check(BindingSnapshots.Read(largeText).CurveCount==256,"maximum bounded case");
        Check(BindingSnapshots.Compare(large,Make(Array.Empty<SnapshotCurve>(),six)).Count==1536,"maximum removed-cell count");
        var disjoint=Make(all.Select(c=>Row("new"+c.Property,Enumerable.Repeat("PATH_MISSING",6).ToArray())),six);
        Check(BindingSnapshots.Compare(large,disjoint).Count==3072,"maximum changed-cell union");
        var mutableCodes=new[]{"RESOLVED","PATH_MISSING"};var mutableRoots=Roots();
        var immutable=Make(new[]{Row("P",mutableCodes)},mutableRoots);
        string pinned=BindingSnapshots.Write(immutable);mutableCodes[0]="NATIVE_REVIEW";mutableRoots[0]=Root(9);
        Check(BindingSnapshots.Write(immutable)==pinned,"captured baseline immutable from caller arrays");
        Console.WriteLine("HPR_ACTUAL_PURE_BINDING_SNAPSHOT_CONTRACT_PASS checks="+checks+"; NO UNITY NATIVE CLAIM");
    }
}
