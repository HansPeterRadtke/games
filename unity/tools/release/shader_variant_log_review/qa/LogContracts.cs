using System;
using System.IO;
using System.Linq;
using System.Text;
using HPR.ShaderVariantLogReview;

public static class LogContracts
{
    static int count;
    static void Check(bool v, string name)
    { if (!v) throw new Exception("FAIL "+name); Console.WriteLine("PASS "+name); count++; }
    public static void Main(string[] args)
    {
        if(args.Length != 2) throw new ArgumentException("Example root and fresh private scratch required");
        string samples=Path.GetFullPath(args[0]), scratch=Path.GetFullPath(args[1]);
        if(Directory.Exists(scratch))throw new IOException("Refuse existing scratch");
        Directory.CreateDirectory(scratch);
        string a=Path.Combine(samples,"Earlier-example.txt"), b=Path.Combine(samples,"Current-example.txt");
        var old=HprMissingVariantLog.Scan(a); var now=HprMissingVariantLog.Scan(b);
        Check(!old.incomplete && old.distinctSignatures==2 && old.recognizedOccurrences==3,"earlier grouped ordered-set duplicate");
        Check(old.findings[0].occurrences==2 && old.findings[0].firstLine==2 && old.findings[0].lastLine==3,"first and last exact lines");
        Check(!now.incomplete && now.distinctSignatures==2 && now.recognizedOccurrences==2,"current distinct stages");
        var delta=HprMissingVariantLog.Compare(old,now);
        Check(delta.newSignatures==1 && delta.repeatedSignatures==1 && delta.notObservedAgain==1,"before after distinct exact signature sets");
        Check(delta.rows[0].signature.stage=="fragment" && delta.rows[0].change=="NEWLY_OBSERVED","stage not confused with pass");
        Check(delta.rows.Single(x=>x.change=="OBSERVED_IN_BOTH").baselineOccurrences==2,"repetition preserved");
        Check(delta.rows.Single(x=>x.change=="NOT_OBSERVED_AGAIN").signature.keywords=="","empty keyword set");
        Check(HprMissingVariantLog.Compare(old,old).reason.Contains("identical bytes"),"identical snapshot warning");
        string p=Path.Combine(scratch,"test.log");
        Func<string,VariantLogReport> scan=text=>{File.WriteAllText(p,text,new UTF8Encoding(false));return HprMissingVariantLog.Scan(p);};
        Check(scan("No errors in these unrelated logs\n").status=="NO_SUPPORTED_MISSING_MESSAGES_OBSERVED","no observation not compatibility pass");
        Check(scan("").incomplete,"empty log fails closed");
        Check(scan("Shader Foo, subshader 0, pass 1, stage vertex: variant A A not found").incomplete,"duplicate keyword malformed");
        Check(scan("Shader Foo, subshader 99999999999, pass 1, stage vertex: variant A not found").incomplete,"overflow refused");
        Check(scan("[timestamp] Shader Foo, subshader 0, pass 1, stage vertex: variant A not found").unclassifiedCandidates==1,"unsupported prefix visible");
        Check(scan("Shader Foo, subshader 0, pass 1, stage vertex: variant A-B not found").incomplete,"unsupported keyword");
        Check(scan("Shader Foo, subshader 0, pass 1, stage vertex: variant A not found.").status=="MISSING_VARIANTS_OBSERVED","terminal punctuation is accepted");
        Check(scan("Shader Foo, subshader 0, pass 1, stage vertex: variant A. not found").incomplete,"keyword punctuation remains unsupported");
        Check(scan("Shader Foo, subshader 0, pass 1, stage vertex: variant <no keywords> not found\nShader Foo, subshader 0, pass 2, stage vertex: variant <no keywords> not found").distinctSignatures==2,"pass index preserved");
        Check(scan("Shader Foo, subshader 0, pass 1, stage vertex: variant A not found\nShader foo, subshader 0, pass 1, stage vertex: variant A not found").distinctSignatures==2,"shader name case preserved");
        Check(scan("Shader Foo, subshader 0, pass 1, stage vertex: variant A not found\nShader Foo, subshader 0, pass 1, stage vertex: variant a not found").distinctSignatures==2,"keyword case preserved");
        Check(scan(new string('x',8193)).incomplete,"overlong line");
        File.WriteAllBytes(p,new byte[]{0xff,0xff});Check(HprMissingVariantLog.Scan(p).incomplete,"invalid UTF8");
        Check(scan("a\0b").incomplete,"binary NUL");
        File.WriteAllText(p,"Shader Foo, subshader 0, pass 1, stage vertex: variant A not found");
        Check(HprMissingVariantLog.Scan(p,()=>true).incomplete,"cancellation");
        Check(HprMissingVariantLog.Scan(Path.Combine(scratch,"missing.log")).incomplete,"missing file");
        using(var f=new FileStream(p,FileMode.Create))f.SetLength(HprMissingVariantLog.MaxBytes+1L);
        Check(HprMissingVariantLog.Scan(p).incomplete,"byte cap");
        Check(scan(string.Concat(Enumerable.Repeat("x\n",HprMissingVariantLog.MaxLines+1))).incomplete,"line cap");
        Check(scan(string.Join("\n",Enumerable.Range(0,HprMissingVariantLog.MaxSignatures+1).Select(i=>"Shader S"+i+", subshader 0, pass 0, stage vertex: variant X not found"))).incomplete,"signature cap");
        Check(HprMissingVariantLog.Compare(old,HprMissingVariantLog.Scan("relative.log")).incomplete,"incomplete comparison blocked");
        string project=Path.Combine(scratch,"project");Directory.CreateDirectory(project);
        string report=Path.Combine(scratch,"report.json");HprMissingVariantLog.ExportNew("{\"ok\":true}",report,project);
        Check(File.ReadAllText(report)=="{\"ok\":true}","export exact new bytes");
        bool reject=false;try{HprMissingVariantLog.ExportNew("overwrite",report,project);}catch(IOException){reject=true;}
        Check(reject && File.ReadAllText(report)=="{\"ok\":true}","no overwrite");
        reject=false;try{HprMissingVariantLog.ExportNew("unsafe",Path.Combine(project,"report.json"),project);}catch(IOException){reject=true;}
        Check(reject && !File.Exists(Path.Combine(project,"report.json")),"no write into project");
        // Test actual Linux symlink rejection without assuming a symlink is a regular file.
        string linked=Path.Combine(scratch,"linked.log");
        File.CreateSymbolicLink(linked,a);
        Check(HprMissingVariantLog.Scan(linked).incomplete,"linked input rejected");
        string alias=Path.Combine(scratch,"alias");Directory.CreateSymbolicLink(alias,project);
        reject=false;try{HprMissingVariantLog.ExportNew("unsafe",Path.Combine(alias,"report.json"),project);}catch(IOException){reject=true;}
        Check(reject && !File.Exists(Path.Combine(project,"report.json")),"linked output directory rejected");
        Console.WriteLine("HPR_LOG_CONTRACTS_PASS "+count);
    }
}
