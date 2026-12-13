#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using HPR.MechanicalPreview;
public static class EmptySceneControlQa {
 static string Out=>Environment.GetEnvironmentVariable("HPR_FASTPLAY_OUT");
 static int stage,entered,returned,cycle;
 static bool oldEnabled;
 static EnterPlayModeOptions oldOptions;
 static double deadline,after;
 static readonly object Token=new object();
 static object original;
 static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
 static void Changed(PlayModeStateChange x){if(x==PlayModeStateChange.EnteredPlayMode)entered++;if(x==PlayModeStateChange.EnteredEditMode)returned++;}
 static void Finish(int code){EditorApplication.update-=Tick;EditorApplication.playModeStateChanged-=Changed;EditorSettings.enterPlayModeOptionsEnabled=oldEnabled;EditorSettings.enterPlayModeOptions=oldOptions;EditorApplication.Exit(code);}
 static void Fail(Exception e){Debug.LogError("HPR_EMPTY_CONTROL_FAIL "+e);File.WriteAllText(Path.Combine(Out,"control-failure.txt"),e.ToString());Finish(9);}
 static void StartCycle(){EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=cycle<3?EnterPlayModeOptions.DisableDomainReload:EnterPlayModeOptions.DisableDomainReload|EnterPlayModeOptions.DisableSceneReload;stage=1;EditorApplication.EnterPlaymode();}
 public static void Run(){try{
  Check(!Application.isBatchMode&&Application.dataPath==Out+"/project/Assets","isolated graphical buyer");
  oldEnabled=EditorSettings.enterPlayModeOptionsEnabled;oldOptions=EditorSettings.enterPlayModeOptions;
  var s=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);Check(s.GetRootGameObjects().Length==0,"empty control scene");
  Check(UnityEngine.Object.FindObjectOfType<HprMechanicalClipPreview>()==null,"no product component active");
  // Saved empty control only, outside the unchanged product vendor root.
  Check(EditorSceneManager.SaveScene(s,"Assets/Editor/PrivateEmptyControl.unity"),"saved separate empty control");
  original=Token;deadline=EditorApplication.timeSinceStartup+420;
  EditorApplication.playModeStateChanged+=Changed;EditorApplication.update+=Tick;StartCycle();
 }catch(Exception e){Fail(e);}}
 static void Tick(){try{
  Check(ReferenceEquals(original,Token)&&EditorApplication.timeSinceStartup<deadline,"static domain and timeout");
  if(stage==1&&entered==cycle+1&&EditorApplication.isPlaying){Check(UnityEngine.Object.FindObjectOfType<HprMechanicalClipPreview>()==null&&SceneManager.GetActiveScene().GetRootGameObjects().Length==0,"no active product or scene content in Play");after=EditorApplication.timeSinceStartup+.5;stage=2;}
  if(stage==2&&EditorApplication.timeSinceStartup>=after){stage=3;EditorApplication.ExitPlaymode();}
  if(stage==3&&returned==cycle+1&&!EditorApplication.isPlayingOrWillChangePlaymode){Check(SceneManager.GetActiveScene().GetRootGameObjects().Length==0,"empty scene restored");cycle++;if(cycle==6){File.WriteAllText(Path.Combine(Out,"control-result.txt"),"HPR_EMPTY_CONTROL_SIX_CYCLES_PASS\n");Finish(0);return;}after=EditorApplication.timeSinceStartup+.3;stage=4;}
  if(stage==4&&EditorApplication.timeSinceStartup>=after)StartCycle();
 }catch(Exception e){Fail(e);}}
}
#endif
