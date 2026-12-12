// Original opt-in sample generator. Editor only; does not execute game logic.
#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;
using HPR.AnimatorContract;
using HPR.RenderReadiness;

namespace HPR.PreflightWorkshop
{
    [Serializable] public sealed class WorkshopResult
    {
        public string unityVersion, root, pipeline, reason, savedIdentity;
        public bool incomplete=true, expectedCasesObserved;
        public AnimatorContractReport animationProblem, animationReference;
        public HprRenderReadinessReport renderingProblem, renderingReference;
    }

    public static class HprWorkshop
    {
        public const string Prefix="Assets/HPRPreflightWorkshop_";
        public const string Problem="Problem", Reference="Reference";
        public static string Folder(string suffix)
        {
            if(string.IsNullOrEmpty(suffix)||!Regex.IsMatch(suffix,@"\A[A-Za-z0-9][A-Za-z0-9_-]{0,47}\z"))
                throw new ArgumentException("Enter a new example name using letters, digits, underscores or hyphens.");
            return Prefix+suffix;
        }
        static void StableEditMode()
        {
            if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Use a stable Edit Mode project.");
            for(var d=new DirectoryInfo(Application.dataPath);d!=null;d=d.Parent)
                if(!d.Exists||(d.Attributes&FileAttributes.ReparsePoint)!=0)
                    throw new IOException("Use an ordinary, unlinked project and Assets directory.");
        }
        static string Absolute(string relative)=>Path.Combine(Directory.GetParent(Application.dataPath).FullName,relative);
        static bool Exists(string path)
        {
            try {File.GetAttributes(path);return true;}
            catch(FileNotFoundException){return false;}
            catch(DirectoryNotFoundException){return false;}
        }
        static void NewPath(string relative)
        {
            if(Exists(Absolute(relative))||Exists(Absolute(relative)+".meta")||AssetDatabase.IsValidFolder(relative)||
                !string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(relative)))
                throw new IOException("Choose a completely new path: "+relative);
        }
        static void OrdinaryGeneratedDirectory(string path)
        {
            var absolute=Absolute(path);
            if(!AssetDatabase.IsValidFolder(path)||!Directory.Exists(absolute)||
                (File.GetAttributes(absolute)&FileAttributes.ReparsePoint)!=0)
                throw new IOException("Expected an ordinary generated example folder: "+path);
        }
        static void CreateFolder(string parent,string name)
        {
            string path=parent+"/"+name;NewPath(path);
            string guid=AssetDatabase.CreateFolder(parent,name);
            if(string.IsNullOrEmpty(guid)||AssetDatabase.GUIDToAssetPath(guid)!=path)
                throw new IOException("Unity did not create the exact requested folder. Check any partial new example.");
            OrdinaryGeneratedDirectory(path);
        }
        static string PipelineName()
        {
            var pipeline=GraphicsSettings.currentRenderPipeline;
            if(pipeline==null)return "BUILT_IN";
            if(pipeline.GetType().Name=="UniversalRenderPipelineAsset")return "URP";
            throw new InvalidOperationException("The generated material lesson supports Built-in or active URP only; no pipeline changes are made.");
        }
        static void Controller(string folder,bool contradictory)
        {
            OrdinaryGeneratedDirectory(folder);
            string path=folder+"/Training.controller";NewPath(path);
            var controller=AnimatorController.CreateAnimatorControllerAtPath(path);
            if(controller==null)throw new IOException("Unity did not create the new controller.");
            controller.AddParameter("Ready",AnimatorControllerParameterType.Bool);
            var machine=controller.layers[0].stateMachine;
            var idle=machine.AddState("Waiting",new Vector3(100,100,0));
            var ready=machine.AddState("Ready",new Vector3(400,100,0));
            machine.defaultState=idle;
            var transition=idle.AddTransition(ready);
            transition.hasExitTime=false;
            transition.AddCondition(AnimatorConditionMode.If,0,"Ready");
            if(contradictory)transition.AddCondition(AnimatorConditionMode.IfNot,0,"Ready");
            // Save only assets and subassets created by this command, never
            // unrelated dirty assets or the user's open scene.
            EditorUtility.SetDirty(transition);EditorUtility.SetDirty(idle);
            EditorUtility.SetDirty(ready);EditorUtility.SetDirty(machine);
            EditorUtility.SetDirty(controller);AssetDatabase.SaveAssetIfDirty(controller);
            if(AssetDatabase.LoadAssetAtPath<AnimatorController>(path)!=controller)
                throw new IOException("New controller could not be verified.");
        }
        static void MaterialExample(string folder,Shader shader)
        {
            OrdinaryGeneratedDirectory(folder);
            string path=folder+"/Training.mat";NewPath(path);
            var material=new Material(shader){name="Training"};
            AssetDatabase.CreateAsset(material,path);
            AssetDatabase.SaveAssetIfDirty(material);
            if(AssetDatabase.LoadAssetAtPath<Material>(path)!=material)
                throw new IOException("New material could not be verified.");
        }

