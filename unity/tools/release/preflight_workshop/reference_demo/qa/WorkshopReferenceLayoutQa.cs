#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
public static class WorkshopReferenceLayoutQa {
 const string Vendor="Assets/HPRProjectPreflightSuite";
 const string ScenePath=Vendor+"/HPRPreflightWorkshop/Examples/WorkshopReference.unity";
 static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
 static void Position(Camera cam,string name,string text,float x,float y,float size){
  var o=GameObject.Find("Reference labels/"+name); Check(o!=null,name);
  var label=o.GetComponent<TextMesh>();Check(label!=null,name);
  label.text=text;label.characterSize=size;
  o.transform.position=cam.transform.position+cam.transform.forward*9f+cam.transform.right*x+cam.transform.up*y;
  o.transform.rotation=cam.transform.rotation;
 }
 public static void Run(){
  var output=Environment.GetEnvironmentVariable("HPR_WORKSHOP_DEMO_OUT");
  var archive=Environment.GetEnvironmentVariable("HPR_WORKSHOP_DEMO_ARCHIVE");
  Check(Application.isBatchMode&&Application.dataPath==output+"/project/Assets","private author only");
  Check(!File.Exists(archive),"new archive only");
  var scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
  var cam=GameObject.Find("ReferenceCamera").GetComponent<Camera>();
  cam.orthographicSize=3.65f;
  Position(cam,"Title","PREFLIGHT WORKSHOP",0,2.95f,.055f);
  Position(cam,"Animator title","01  ANIMATOR REFERENCE",-2,2.13f,.032f);
  Position(cam,"Material title","02  MATERIAL REFERENCE",2,2.13f,.032f);
  Position(cam,"Animator instruction","Toggle Ready",-2,-2.91f,.035f);
  Position(cam,"Material instruction","Inspect shader references",2,-2.91f,.035f);
  Check(EditorSceneManager.SaveScene(scene,ScenePath),"save refined scene");
  AssetDatabase.ExportPackage(Vendor,archive,ExportPackageOptions.Recurse);
  Check(File.Exists(archive),"archive exported");
  File.WriteAllText(output+"/layout-result.txt","HPR_WORKSHOP_REFERENCE_LAYOUT_EXPORTED\n");
 }
}
#endif
