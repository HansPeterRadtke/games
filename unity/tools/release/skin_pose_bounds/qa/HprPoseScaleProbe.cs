#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;
public static class HprPoseScaleProbe {
 static string Out=>Environment.GetEnvironmentVariable("HPR_POSE_QA_OUT");
 static Transform Child(string name,Transform p){var t=new GameObject(name).transform;t.SetParent(p,false);return t;}
 static readonly Vector3[] Original={new Vector3(-.2f,0,-.1f),new Vector3(.3f,0,-.1f),new Vector3(-.2f,.4f,.1f),new Vector3(.3f,.4f,.1f)};
 public static void Run(){
  if(!Application.isBatchMode||!Application.dataPath.StartsWith("/data/tmp/hpr-private-native-candidate-pose-b008b59b-",StringComparison.Ordinal)||!Directory.Exists(Out))throw new Exception("Private scope");
  EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
  var parent=Child("Scale parent",null);parent.position=new Vector3(3,2,-4);parent.rotation=Quaternion.Euler(12,32,8);
  var t=Child("Renderer",parent);var r=t.gameObject.AddComponent<SkinnedMeshRenderer>();var root=Child("Root",t);var moving=Child("Child",root);moving.localPosition=Vector3.up*.2f;
  var mesh=new Mesh();var a=new Mesh();var b=new Mesh();
  try{
   mesh.vertices=Original;mesh.triangles=new[]{0,2,1,1,2,3};mesh.bindposes=new[]{root.worldToLocalMatrix*t.localToWorldMatrix,moving.worldToLocalMatrix*t.localToWorldMatrix};
   mesh.boneWeights=Original.Select(_=>new BoneWeight{boneIndex0=1,weight0=1}).ToArray();mesh.RecalculateBounds();
   r.sharedMesh=mesh;r.bones=new[]{root,moving};r.rootBone=root;moving.localPosition+=new Vector3(2,0,0);
   foreach(var spec in new[]{
     (Vector3.one,Vector3.zero,"unit"),
     (Vector3.one*2,Vector3.zero,"uniform"),
     (new Vector3(2,.7f,1.3f),Vector3.zero,"nonuniform"),
     (new Vector3(2,.7f,1.3f),new Vector3(0,22,17),"sheared"),
     (new Vector3(-1.4f,.8f,1.7f),new Vector3(0,22,17),"reflected")})
   {
    parent.localScale=spec.Item1;t.localRotation=Quaternion.Euler(spec.Item2);
    var oracle=moving.localToWorldMatrix*mesh.bindposes[1];var expected=Original.Select(v=>oracle.MultiplyPoint3x4(v)).ToArray();
    var mat=t.localToWorldMatrix;var rigid=Matrix4x4.TRS(t.position,t.rotation,Vector3.one);
    r.BakeMesh(a,false);r.BakeMesh(b,true);
    if(a.vertexCount!=4||b.vertexCount!=4)throw new Exception("Unexpected snapshot count");
    float Error(Vector3[] vertices,Matrix4x4 map){return vertices.Select((v,i)=>Vector3.Distance(map.MultiplyPoint3x4(v),expected[i])).Max();}
    string line=FormattableString.Invariant($"{spec.Item3} false_full={Error(a.vertices,mat):R} false_rigid={Error(a.vertices,rigid):R} true_full={Error(b.vertices,mat):R} true_rigid={Error(b.vertices,rigid):R}");
    File.AppendAllText(Path.Combine(Out,"scale-probe.txt"),line+"\n");Debug.Log("HPR_SCALE "+line);
   }
   File.WriteAllText(Path.Combine(Out,"native-result.txt"),"HPR_POSE_SCALE_PROBE_PASS\n");
  }finally{Object.DestroyImmediate(a);Object.DestroyImmediate(b);Object.DestroyImmediate(mesh);}
 }
}
#endif
