using System;
using System.Linq;
using HPR.SampleCopyReview;
static class MatchContracts
{
    static int checks;
    static void Check(bool v,string reason){if(!v)throw new Exception(reason);checks++;}
    static SampleAssetIdentity A(string path,string type)=>new SampleAssetIdentity{path=path,type=type};
    static void Main()
    {
        const string root="Assets/Samples/P/0.1.0/Demo", target="Packages/com.hpr.example/Demo/Repair.asset", type="AbilityData@HPR";
        var locals=new[]{A(root+"/Repair.asset",type),A(root+"/Nested/Repair.asset",type),
            A(root+"/WrongType/Repair.asset","EffectData@HPR"),A(root+"/repair.asset",type),
            A(root+"Other/Repair.asset",type),A("Assets/Other/Repair.asset",type),
            A(root+"/Repair.asset",type),A(root+"/Other.asset",type),null};
        var actual=SampleCopyMatch.Candidates(target,type,root,locals);
        Check(actual.Length==2,"two exact same-name/type candidates");
        Check(actual.SequenceEqual(new[]{root+"/Nested/Repair.asset",root+"/Repair.asset"}),"deterministic path order and deduplication");
        Check(SampleCopyMatch.Candidates(target,"Unknown",root,locals).Length==0,"wrong type excluded");
        Check(SampleCopyMatch.Candidates(target,type,"Assets/No",locals).Length==0,"wrong folder excluded");
        Check(SampleCopyMatch.Candidates("Packages/com.hpr.example/Demo/repair.asset",type,root,locals).Length==1,"case-exact filename");
        Check(SampleCopyMatch.Candidates("Packages/com.hpr.example/Demo/Repair.cs",type,root,locals).Length==0,"scripts excluded");
        Check(!SampleCopyMatch.Eligible("Assets/Test.asmdef"),"assembly definitions excluded");
        Check(!SampleCopyMatch.Eligible("Assets/Test.dll"),"assemblies excluded");
        Check(!SampleCopyMatch.Eligible("Assets/Test.meta"),"metadata excluded");
        Check(!SampleCopyMatch.Eligible("Assets/README.md"),"docs excluded");
        Check(!SampleCopyMatch.Eligible(null),"null excluded");
        Check(SampleCopyMatch.Eligible("Assets/Thing.PREFAB"),"asset extension recognized regardless of case");
        Check(SampleCopyMatch.IsBelow(root+"/Repair.asset",root),"proper child");
        Check(!SampleCopyMatch.IsBelow(root,root),"folder itself not child");
        Check(!SampleCopyMatch.IsBelow(root+"Other/Repair.asset",root),"prefix sibling excluded");
        Check(!SampleCopyMatch.IsBelow("Packages/com.hpr.example.extra/A.asset","Packages/com.hpr.example"),"package name prefix excluded");
        Check(SampleCopyMatch.Key("Assets/a.asset",null)==null,"unknown type excluded");
        Check(SampleCopyMatch.Candidates(target,type,root,Array.Empty<SampleAssetIdentity>()).Length==0,"empty inventory");
        Console.WriteLine("SAMPLE_COPY_MATCH_CONTRACTS_PASS "+checks);
    }
}
