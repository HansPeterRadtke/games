#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;
using HPR.InputReadiness;
public static class OldInputLessonQa {
 static string Out=>Environment.GetEnvironmentVariable("HPR_INPUT_LESSON_OUT");
 static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
 static void Guard(){Check(Application.isBatchMode&&Application.dataPath==Out+"/project/Assets","isolated old guide fixture");}
 static void New(string p,string s){using(var w=new StreamWriter(new FileStream(p,FileMode.CreateNew)))w.Write(s);}
 public static void Prepare(){
  Guard();
  New("Assets/Editor/OldGuideEditorExample.cs","static class OldGuideEditorExample { static bool NeverCalled() { return UnityEngine.Input.GetKeyDown(UnityEngine.KeyCode.Space); } }\n");
  New("Assets/OldGuideRuntimeExample.cs","static class OldGuideRuntimeExample { static bool NeverCalled() { return UnityEngine.Input.GetKeyDown(UnityEngine.KeyCode.Space); } }\n");
  New("Assets/OldGuideGuardedExample.cs","static class OldGuideGuardedExample { static bool NeverCalled() {\n#if ENABLE_LEGACY_INPUT_MANAGER\nreturn UnityEngine.Input.GetKeyDown(UnityEngine.KeyCode.Space);\n#else\nreturn false;\n#endif\n} }\n");
  AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
 }
 public static void Verify(){
  Guard();
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
  Check(true,"actual new-only compiler flags");
#else
  throw new InvalidOperationException("expected actual New-only compiled domain");
#endif
  var p=UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages().Single(x=>x.name=="com.unity.inputsystem");
  Check(p.version=="1.7.0","actual local input package version");
  var r=HprInputReadinessAudit.Analyze(Directory.GetParent(Application.dataPath).FullName);
  Check(r.inputHandling=="New only"&&r.result!="INCOMPLETE","actual new-only saved scan");
  Check(!r.findings.Any(x=>x.asset=="Assets/Editor/OldGuideEditorExample.cs"),"old documented Editor example excluded");
  var runtime=r.findings.Where(x=>x.asset=="Assets/OldGuideRuntimeExample.cs").ToArray();
  Check(runtime.Length==1&&runtime[0].rule=="LEGACY_API_IN_NEW_ONLY"&&runtime[0].severity=="RISK","real runtime source finding");
  Check(!r.findings.Any(x=>x.asset=="Assets/OldGuideGuardedExample.cs"),"guarded reference excluded by condition");
  New(Out+"/old-report.json",JsonUtility.ToJson(r,true));
  New(Out+"/old-result.txt","HPR_OLD_EDITOR_INPUT_LESSON_DEFECT_REPRODUCED\n");
 }
}
#endif
