#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using HPR.AvatarMaskPathReview;

public static class HprAvatarMaskNativeQa
{
    const string Folder="Assets/HprPrivateMaskFixture";
    static string Output=>Environment.GetEnvironmentVariable("HPR_MASK_QA_OUTPUT")??"";
    static string Project=>Directory.GetParent(Application.dataPath).FullName;
    static void Check(bool v,string m){if(!v)throw new InvalidOperationException("HPR_MASK_NATIVE "+m);}
    static void Scope(){Check(Application.isBatchMode&&Directory.Exists(Output)&&Project==Output+"/project","exact private fixture required");}
    static void Record(string n,string s){using(var f=new FileStream(Path.Combine(Output,n),FileMode.CreateNew,FileAccess.Write))using(var w=new StreamWriter(f))w.WriteLine(s);}
    public static void Build()
    {
        Scope();Check(!AssetDatabase.IsValidFolder(Folder),"fresh fixture only");
        Check(AssetDatabase.CreateFolder("Assets","HprPrivateMaskFixture")!="","create fixture folder");
        var root=new GameObject("Rig");
        GameObject Child(string name,Transform parent){var g=new GameObject(name);g.transform.SetParent(parent,false);return g;}
        try{
            var spine=Child("Spine",root.transform);Child("Hand",spine.transform);
            Child("Off",root.transform).SetActive(false);Child("Dup",root.transform);Child("Dup",root.transform);
            Child("Gear",root.transform);Child("Hat",root.transform);
            Check(PrefabUtility.SaveAsPrefabAsset(root,Folder+"/Rig.prefab")!=null,"save actual prefab");
        }finally{UnityEngine.Object.DestroyImmediate(root);}
        string[] paths={"","Spine","Spine/Hand","Missing","MissingInactive","Dup","Gear","Gear"};
        bool[] active={true,true,false,true,false,true,true,false};
        var mask=new AvatarMask{transformCount=paths.Length};
        for(int i=0;i<paths.Length;i++){mask.SetTransformPath(i,paths[i]);mask.SetTransformActive(i,active[i]);}
        AssetDatabase.CreateAsset(mask,Folder+"/Review.mask");
        var clip=new AnimationClip{name="Review"};
        foreach(string path in new[]{"","Spine","Spine/Hand","Missing","Dup","Gear","Hat","Off"})
            AnimationUtility.SetEditorCurve(clip,EditorCurveBinding.FloatCurve(path,typeof(Transform),"m_LocalPosition.x"),AnimationCurve.Linear(0,0,1,1));
        AnimationUtility.SetEditorCurve(clip,EditorCurveBinding.FloatCurve("Spine/Hand",typeof(Transform),"m_LocalPosition.y"),AnimationCurve.Linear(0,0,1,1));
        AnimationUtility.SetEditorCurve(clip,EditorCurveBinding.FloatCurve("Hat",typeof(Light),"m_Intensity"),AnimationCurve.Linear(0,1,1,2));
        AssetDatabase.CreateAsset(clip,Folder+"/Review.anim");
        AssetDatabase.SaveAssets();AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        Debug.Log("HPR_MASK_FIXTURE_BUILD_PASS");
    }
    public static void Run()
    {
        Scope();
        var mask=AssetDatabase.LoadAssetAtPath<AvatarMask>(Folder+"/Review.mask");
        var root=AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"/Rig.prefab");
        var clip=AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder+"/Review.anim");
        Check(mask!=null&&root!=null&&clip!=null,"actual saved fixture assets");
        Check(mask.transformCount==8,"eight actual mask rows");
        Check(!EditorUtility.IsDirty(mask)&&!EditorUtility.IsDirty(clip),"fresh saved assets");
        var r=HprAvatarMaskReview.Scan(mask,root,clip);
        HprAvatarMaskReview.ExportNew(r,Path.Combine(Output,"native-report.json"),Project);
        Check(!r.incomplete,"complete actual native report: "+r.reason);
        Check(r.hierarchyTransforms==8&&r.maskRows==8&&r.activeRows==5&&r.inactiveRows==3,"actual hierarchy and mask row counts");
        Check(r.exactActive==2&&r.exactInactive==1&&r.missingActive==1&&r.missingInactive==1,"active/inactive classification");
        Check(r.ambiguousPaths==1&&r.duplicateMaskPaths==1,"actual duplicate path classification");
        Check(r.maskFindings.Single(x=>x.path=="Dup").hierarchyMatches==2,"actual duplicate hierarchy");
        Check(r.maskFindings.Single(x=>x.path=="Gear").activeEntries==1,"actual conflicting mask rows");
        Check(r.transformCurveBindings==9&&r.excludedCurveBindings==1,"actual Transform versus non-Transform bindings");
        Check(r.clipActive==2&&r.clipInactive==1&&r.clipUnlisted==2&&r.clipUnresolved==3,"actual clip intersection");
        Check(r.clipFindings.Single(x=>x.path=="Spine/Hand").clipBindings==2,"actual multiple bindings");
        Check(r.clipFindings.Single(x=>x.path=="Missing").status=="CLIP_PATH_NOT_VISIBLE","actual missing clip path");
        Check(r.clipFindings.Single(x=>x.path=="Dup").status=="CLIP_PATH_AMBIGUOUS","actual ambiguous clip path");
        Check(r.clipFindings.Single(x=>x.path=="Gear").status=="CLIP_MASK_DUPLICATE","actual duplicate mask clip path");
        Check(HprAvatarMaskReview.Scan(mask,root,clip,()=>true).incomplete,"cancel incomplete");
        Check(HprAvatarMaskReview.Scan(null,root,clip).incomplete,"missing mask incomplete");
        var noClip=HprAvatarMaskReview.Scan(mask,root);
        Check(!noClip.incomplete&&!noClip.clipRequested&&noClip.clipFindings.Count==0,"optional clip scope");
        bool refused=false;
        try{HprAvatarMaskReview.ExportNew(r,Path.Combine(Output,"native-report.json"),Project);}catch(IOException){refused=true;}
        Check(refused,"existing report untouched");
        refused=false;
        try{HprAvatarMaskReview.ExportNew(r,Path.Combine(Project,"refused.json"),Project);}catch(IOException){refused=true;}
        Check(refused&&!File.Exists(Path.Combine(Project,"refused.json")),"in-project report refused");
        Check(!EditorUtility.IsDirty(mask)&&!EditorUtility.IsDirty(clip),"no asset dirtying");
        Record("result.txt","HPR_AVATAR_MASK_NATIVE_PASS "+Application.unityVersion);
        Debug.Log("HPR_AVATAR_MASK_NATIVE_PASS "+Application.unityVersion);
    }
}
#endif
