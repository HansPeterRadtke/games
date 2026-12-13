#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
public static class MechanicalCurveQa {
 [Serializable] public class Curve {public string path,property;public float[] times,values,midTimes,midValues;}
 [Serializable] public class Clip {public string name;public Curve[] curves;}
 [Serializable] public class Report {public string unity;public Clip[] clips;}
 public static void Read(){
  string path=Environment.GetEnvironmentVariable("HPR_GLB_QA_OUT");
  if(!Application.isBatchMode||Application.dataPath!=path+"/project/Assets")throw new InvalidOperationException("isolated project only");
  var clips=AssetDatabase.LoadAllAssetsAtPath("Assets/Liftpod.glb").OfType<AnimationClip>().ToArray();
  if(clips.Length!=5)throw new InvalidOperationException("exact five clips");
  var report=new Report{unity=Application.unityVersion,clips=clips.OrderBy(x=>x.name,StringComparer.Ordinal).Select(c=>new Clip{name=c.name,curves=AnimationUtility.GetCurveBindings(c).Select(b=>{
   var cv=AnimationUtility.GetEditorCurve(c,b);var keys=cv.keys;var times=keys.Select(x=>x.time).ToArray();var mid=Enumerable.Range(0,Math.Max(0,times.Length-1)).Select(i=>(times[i]+times[i+1])*.5f).ToArray();
   return new Curve{path=b.path,property=b.propertyName,times=times,values=keys.Select(x=>x.value).ToArray(),midTimes=mid,midValues=mid.Select(x=>cv.Evaluate(x)).ToArray()};
  }).ToArray()}).ToArray()};
  var outPath=Path.Combine(path,"curve-readback.json");
  if(File.Exists(outPath))throw new InvalidOperationException("preserve previous evidence");
  File.WriteAllText(outPath,JsonUtility.ToJson(report,false));
 }
}
#endif
