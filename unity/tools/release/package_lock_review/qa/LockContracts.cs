// Private executable tests of exact vendor core and file reader.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using HPR.PackageLockReview;
static class LockContracts
{
    static int checks;
    static void Check(bool ok,string why){checks++;if(!ok)throw new Exception(why);}
    static void Refuses(Action f,string why){checks++;try{f();}catch(FormatException){return;}throw new Exception("Invalid accepted "+why);}
    static bool Has(List<Finding> f,string n,string c)=>f.Any(x=>x.Name==n&&x.Code==c);
    const string A="com.example.a",B="com.example.b",C="com.example.c",G="com.example.git",E="com.example.embedded";
    const string Secret="private-token-avoid-disclosure";
    static string M(string pairs,string settings="")=>"{\"dependencies\":{"+pairs+"}"+settings+"}";
    static string Req(string k,string v)=>"\""+k+"\":\""+v+"\"";
    static string Entry(string k,string version,string source,int depth,string deps="",string extra="")
       =>"\""+k+"\":{\"version\":\""+version+"\",\"source\":\""+source+"\",\"depth\":"+depth+",\"dependencies\":{"+deps+"}"+extra+"}";
    static SavedPair Parse(string m,string l)=>LockReview.Parse(M(m),M(l));
    static void Main(string[] args)
    {
        if(args.Length==2&&args[0]=="--inspect")
        {
            Dictionary<string,string> i;var p=SavedPackageFiles.Read(args[1],out i);
            Console.WriteLine(LockReview.Summary(p,LockReview.Inspect(p,i),"Saved lock review"));return;
        }
        if(args.Length==3&&args[0]=="--compare")
        {
            Dictionary<string,string> i;var a=SavedPackageFiles.Read(args[1],out i);var b=SavedPackageFiles.Read(args[2],out i);
            Console.WriteLine(LockReview.Summary(b,LockReview.Compare(a,b),"Saved lock comparison"));return;
        }
        Check(args.Length==1,"one private scratch path required");
        string scratch=args[0];
        var p0=Parse(Req(A,"1.0.0"),Entry(A,"1.0.0","registry",0,Req(B,"1.0.0"))+","+Entry(B,"1.2.0","registry",1));
        Check(p0.DirectCount==1&&p0.LockCount==2,"valid graph");
        Check(LockReview.Inspect(p0).Count==0,"transitive upgrade is valid observation");
        var cyc=Parse(Req(A,"1.0.0")+","+Req(B,"1.0.0"),Entry(A,"1.0.0","registry",0,Req(B,"1.0.0"))+","+Entry(B,"1.0.0","registry",1,Req(A,"1.0.0")));
        var cycFindings=LockReview.Inspect(cyc);
        Check(Has(cycFindings,A,"DEPENDENCY_CYCLE_REVIEW")||Has(cycFindings,B,"DEPENDENCY_CYCLE_REVIEW"),"dependency cycle is surfaced as review");
        Check(cycFindings.Count(x=>x.Code=="DEPENDENCY_CYCLE_REVIEW")==1,"one cycle produces one bounded review finding");
        var p1=Parse(Req(A,"1.0.0")+","+Req(C,"1.0.0"),Entry(A,"1.1.0","registry",0,Req(B,"1.0.0")));
        var f=LockReview.Inspect(p1);
        Check(Has(f,A,"REQUEST_DIFFERS")&&Has(f,C,"DIRECT_NOT_IN_LOCK")&&Has(f,A,"EDGE_NOT_IN_LOCK"),"exact three separate observations");
        Check(f.Count==3,"no false resolution certification");
        var d=LockReview.Compare(p0,p1);
        Check(Has(d,C,"REQUEST_ADDED")&&Has(d,B,"LOCK_REMOVED")&&Has(d,A,"LOCK_CHANGED")&&d.Count==3,"delta");
        Check(LockReview.Compare(p1,p0).Count==3,"reverse delta");
        Check(LockReview.Compare(p0,p0).Count==0,"same snapshot");
        var locked=Entry(G,"https://"+Secret+"@example.invalid/a.git","git",0,"",",\"hash\":\""+new string('a',40)+"\"");
        var g=Parse(Req(G,"https://"+Secret+"@example.invalid/a.git"),locked);
        Check(LockReview.Inspect(g).Count==0,"valid full git pin");
        var g2=Parse(Req(G,"https://"+Secret+"@example.invalid/a.git"),locked.Replace(new string('a',40),new string('b',40)));
        d=LockReview.Compare(g,g2);Check(Has(d,G,"LOCK_CHANGED")&&d[0].Detail.Contains("recorded hash"),"changed git revision");
        Check(!LockReview.Summary(g2,d,"Saved lock comparison").Contains(Secret),"credential never in output");
        Check(!LockReview.Summary(g2,d,"Saved lock comparison").Contains(new string('b',40)),"hash redacted");
        var nohash=Parse(Req(G,"git+https://example.invalid/a"),Entry(G,"git+https://example.invalid/a","git",0));
        Check(Has(LockReview.Inspect(nohash),G,"GIT_HASH_REVIEW"),"unrecorded git hash");
        var em=Parse("",Entry(E,"file:"+E,"embedded",0));
        Check(em.DirectCount==0&&em.LockCount==1&&Has(LockReview.Inspect(em),E,"MUTABLE_OR_LOCAL_SOURCE"),"embedded not a direct request");
        foreach(var state in new[]{"ordinary","absent","linked","unknown","non-directory"})
        {
            var inv=new Dictionary<string,string>{{E,state}};var rows=LockReview.Inspect(em,inv);
            Check(rows.Count==(state=="ordinary"?1:2),"embedded observation "+state);
            Check(Has(rows,E,"EMBEDDED_PATH_NOT_OBSERVED")== (state=="absent"),"absent distinct");
            Check(Has(rows,E,"EMBEDDED_PATH_REVIEW")== (state!="ordinary"&&state!="absent"),"unknown distinct");
        }
        var config1=LockReview.Parse(M("",",\"enableLockFile\":false,\"resolutionStrategy\":\"highest\",\"scopedRegistries\":[{\"name\":\"local\",\"url\":\"https://"+Secret+"@a.invalid\",\"scopes\":[\"com.example\"]}]"),M(""));
        var config2=LockReview.Parse(M("",",\"scopedRegistries\":[{\"name\":\"local\",\"url\":\"https://"+Secret+"@b.invalid\",\"scopes\":[\"com.example\"]}]"),M(""));
        Check(Has(LockReview.Inspect(config1),"(project)","LOCK_DISABLED"),"disabled lock separate");
        d=LockReview.Compare(config1,config2);
        Check(d.Count==3&&Has(d,"(project)","REGISTRY_ROUTING_CHANGED"),"configuration drift");
        Check(!LockReview.Summary(config2,d,"Saved lock comparison").Contains(Secret),"routing redacted");
        Check(Has(LockReview.Inspect(Parse("",Entry(A,"1.0","future-source",0))),A,"SOURCE_REVIEW"),"unknown source review");
        Check(Has(LockReview.Inspect(Parse(Req(A,"1"),Entry(A,"1","registry",1))),A,"DIRECT_DEPTH_REVIEW"),"depth review");
        Check(LockReview.Compare(Parse(Req(A,"1"),Entry(A,"1","registry",0,Req(B,"1"))+","+Entry(B,"1","builtin",1)),
            Parse(Req(A,"1"),Entry(B,"1","builtin",1)+","+Entry(A,"1","registry",0,Req(B,"1")))).Count==0,"order invariant");
        foreach(string text in new[]{null,"","[]","{}","{\"dependencies\":null}","{\"dependencies\":[]}",
            M(Req(A,"1")+","+Req(A,"2")),M(Req("com.example/../x","1")),M(Req("com.example.x\\n","1")),M(Req("com.example.\u0001","1")),
            M(Req(A,"1"))+" trailing",M(Req(A,"1"))+"{}",M(Req(A,"1")) .Replace("\"1\"","01"),
            M(Req(A,"1")).Replace("\"1\"","1."),M(Req(A,"1")).Replace("\"1\"","1e+"),
            M(Req(A,"1")).Replace("\"1\"","\"\\q\""),M(Req(A,"1")).Replace("\"1\"","\"\\ud800\""),
            M(Req(A,"1")).Replace("\"1\"","\"\\u0000\""),M(Req(A,"1")).Replace("\"1\"","true"),
            M(Req(A,new string('x',8193))),new string(' ',1048577),
            "{\"dependencies\":{},\"extra\":"+new string('[',40)+"0"+new string(']',40)+"}"})
            Refuses(()=>LockReview.Parse(text,M("")),"bad manifest");
        foreach(var bad in new[]{Entry(A,"1","registry",-1),Entry(A,"1","registry",513),
            Entry(A,"1","registry",0).Replace("\"depth\":0","\"depth\":0.0"),
            Entry(A,"1","registry",0).Replace("\"dependencies\":{}","\"dependencies\":[]"),
            Entry(A,"1","registry",0).Replace("\"source\":\"registry\"","\"source\":null"),
            Entry(A,"1","registry",0)+","+Entry(A,"1","registry",0)})
            Refuses(()=>Parse("",bad),"bad lock");
        Refuses(()=>LockReview.Parse(M("",",\"enableLockFile\":\"false\""),M("")),"invalid setting type");
        Refuses(()=>LockReview.Parse(M("",",\"scopedRegistries\":{}"),M("")),"invalid routing");
        string many=string.Join(",",Enumerable.Range(0,513).Select(i=>Req("com.example.p"+i,"1")));
        Refuses(()=>Parse(many,""),"node cap");
        string edge=string.Join(",",Enumerable.Range(0,256).Select(i=>Req("com.example.p"+i,"1")));
        string edges=string.Join(",",Enumerable.Range(0,33).Select(i=>Entry("com.example.x"+i,"1","registry",0,edge)));
        Refuses(()=>Parse("",edges),"edge cap");
        var unicode=LockReview.Parse("\ufeff"+M(Req(A,"https://example.invalid/ä.git")),M(Entry(A,"https://example.invalid/ä.git","git",0)));
        Check(unicode.DirectCount==1,"UTF8 BOM and unicode values");
        var dir=Path.Combine(scratch,"file-tests");Directory.CreateDirectory(dir);
        var manifest=Path.Combine(dir,"manifest.json");var lockfile=Path.Combine(dir,"packages-lock.json");
        File.WriteAllText(manifest,M(""),new UTF8Encoding(false));File.WriteAllText(lockfile,M(Entry(E,"file:"+E,"embedded",0)),new UTF8Encoding(false));
        byte[] bm=File.ReadAllBytes(manifest),bl=File.ReadAllBytes(lockfile);
        Dictionary<string,string> inv2;var fp=SavedPackageFiles.Read(dir,out inv2);
        Check(inv2[E]=="absent","actual absent conventional path");
        Directory.CreateDirectory(Path.Combine(dir,E));fp=SavedPackageFiles.Read(dir,out inv2);
        Check(inv2[E]=="ordinary","actual ordinary conventional directory");
        Directory.Delete(Path.Combine(dir,E));
        Directory.CreateSymbolicLink(Path.Combine(dir,E),dir);
        fp=SavedPackageFiles.Read(dir,out inv2);Check(inv2[E]=="linked","actual link not followed");
        Check(bm.SequenceEqual(File.ReadAllBytes(manifest))&&bl.SequenceEqual(File.ReadAllBytes(lockfile)),"saved input bytes unchanged");
        // The links and fixtures are owned private scratch, cleanup outside test.
        var linked=Path.Combine(scratch,"linked-packages");
        Directory.CreateSymbolicLink(linked,dir);
        bool refused=false;try{SavedPackageFiles.Read(linked,out inv2);}catch(IOException){refused=true;}
        Check(refused,"linked input folder refused");
        File.Move(manifest,manifest+".original");File.CreateSymbolicLink(manifest,manifest+".original");
        refused=false;try{SavedPackageFiles.Read(dir,out inv2);}catch(IOException){refused=true;}
        Check(refused,"linked input file refused");
        File.Delete(manifest);File.Move(manifest+".original",manifest);
        File.WriteAllBytes(manifest,new byte[]{0xff,0xff});
        refused=false;try{SavedPackageFiles.Read(dir,out inv2);}catch(DecoderFallbackException){refused=true;}
        Check(refused,"invalid UTF8 refused");
        File.WriteAllBytes(manifest,new byte[0]);
        refused=false;try{SavedPackageFiles.Read(dir,out inv2);}catch(IOException){refused=true;}
        Check(refused,"empty file refused before opening");
        File.WriteAllBytes(manifest,new byte[1048577]);
        refused=false;try{SavedPackageFiles.Read(dir,out inv2);}catch(IOException){refused=true;}
        Check(refused,"oversized file refused before opening");
        File.WriteAllBytes(manifest,bm);
        Check(bm.SequenceEqual(File.ReadAllBytes(manifest))&&bl.SequenceEqual(File.ReadAllBytes(lockfile)),"private test restoration exact");
        // Observe actual package.json identity, including nonconventional folders.
        var edir=Path.Combine(scratch,"embedded-tests");Directory.CreateDirectory(edir);
        var emani=Path.Combine(edir,"manifest.json");var elock=Path.Combine(edir,"packages-lock.json");
        File.WriteAllText(emani,M(Req(E,"1.0.0")));
        File.WriteAllText(elock,M(Entry(E,"file:"+E,"embedded",0,Req(B,"1.0.0"))+","+Entry(B,"1.0.0","registry",1)));
        var alternate=Path.Combine(edir,"custom-folder");Directory.CreateDirectory(alternate);
        var embeddedFile=Path.Combine(alternate,"package.json");
        Func<string,string,string> EmbeddedText=(version,dep)=>"{\"name\":\""+E+"\",\"version\":\""+version+"\",\"dependencies\":{"+Req(B,dep)+"}}";
        File.WriteAllText(embeddedFile,EmbeddedText("1.0.0","1.0.0"));
        var oldPair=SavedPackageFiles.Read(edir,out inv2);
        var found=LockReview.Inspect(oldPair,inv2);
        Check(oldPair.Embedded.Complete&&oldPair.Embedded.Unique.Count==1,"complete actual manifest inventory");
        Check(Has(found,E,"EMBEDDED_ALTERNATE_DIRECTORY"),"alternate folder identity found");
        Check(!Has(found,E,"EMBEDDED_PATH_NOT_OBSERVED"),"no misleading absence");
        Check(!Has(found,E,"EMBEDDED_DEPENDENCIES_CHANGED"),"matching dependency map");
        File.WriteAllText(embeddedFile,EmbeddedText("2.0.0","2.0.0"));
        var newPair=SavedPackageFiles.Read(edir,out inv2);
        found=LockReview.Inspect(newPair,inv2);
        Check(Has(found,E,"EMBEDDED_DEPENDENCIES_CHANGED")&&Has(found,E,"EMBEDDED_OVERRIDES_REQUEST"),"mutable package declared change");
        var delta=LockReview.Compare(oldPair,newPair);
        Check(delta.Count==1&&Has(delta,E,"EMBEDDED_MANIFEST_CHANGED"),"unchanged lock, changed embedded manifest");
        Check(delta[0].Detail.Contains("declared version")&&delta[0].Detail.Contains("declared dependency map"),"typed delta");
        var dup=Path.Combine(edir,E);Directory.CreateDirectory(dup);
        File.WriteAllText(Path.Combine(dup,"package.json"),EmbeddedText("2.0.0","2.0.0"));
        var duplicatePair=SavedPackageFiles.Read(edir,out inv2);
        found=LockReview.Inspect(duplicatePair,inv2);
        Check(!duplicatePair.Embedded.Complete&&duplicatePair.Embedded.Ambiguous.Contains(E)&&!duplicatePair.Embedded.Unique.ContainsKey(E),"duplicate identity not arbitrarily selected");
        Check(Has(found,E,"EMBEDDED_IDENTITY_AMBIGUOUS"),"duplicate observation");
        delta=LockReview.Compare(newPair,duplicatePair);
        Check(Has(delta,"(project)","EMBEDDED_COMPARISON_REVIEW")&&!Has(delta,E,"EMBEDDED_MANIFEST_REMOVED"),"incomplete comparison no removal");
        File.Delete(Path.Combine(dup,"package.json"));
        Directory.Delete(dup);
        File.WriteAllText(embeddedFile,"not JSON");
        var badPair=SavedPackageFiles.Read(edir,out inv2);
        Check(!badPair.Embedded.Complete&&badPair.Embedded.Unique.Count==0,"malformed inventory incomplete");
        Check(Has(LockReview.Inspect(badPair,inv2),"(project)","EMBEDDED_INVENTORY_REVIEW"),"malformed inventory warning");
        File.Delete(embeddedFile);Directory.Delete(alternate);
        var absentPair=SavedPackageFiles.Read(edir,out inv2);
        Check(absentPair.Embedded.Complete&&Has(LockReview.Compare(newPair,absentPair),E,"EMBEDDED_MANIFEST_REMOVED"),"complete observed removal");
        Directory.CreateDirectory(dup);File.WriteAllText(Path.Combine(dup,"package.json"),"{\"name\":\""+A+"\",\"version\":\"1.0.0\"}");
        var wrongPair=SavedPackageFiles.Read(edir,out inv2);
        found=LockReview.Inspect(wrongPair,inv2);
        Check(Has(found,E,"EMBEDDED_MANIFEST_NOT_OBSERVED")&&Has(found,A,"EMBEDDED_NOT_IN_LOCK"),"folder name is not package identity");
        File.WriteAllText(Path.Combine(dup,"package.json"),EmbeddedText("1.0.0","1.0.0"));
        File.WriteAllText(elock,M(Entry(E,"1.0.0","registry",0,Req(B,"1.0.0"))+","+Entry(B,"1.0.0","registry",1)));
        var overridePair=SavedPackageFiles.Read(edir,out inv2);
        Check(Has(LockReview.Inspect(overridePair,inv2),E,"EMBEDDED_SOURCE_DIFFERS"),"embedded source differs from stale registry record");
        var link2=Path.Combine(edir,"linked-alternate");Directory.CreateSymbolicLink(link2,dup);
        var linkedPair=SavedPackageFiles.Read(edir,out inv2);
        Check(!linkedPair.Embedded.Complete&&linkedPair.Embedded.Unique.Count==1,"link not followed or counted duplicate");
        Check(Has(LockReview.Inspect(linkedPair,inv2),"(project)","EMBEDDED_INVENTORY_REVIEW"),"linked inventory warning");
        Check(!Has(LockReview.Compare(overridePair,linkedPair),E,"EMBEDDED_MANIFEST_REMOVED"),"unknown links not removal");
        // A byte-only edit is significant even if the visible comparison is unchanged.
        var captured=SavedPackageFiles.Read(edir,out inv2);
        var unchanged=SavedPackageFiles.Read(edir,out inv2);
        Check(SavedPackageFiles.SameCapture(captured,unchanged),"same exact saved inputs");
        File.AppendAllText(emani,"\n");
        var whitespace=SavedPackageFiles.Read(edir,out inv2);
        Check(LockReview.Compare(captured,whitespace).Count==1&&
              !SavedPackageFiles.SameCapture(captured,whitespace),"byte-only manifest change invalidates capture");
        Check(!SavedPackageFiles.SameCapture(captured,Parse("","")),"parser-only pair has no saved identity");
        File.AppendAllText(Path.Combine(dup,"package.json"),"\n");
        var embeddedWhitespace=SavedPackageFiles.Read(edir,out inv2);
        Check(!SavedPackageFiles.SameCapture(whitespace,embeddedWhitespace),"embedded bytes included in capture identity");
        File.AppendAllText(elock,"\n");
        var lockWhitespace=SavedPackageFiles.Read(edir,out inv2);
        Check(!SavedPackageFiles.SameCapture(embeddedWhitespace,lockWhitespace),"lock bytes included in identity");
        Check(!LockReview.Summary(lockWhitespace,LockReview.Inspect(lockWhitespace,inv2),"Saved lock review").Contains(lockWhitespace.CaptureIdentity),"capture digest not disclosed");
        Console.WriteLine("HPR_ACTUAL_PURE_PACKAGE_LOCK_CONTRACT_PASS checks="+checks);
    }
}
