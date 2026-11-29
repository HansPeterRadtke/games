// Original private executable tests over real, isolated Git repositories.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
using HPR.GitAssetIdentity;
public static class ContractTests
{
    const string G1="11111111111111111111111111111111";
    const string G2="22222222222222222222222222222222";
    const string G3="33333333333333333333333333333333";
    static int checks;
    static void Check(bool ok,string why)
    {if(!ok)throw new InvalidOperationException("HPR_GIT_IDENTITY_QA_FAILED "+why);checks++;}
    static void Git(string root,string args)
    {
        var i=new ProcessStartInfo("git",args){WorkingDirectory=root,
            UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true};
        using(var p=Process.Start(i))
        {
            var stdout=p.StandardOutput.ReadToEnd();var stderr=p.StandardError.ReadToEnd();
            p.WaitForExit();
            if(p.ExitCode!=0)throw new IOException(args+" fixture Git command failed: "+stderr);
        }
    }
    static void Put(string root,string relative,string text)
    {
        string p=Path.Combine(root,relative);Directory.CreateDirectory(Path.GetDirectoryName(p));
        File.WriteAllText(p,text);
    }
    static string Meta(string guid,string extra="")=>"fileFormatVersion: 2\nguid: "+guid+"\n"+extra;
    static void Asset(string root,string path,string guid)
    {Put(root,path,"example saved source");Put(root,path+".meta",Meta(guid));}
    static string Fixture(string parent,string name,string format="sha1")
    {
        string root=Path.Combine(parent,name);Directory.CreateDirectory(root);
        Git(root,"init -q --object-format="+format);
        Git(root,"config user.name PrivateQA");Git(root,"config user.email qa@localhost");
        Git(root,"config core.autocrlf false");Git(root,"config commit.gpgsign false");
        Asset(root,"Assets/Player.prefab",G1);
        Git(root,"add -- Assets");Git(root,"commit -q -m baseline");
        return root;
    }
    static bool Has(HprGitIdentityReport r,string code,string path=null)=>
        r.findings.Any(x=>x.code==code&&(path==null||x.path==path));
    static void Show(HprGitIdentityReport r)
    {Console.WriteLine(r.status+" "+r.reason+" "+string.Join(",",r.findings.Select(x=>x.code+":"+x.path)));}
    public static void Main()
    {
        string parent=Path.Combine("/data/tmp","hpr-git-identity-test-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(parent);
        try
        {
            string root=Fixture(parent,"clean");
            var r=HprGitAssetIdentityAudit.Run(root);Show(r);
            Check(r.status=="CLEAR_WITH_LIMITS"&&r.workingMetadata==1&&r.blobReads==0,"clean committed Git fixture");
            byte[] index=File.ReadAllBytes(Path.Combine(root,".git/index"));
            byte[] original=File.ReadAllBytes(Path.Combine(root,"Assets/Player.prefab.meta"));
            Put(root,"Assets/Player.prefab.meta",Meta(G2));
            r=HprGitAssetIdentityAudit.Run(root);Show(r);
            Check(r.status=="ISSUES_FOUND"&&Has(r,"WORKING_GUID_DIFFERS_FROM_HEAD","Assets/Player.prefab.meta")&&
                Has(r,"WORKING_GUID_DIFFERS_FROM_INDEX","Assets/Player.prefab.meta")&&r.blobReads==1,
                "local-only GUID drift proven against HEAD and staged identity");
            Check(File.ReadAllBytes(Path.Combine(root,".git/index")).SequenceEqual(index),"audit does not mutate Git index");
            Check(File.ReadAllText(Path.Combine(root,"Assets/Player.prefab.meta"))==Meta(G2),"audit does not rewrite local metadata");
            Git(root,"add -- Assets/Player.prefab.meta");
            r=HprGitAssetIdentityAudit.Run(root);
            Check(Has(r,"STAGED_GUID_DIFFERS_FROM_HEAD")&&Has(r,"WORKING_GUID_DIFFERS_FROM_HEAD")&&
                !Has(r,"WORKING_GUID_DIFFERS_FROM_INDEX"),"staged GUID drift distinct from working-only drift");
            Put(root,"Assets/Player.prefab.meta",Meta(G3));
            r=HprGitAssetIdentityAudit.Run(root);
            Check(Has(r,"STAGED_GUID_DIFFERS_FROM_HEAD")&&Has(r,"WORKING_GUID_DIFFERS_FROM_INDEX")&&
                Has(r,"WORKING_GUID_DIFFERS_FROM_HEAD"),"three distinct identities retained");
            Git(root,"restore --staged -- Assets/Player.prefab.meta");
            File.WriteAllBytes(Path.Combine(root,"Assets/Player.prefab.meta"),original);
            Put(root,"Assets/Player.prefab.meta",Meta(G1).Replace("\n","\r\n"));
            r=HprGitAssetIdentityAudit.Run(root);
            Check(r.status=="CLEAR_WITH_LIMITS","line-ending-only change is not an identity risk");
            Put(root,"Assets/Player.prefab.meta",Meta(G1,"userData: changed\n"));
            r=HprGitAssetIdentityAudit.Run(root);
            Check(r.status=="REVIEW_REQUIRED"&&Has(r,"META_SETTINGS_DIFFER"),"same GUID changed metadata is review, not GUID drift");
            File.WriteAllBytes(Path.Combine(root,"Assets/Player.prefab.meta"),original);
            Asset(root,"Assets/Untracked copy.prefab",G1);
            r=HprGitAssetIdentityAudit.Run(root);
            Check(Has(r,"DUPLICATE_WORKING_GUID")&&Has(r,"META_NOT_IN_INDEX")&&Has(r,"ASSET_NOT_IN_INDEX"),"duplicate local GUID and untracked pair");
            File.Delete(Path.Combine(root,"Assets/Untracked copy.prefab"));
            File.Delete(Path.Combine(root,"Assets/Untracked copy.prefab.meta"));
            Put(root,"Assets/NoMeta.txt","test");Git(root,"add -- Assets/NoMeta.txt");
            r=HprGitAssetIdentityAudit.Run(root);
            Check(Has(r,"INDEX_ASSET_META_MISSING")&&Has(r,"WORKING_ASSET_META_MISSING"),"missing staged and local metadata partner");
            Git(root,"commit -q -m missing-meta");
            r=HprGitAssetIdentityAudit.Run(root);
            Check(Has(r,"HEAD_ASSET_META_MISSING"),"missing committed metadata partner");
            root=Fixture(parent,"ignored");
            Put(root,".gitignore","Assets/Ignored.txt.meta\n");
            Asset(root,"Assets/Ignored.txt",G2);Git(root,"add -- Assets/Ignored.txt");
            r=HprGitAssetIdentityAudit.Run(root);
            Check(Has(r,"INDEX_ASSET_META_MISSING","Assets/Ignored.txt")&&Has(r,"META_NOT_IN_INDEX","Assets/Ignored.txt.meta"),"ignored meta cannot hide from disk comparison");
            root=Fixture(parent,"case");
            Directory.CreateDirectory(Path.Combine(root,"Assets/Foo"));
            Directory.CreateDirectory(Path.Combine(root,"Assets/foo"));
            Put(root,"Assets/Foo.meta",Meta(G2));Put(root,"Assets/foo.meta",Meta(G3));
            r=HprGitAssetIdentityAudit.Run(root);
            Check(Has(r,"CASE_COLLISION"),"case-insensitive directory collision");
            root=Fixture(parent,"missing");
            File.Delete(Path.Combine(root,"Assets/Player.prefab.meta"));
            r=HprGitAssetIdentityAudit.Run(root);
            Check(Has(r,"INDEX_META_MISSING_LOCALLY")&&Has(r,"WORKING_ASSET_META_MISSING"),"missing saved metadata cannot pass");
            Put(root,"Assets/Player.prefab.meta",Meta(G1)+Meta(G2));
            r=HprGitAssetIdentityAudit.Run(root);
            Check(Has(r,"INVALID_META_GUID"),"duplicate guid lines in same metadata rejected");
            root=Fixture(parent,"linked");
            Directory.CreateSymbolicLink(Path.Combine(root,"Assets/Link"),parent);
            r=HprGitAssetIdentityAudit.Run(root);
            Check(r.status=="INCOMPLETE"&&Has(r,"LINKED_WORKING_ENTRY"),"link not followed or silently cleared");
            Directory.Delete(Path.Combine(root,"Assets/Link"));
            root=Fixture(parent,"deleted-asset");
            File.Delete(Path.Combine(root,"Assets/Player.prefab"));
            r=HprGitAssetIdentityAudit.Run(root);
            Check(Has(r,"INDEX_ASSET_MISSING_LOCALLY")&&Has(r,"META_WITHOUT_WORKING_PARTNER"),"missing indexed payload not falsely clear");
            root=Fixture(parent,"committed-duplicates");
            Asset(root,"Assets/Other.prefab",G1);
            Git(root,"add -- Assets");Git(root,"commit -q -m duplicate");
            Put(root,"Assets/Other.prefab.meta",Meta(G2));Git(root,"add -- Assets/Other.prefab.meta");
            r=HprGitAssetIdentityAudit.Run(root);
            Check(Has(r,"DUPLICATE_HEAD_GUID")&&!Has(r,"DUPLICATE_INDEX_GUID")&&!Has(r,"DUPLICATE_WORKING_GUID"),
                "committed duplicate visible after staged and working repair");
            root=Fixture(parent,"conflict");
            Git(root,"checkout -q -b divergent");
            Put(root,"Assets/Player.prefab.meta",Meta(G2));Git(root,"add -- Assets");Git(root,"commit -q -m divergent");
            Git(root,"checkout -q -");Put(root,"Assets/Player.prefab.meta",Meta(G3));Git(root,"add -- Assets");Git(root,"commit -q -m other");
            try{Git(root,"merge divergent");}catch(IOException){}
            r=HprGitAssetIdentityAudit.Run(root);
            Check(r.status=="INCOMPLETE"&&Has(r,"UNSUPPORTED_GIT_ENTRY"),"actual unresolved Git merge cannot be clear");
            root=Fixture(parent,"empty");
            Git(root,"rm -q -r -- Assets");Git(root,"commit -q -m removed");
            Directory.CreateDirectory(Path.Combine(root,"Assets"));
            r=HprGitAssetIdentityAudit.Run(root);
            Check(r.status=="INCOMPLETE"&&Has(r,"EMPTY_SCOPE"),"empty scope cannot be clean evidence");
            root=Fixture(parent,"sha256","sha256");
            Put(root,"Assets/Player.prefab.meta",Meta(G2));
            r=HprGitAssetIdentityAudit.Run(root);
            Check(r.objectFormat=="sha256"&&r.headCommit.Length==64&&Has(r,"WORKING_GUID_DIFFERS_FROM_HEAD"),"real SHA256 Git repository support");
            var cts=new CancellationTokenSource();cts.Cancel();
            r=HprGitAssetIdentityAudit.Run(root,cts.Token);
            Check(r.status=="INCOMPLETE"&&r.reason.Contains("Cancelled"),"cancelled scan cannot be clear");
            r=HprGitAssetIdentityAudit.Run(Path.Combine(root,"Assets"));
            Check(r.status=="INCOMPLETE","nested Unity project refused instead of comparing incorrect relative paths");
            r=HprGitAssetIdentityAudit.Run(parent);
            Check(r.status=="INCOMPLETE","non Git directory refused");
            Check(!HprGitAssetIdentityAudit.Selectable("Assets/../other")&&!HprGitAssetIdentityAudit.Selectable("Assets//foo")&&
                !HprGitAssetIdentityAudit.Selectable("Assets/.hidden")&&HprGitAssetIdentityAudit.Selectable("Assets/A B.prefab"),
                "navigation accepts safe actual Assets paths only");
            Console.WriteLine("HPR_GIT_ASSET_IDENTITY_REAL_GIT_CONTRACT_PASS assertions="+checks);
        }
        finally {Directory.Delete(parent,true);}
    }
}