        // Explicit opt-in; callers must first explain that Problem includes
        // intentionally flagged assets. No existing directory is reused.
        public static string Create(string suffix)
        {
            StableEditMode();string root=Folder(suffix);
            NewPath(root);
            string pipeline=PipelineName();
            Shader broken=Shader.Find("Hidden/InternalErrorShader");
            Shader reference=Shader.Find(pipeline=="URP"?"Universal Render Pipeline/Unlit":"Standard");
            if(broken==null||reference==null||broken==reference||broken.name!="Hidden/InternalErrorShader")
                throw new InvalidOperationException("Required existing teaching shaders unavailable. No folder created.");
            CreateFolder("Assets",root.Substring("Assets/".Length));
            CreateFolder(root,Problem);CreateFolder(root,Reference);
            // No active scene, runtime component or pipeline settings touched.
            Controller(root+"/"+Problem,true);Controller(root+"/"+Reference,false);
            MaterialExample(root+"/"+Problem,broken);MaterialExample(root+"/"+Reference,reference);
            return root;
        }

        static string HashSaved(string path)
        {
            var absolute=Absolute(path);
            if(!Exists(absolute)||(File.GetAttributes(absolute)&FileAttributes.ReparsePoint)!=0)
                throw new IOException("Expected an ordinary saved file: "+path);
            using(var f=new FileStream(absolute,FileMode.Open,FileAccess.Read,FileShare.Read))
            {
                if(f.Length>8*1024*1024)throw new IOException("Teaching asset exceeds review size limit: "+path);
                using(var hash=SHA256.Create())return Convert.ToBase64String(hash.ComputeHash(f));
            }
        }
        static string SavedIdentity(string root,string pipeline)
        {
            OrdinaryGeneratedDirectory(root);
            var identity=new StringBuilder(pipeline);
            foreach(string variant in new[]{Problem,Reference})
            {
                var folder=root+"/"+variant;OrdinaryGeneratedDirectory(folder);
                foreach(string file in new[]{"Training.controller","Training.mat"})
                {
                    var path=folder+"/"+file;
                    var asset=Load<UnityEngine.Object>(path);
                    string guid=AssetDatabase.AssetPathToGUID(path);
                    if(string.IsNullOrEmpty(guid)||AssetDatabase.GUIDToAssetPath(guid)!=path||AssetDatabase.GetAssetPath(asset)!=path)
                        throw new IOException("Saved example identity unavailable: "+path);
                    identity.Append('|').Append(path).Append('|').Append(guid).Append('|').Append(HashSaved(path)).Append('|').Append(HashSaved(path+".meta"));
                }
            }
            using(var hash=SHA256.Create())return Convert.ToBase64String(hash.ComputeHash(Encoding.UTF8.GetBytes(identity.ToString())));
        }
        static T Load<T>(string path) where T:UnityEngine.Object
        {
            if(!Exists(Absolute(path))||(File.GetAttributes(Absolute(path))&FileAttributes.ReparsePoint)!=0||
                !Exists(Absolute(path)+".meta")||(File.GetAttributes(Absolute(path)+".meta")&FileAttributes.ReparsePoint)!=0)
                throw new IOException("Expected ordinary saved example asset and metadata: "+path);
            var asset=AssetDatabase.LoadAssetAtPath<T>(path);
            if(asset==null||EditorUtility.IsDirty(asset)||AssetDatabase.LoadAllAssetsAtPath(path).Any(a=>a!=null&&EditorUtility.IsDirty(a)))
                throw new InvalidOperationException("Use an imported, saved example asset: "+path);
            return asset;
        }
        public static WorkshopResult Review(string suffix)
        {
            var r=new WorkshopResult{unityVersion=Application.unityVersion};
            try
            {
                StableEditMode();r.root=Folder(suffix);r.pipeline=PipelineName();
                OrdinaryGeneratedDirectory(r.root);
                string p=r.root+"/"+Problem,f=r.root+"/"+Reference;
                OrdinaryGeneratedDirectory(p);OrdinaryGeneratedDirectory(f);
                string identity=SavedIdentity(r.root,r.pipeline);
                string pa=p+"/Training.controller",fa=f+"/Training.controller";
                var bad=Load<AnimatorController>(pa);var good=Load<AnimatorController>(fa);
                Load<Material>(p+"/Training.mat");Load<Material>(f+"/Training.mat");
                r.animationProblem=HprAnimatorContractAudit.ScanController(bad,pa);
                r.animationReference=HprAnimatorContractAudit.ScanController(good,fa);
                r.renderingProblem=HprRenderReadinessScanner.Scan(p);
                r.renderingReference=HprRenderReadinessScanner.Scan(f);
                r.incomplete=r.animationProblem.incomplete||r.animationReference.incomplete||
                    r.renderingProblem.status=="INCOMPLETE"||r.renderingReference.status=="INCOMPLETE";
                if(r.incomplete){r.reason="A saved example could not be fully inspected.";return r;}
                StableEditMode();
                if(PipelineName()!=r.pipeline||SavedIdentity(r.root,r.pipeline)!=identity)
                    throw new InvalidOperationException("Saved examples changed during review. Review again.");
                r.savedIdentity=identity;
                r.expectedCasesObserved=
                    r.animationProblem.definiteFindings==1&&r.animationProblem.findings.Count==1&&
                    r.animationProblem.findings[0].rule=="UNSATISFIABLE_TRANSITION_CONDITIONS"&&
                    r.animationProblem.findings[0].parameter=="Ready"&&
                    r.animationReference.definiteFindings==0&&r.animationReference.findings.Count==0&&
                    r.animationProblem.transitionsChecked==1&&r.animationReference.transitionsChecked==1&&
                    r.renderingProblem.definiteFailures==1&&r.renderingProblem.findings.Count==1&&
                    r.renderingProblem.findings[0].code=="BROKEN_SHADER_REFERENCE"&&
                    r.renderingProblem.findings[0].assetPath==p+"/Training.mat"&&
                    r.renderingReference.definiteFailures==0&&r.renderingReference.findings.Count==0&&
                    r.renderingReference.status=="CLEAR_WITH_LIMITS"&&
                    r.renderingProblem.materialSubassetsInspected==1&&r.renderingReference.materialSubassetsInspected==1&&
                    r.renderingProblem.prefabPathsInspected==0&&r.renderingReference.prefabPathsInspected==0;
                r.reason=r.expectedCasesObserved?"Both saved teaching comparisons match their expected limited findings.":
                    "The saved examples or active pipeline differ from the expected teaching cases. Inspect the observed findings.";
            }
            catch(Exception e){r.incomplete=true;r.expectedCasesObserved=false;r.savedIdentity=null;r.reason=e.Message;}
            return r;
        }

