#if UNITY_EDITOR && UNITY_6000_1_OR_NEWER
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEditor.SceneManagement;
using UnityEngine;
using HPR.BuildProfileReview;

public static class BuildProfileReviewQa
{
    const string Vendor="Assets/HPRBuildProfileReview", Fixture="Assets/HPRPrivateBuildProfileReviewQA";
    static string Out=>Environment.GetEnvironmentVariable("HPR_BUILD_REVIEW_OUT");
    static string Archive=>Environment.GetEnvironmentVariable("HPR_BUILD_REVIEW_ARCHIVE");
    static void Check(bool v,string message){if(!v)throw new InvalidOperationException(message);}
    static void Write(string name,string text){using(var w=new StreamWriter(new FileStream(Path.Combine(Out,name),FileMode.CreateNew)))w.WriteLine(text);}
    static string Hash(string p){using(var f=File.OpenRead(p))using(var h=SHA256.Create())return Convert.ToBase64String(h.ComputeHash(f));}
    static void Guard(){Check(Application.dataPath==Out+"/project/Assets","exact disposable private project");}
    static string[] Hashes()=>Directory.GetFiles("Assets","*",SearchOption.AllDirectories)
      .Concat(Directory.GetFiles("Packages","*",SearchOption.AllDirectories))
      .Concat(new[]{"ProjectSettings/ProjectSettings.asset","ProjectSettings/EditorBuildSettings.asset","ProjectSettings/GraphicsSettings.asset","ProjectSettings/QualitySettings.asset","ProjectSettings/EditorSettings.asset"}.Where(File.Exists))
      .OrderBy(x=>x,StringComparer.Ordinal).Select(p=>p+"="+Hash(p)).ToArray();
    public static void Export()
    {
        Guard();Check(Application.isBatchMode&&!File.Exists(Archive),"new export");
        AssetDatabase.ExportPackage(Vendor,Archive,ExportPackageOptions.Recurse);
        Check(File.Exists(Archive),"native archive created");
        Write("export-result.txt","HPR_BUILD_REVIEW_EXPORT_PASS");
    }
    static string Scene(string name)
    {
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        string p=Fixture+"/"+name+".unity";
        Check(EditorSceneManager.SaveScene(scene,p),"fixture scene save");
        return p;
    }
    static BuildProfile Profile(string name,bool over,EditorBuildSettingsScene[] scenes,string[] symbols)
    {
        // Private fixture construction only, excluded from the vendor archive.
        var factory=typeof(BuildProfile).GetMethod("CreateInstance",BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic,
            null,new[]{typeof(BuildTarget),typeof(StandaloneBuildSubtarget)},null);
        Check(factory!=null,"native profile fixture factory");
        var p=(BuildProfile)factory.Invoke(null,new object[]{BuildTarget.StandaloneLinux64,StandaloneBuildSubtarget.Player});
        Check(p!=null,"created profile");p.name=name;p.overrideGlobalScenes=over;p.scenes=scenes;p.scriptingDefines=symbols;
        AssetDatabase.CreateAsset(p,Fixture+"/"+name+".asset");return p;
    }
    static BuildProfile Load(string name)=>AssetDatabase.LoadAssetAtPath<BuildProfile>(Fixture+"/"+name+".asset");
    static string Active()=>BuildProfile.GetActiveBuildProfile()==null?"none":AssetDatabase.GetAssetPath(BuildProfile.GetActiveBuildProfile());
    static void Result(ProfileReview.Result r)
    {
        Check(r.Reference.Scenes.Source.StartsWith("Inherits global scenes",StringComparison.Ordinal)&&
            r.Reference.Scenes.Source.Contains("saved profile scene list ignored"),"ignored saved profile scenes surfaced");
        Check(r.Compared.Scenes.Source=="Overrides global scenes","correct inherited and override");
        Check(r.Reference.Scenes.EnabledCount==2&&r.Compared.Scenes.EnabledCount==2,"two enabled scenes each");
        Check(r.Reference.Scenes.First==Fixture+"/Boot.unity"&&r.Compared.Scenes.First==Fixture+"/Level.unity","correct first scenes");
        Check(!r.ActiveMismatch&&!r.Reference.Scenes.Active&&!r.Compared.Scenes.Active,"fresh buyer has two inactive saved profiles");
        Check(r.Reference.Target==BuildTarget.StandaloneLinux64&&r.Compared.Target==BuildTarget.StandaloneLinux64,"native target identity is read");
        Check(r.ActiveTarget!=BuildTarget.NoTarget&&r.Report.Contains("Active Editor build target:"),"active Editor target is observed");
        Check(r.ReferenceActiveTargetMismatch==(r.Reference.Target!=r.ActiveTarget)&&r.ComparedActiveTargetMismatch==(r.Compared.Target!=r.ActiveTarget),"active target drift semantics are exact");
        Check(!r.Report.Contains("BUILD TARGET DRIFT"),"same-target pair has no saved-profile target drift");
        Check(r.Compared.Defines.Warnings.Any(x=>x.Contains("Saved scripting defines are inactive")),"inactive profile scripting defines are explicitly reviewed");
        Check(r.Reference.Defines.Warnings.All(x=>!x.Contains("ACTIVE_PROFILE_DEFINE_DRIFT")||x.Contains("activeScriptCompilationDefines")),"active define drift warning remains scoped");
        Check(r.SceneChanges==2&&r.SceneWarnings==0&&r.Declared.Positions.Count==2,"both changed enabled indices and declared positions");
        Check(r.SymbolChanges==2&&r.DefineRows.Count==3&&r.DefineRows.Any(x=>x.Symbol=="RELEASE_BUILD"&&x.Left&&!x.Right)&&
            r.DefineRows.Any(x=>x.Symbol=="DEMO_BUILD"&&!x.Left&&x.Right),"exact two unique explicit symbols");
        Check(!r.Report.Contains("ACTIVE PROFILE REVIEW")&&r.Report.Contains("DECLARED POSITION")&&r.Report.Contains("SYMBOL | DEMO_BUILD | Right only")&&r.Report.Contains("SYMBOL | RELEASE_BUILD | Left only"),"complete combined report");
    }
    static void Refuse(Action a,string label){bool refused=false;try{a();}catch(InvalidOperationException){refused=true;}Check(refused,label);}
    public static void Prepare()
    {
        Guard();Check(Application.isBatchMode&&!Directory.Exists(Fixture)&&BuildProfile.GetActiveBuildProfile()==null,"fresh native buyer");
        Directory.CreateDirectory(Fixture);AssetDatabase.Refresh();
        var boot=Scene("Boot");var optional=Scene("Optional");var level=Scene("Level");
        var global=new[]{new EditorBuildSettingsScene(boot,true),new EditorBuildSettingsScene(optional,false),new EditorBuildSettingsScene(level,true)};
        EditorBuildSettings.globalScenes=global;
        Profile("Release",false,new[]{new EditorBuildSettingsScene(optional,true)},new[]{"FEATURE_SHARED","RELEASE_BUILD"});
        Profile("Demo",true,new[]{new EditorBuildSettingsScene(level,true),new EditorBuildSettingsScene(optional,false),new EditorBuildSettingsScene(boot,true)},new[]{"FEATURE_SHARED","DEMO_BUILD"});
        Profile("DisabledMoved",true,new[]{new EditorBuildSettingsScene(boot,true),new EditorBuildSettingsScene(level,true),new EditorBuildSettingsScene(optional,false)},new[]{"FEATURE_SHARED","RELEASE_BUILD"});
        var factory=typeof(BuildProfile).GetMethod("CreateInstance",BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic,null,new[]{typeof(BuildTarget),typeof(StandaloneBuildSubtarget)},null);
        Check(factory!=null,"native alternate target profile factory");
        var android=(BuildProfile)factory.Invoke(null,new object[]{BuildTarget.Android,StandaloneBuildSubtarget.Player});
        Check(android!=null,"native Android profile fixture");
        android.name="AndroidRelease";android.overrideGlobalScenes=true;android.scenes=new[]{new EditorBuildSettingsScene(level,true)};android.scriptingDefines=new[]{"FEATURE_SHARED","RELEASE_BUILD"};
        AssetDatabase.CreateAsset(android,Fixture+"/AndroidRelease.asset");
        AssetDatabase.SaveAssets();AssetDatabase.Refresh();
        Write("prepare-result.txt","HPR_BUILD_REVIEW_FIXTURES_PASS");
    }
    public static void Verify()
    {
        Guard();Check(Application.isBatchMode,"native batch");
        var a=Load("Release");var b=Load("Demo");var c=Load("DisabledMoved");var android=Load("AndroidRelease");
        Check(a!=null&&b!=null&&c!=null&&android!=null,"persistent native profiles");
        var active=Active();var original=Hashes();
        var r=ProfileReview.Compare(a,b);Result(r);
        Check(ProfileReview.Same(r,ProfileReview.Compare(a,b)),"unchanged pair identity");
        var forgedTarget=new ProfileReview.Result{Reference=r.Reference,Compared=r.Compared,
            ActiveTarget=r.ActiveTarget==BuildTarget.Android?BuildTarget.StandaloneLinux64:BuildTarget.Android};
        Check(!ProfileReview.Same(r,forgedTarget),"active target change invalidates copy snapshot identity");
        var targetDrift=ProfileReview.Compare(a,android);
        Check(targetDrift.Reference.Target!=targetDrift.Compared.Target&&targetDrift.Report.Contains("BUILD TARGET DRIFT")&&
            targetDrift.Report.Contains("Build target: StandaloneLinux64 / Android"),"different build target is explicitly surfaced");
        Check(targetDrift.Report.Contains("ACTIVE BUILD TARGET DRIFT") == (targetDrift.ReferenceActiveTargetMismatch || targetDrift.ComparedActiveTargetMismatch),"active target drift report matches observed target relation");
        var moved=ProfileReview.Compare(a,c);
        Check(moved.SceneChanges==0&&moved.Declared.Positions.Count==2&&moved.SymbolChanges==0,"disabled-only positions not hidden");
        Refuse(()=>ProfileReview.Compare(a,a),"same profile rejected");
        Refuse(()=>ProfileReview.Compare(a,null),"missing profile rejected");
        Check(original.SequenceEqual(Hashes())&&Active()==active,"read-only comparison");
        Write("combined-report.txt",r.Report);Write("disabled-move-report.txt",moved.Report);
        Write("original-before.sha256",string.Join("\n",original));Write("original-after.sha256",string.Join("\n",Hashes()));
        // Controlled mutation of disposable private fixture only.
        string[] old=b.scriptingDefines;
        b.scriptingDefines=new[]{"FEATURE_SHARED","DEMO_CHANGED"};EditorUtility.SetDirty(b);
        Refuse(()=>ProfileReview.Compare(a,b),"dirty profile refused");
        AssetDatabase.SaveAssetIfDirty(b);
        var changedBefore=Hashes();
        var changed=ProfileReview.Compare(a,b);
        Check(changedBefore.SequenceEqual(Hashes())&&Active()==active,"changed pair review read only");
        Check(!ProfileReview.Same(r,changed)&&changed.DefineRows.Any(x=>x.Symbol=="DEMO_CHANGED"&&x.Right),"saved symbol change invalidates observation");
        b.scriptingDefines=old;EditorUtility.SetDirty(b);AssetDatabase.SaveAssetIfDirty(b);
        var restoredBefore=Hashes();
        var restored=ProfileReview.Compare(a,b);
        Write("mutation-after.sha256",string.Join("\n",restoredBefore));
        Write("mutation-delta.txt",string.Join("\n",original.Except(restoredBefore).Select(x=>"before "+x).Concat(restoredBefore.Except(original).Select(x=>"after "+x))));
        Check(ProfileReview.Same(r,restored)&&restoredBefore.SequenceEqual(Hashes())&&Active()==active,"restored observed semantics and read-only review");
        // The private fixture save may normalize serialized bytes. Do not
        // equate deliberate QA writes with changes by the read-only tool.
        Check(original.Where(x=>!x.StartsWith(Fixture+"/Demo.asset=",StringComparison.Ordinal)&&!x.StartsWith(Fixture+"/Demo.asset.meta=",StringComparison.Ordinal)).SequenceEqual(restoredBefore.Where(x=>!x.StartsWith(Fixture+"/Demo.asset=",StringComparison.Ordinal)&&!x.StartsWith(Fixture+"/Demo.asset.meta=",StringComparison.Ordinal))),"mutation did not alter unrelated files");
        Write("result.txt","HPR_BUILD_REVIEW_NATIVE_PASS "+Application.unityVersion);
    }
    static HprBuildProfileReviewWindow window;static string[] before;static string activeBefore,clipboardBefore;
    static int stage;static double deadline;static BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
    static T Get<T>(string n)=>(T)typeof(HprBuildProfileReviewWindow).GetField(n,Flags).GetValue(window);
    static bool Has(string n)=>File.Exists(Path.Combine(Out,n));
    public static void Gui()
    {
        try{
            Guard();Check(!Application.isBatchMode&&ProfileReview.Stable,"graphical buyer");
            window=HprBuildProfileReviewWindow.Open();window.position=new Rect(60,55,1260,920);window.Focus();
            // Private QA preselects actual assets; operator clicks Compare and Copy.
            // Private setup does not invoke scan/copy or set report state.
            typeof(HprBuildProfileReviewWindow).GetField("left",Flags).SetValue(window,Load("Release"));
            typeof(HprBuildProfileReviewWindow).GetField("right",Flags).SetValue(window,Load("Demo"));
            before=Hashes();activeBefore=Active();clipboardBefore=EditorGUIUtility.systemCopyBuffer;
            Write("original-before.sha256",string.Join("\n",before));
            deadline=EditorApplication.timeSinceStartup+240;stage=0;EditorApplication.update+=Tick;
        }catch(Exception e){Finish(9,e);}
    }
    static void Tick()
    {
        try{
            Guard();Check(EditorApplication.timeSinceStartup<deadline,"native GUI timeout");
            if(!ProfileReview.Stable)return;
            if(stage==0){Write("ready.txt","Compare two preselected native profiles.");stage=1;return;}
            if(stage==1&&Has("compare-sent.txt")&&Get<ProfileReview.Result>("last")!=null)
            {
                var r=Get<ProfileReview.Result>("last");Result(r);
                Check(before.SequenceEqual(Hashes())&&Active()==activeBefore,"GUI review read only");
                EditorGUIUtility.systemCopyBuffer="HPR_PRIVATE_CLIPBOARD_UNCHANGED";
                Write("copy-ready.txt","Actual combined GUI result; click copy.");stage=2;return;
            }
            if(stage==2&&Has("copy-sent.txt")&&EditorGUIUtility.systemCopyBuffer!="HPR_PRIVATE_CLIPBOARD_UNCHANGED")
            {
                var r=Get<ProfileReview.Result>("last");Check(r!=null&&EditorGUIUtility.systemCopyBuffer==r.Report,"actual clipboard contains full exact report");
                Write("copied-report.txt",r.Report);Write("complete.txt","Both native GUI actions passed.");stage=3;return;
            }
            if(stage==3&&Has("finish.go"))Finish(0,null);
        }catch(Exception e){Finish(9,e);}
    }
    static void Finish(int code,Exception e)
    {
        EditorApplication.update-=Tick;
        try{
            if(clipboardBefore!=null)EditorGUIUtility.systemCopyBuffer=clipboardBefore;
            if(code==0){Check(before.SequenceEqual(Hashes())&&Active()==activeBefore,"actual original files unchanged");
                Write("original-after.sha256",string.Join("\n",Hashes()));Write("gui-result.txt","HPR_BUILD_REVIEW_NATIVE_GUI_PASS");}
            else {Debug.LogError(e);Write("failure.txt",e.ToString());}
        }catch(Exception error){Debug.LogError(error);code=9;}
        EditorApplication.Exit(code);
    }
}
#endif