        // The window must bind navigation to the saved review, not merely a
        // reusable path. This verifies the actual four saved assets again.
        public static void SelectReviewedExample(WorkshopResult review,string suffix,string variant,string file)
        {
            StableEditMode();
            if(review==null||review.incomplete||string.IsNullOrEmpty(review.savedIdentity)||
                review.root!=Folder(suffix)||review.unityVersion!=Application.unityVersion||
                review.pipeline!=PipelineName()||review.savedIdentity!=SavedIdentity(review.root,review.pipeline))
                throw new InvalidOperationException("Saved review is no longer current. Review again before selecting.");
            SelectExample(suffix,variant,file);
        }

        public static void SelectExample(string suffix,string variant,string file)
        {
            StableEditMode();
            if(variant!=Problem&&variant!=Reference)throw new ArgumentException("Unknown example.");
            if(file!="Training.controller"&&file!="Training.mat")throw new ArgumentException("Unknown example asset.");
            string path=Folder(suffix)+"/"+variant+"/"+file;
            OrdinaryGeneratedDirectory(Folder(suffix));OrdinaryGeneratedDirectory(Folder(suffix)+"/"+variant);
            var asset=Load<UnityEngine.Object>(path);
            Selection.activeObject=asset;EditorGUIUtility.PingObject(asset);
        }
    }
}
#endif
