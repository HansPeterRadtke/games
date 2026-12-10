// Private compatibility supplement; the actual buyer product never depends on uGUI.
#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using HPR.AnchorResizeStudio;

public static class HprAnchorUguiQa
{
    static int checks;
    static void Check(bool v,string m){checks++;if(!v)throw new InvalidOperationException(m);}
    static void Refuse(Action a,string name)
    {try{a();}catch(InvalidOperationException){Check(true,name);return;}throw new Exception("Expected refusal: "+name);}
    static Pair Pt(double x,double y)=>new Pair(x,y);
    static void Setup(RectTransform child)
    {
        child.anchorMin=child.anchorMax=new Vector2(.5f,.5f);child.pivot=new Vector2(.5f,.5f);
        child.localScale=Vector3.one;child.localRotation=Quaternion.identity;
        child.sizeDelta=new Vector2(230,120);child.anchoredPosition=new Vector2(335,200);
        child.ForceUpdateRectTransforms();Canvas.ForceUpdateCanvases();
    }
    static void ApplyUndo(RectTransform child)
    {
        var before=AnchorScene.Capture(child);var after=AnchorScene.Apply(before,Pt(1,1),Pt(1,1));
        Check(after.state.anchorMin.Same(Pt(1,1))&&AnchorScene.NearBox(before.observed,after.observed),"Actual uGUI reanchor");
        Canvas.ForceUpdateCanvases();child.ForceUpdateRectTransforms();
        Check(AnchorScene.NearBox(AnchorScene.Capture(child).observed,before.observed),"Native canvas update geometry");
        Undo.PerformUndo();child.ForceUpdateRectTransforms();Canvas.ForceUpdateCanvases();
        Check(AnchorScene.Capture(child).state.Same(before.state),"Actual uGUI Undo");
    }
    public static void Verify()
    {
        string output=Environment.GetEnvironmentVariable("HPR_ANCHOR_UGUI_OUT")??"";
        Check(Application.isBatchMode&&Directory.Exists(output)&&
              Directory.GetParent(Application.dataPath).FullName==Environment.GetEnvironmentVariable("HPR_ANCHOR_UGUI_PROJECT"),"Exact isolated project");
        var root=new GameObject("Private Canvas",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
        root.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;
        var rt=(RectTransform)root.transform;rt.sizeDelta=new Vector2(1000,600);
        var parent=new GameObject("Private manual parent",typeof(RectTransform),typeof(CanvasGroup)).GetComponent<RectTransform>();
        parent.SetParent(rt,false);parent.anchorMin=parent.anchorMax=new Vector2(.5f,.5f);parent.sizeDelta=new Vector2(1000,600);
        var child=new GameObject("Private leaf",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image)).GetComponent<RectTransform>();
        child.SetParent(parent,false);
        try
        {
            Setup(child);ApplyUndo(child);
            UnityEngine.Object.DestroyImmediate(child.GetComponent<Image>());
            child.gameObject.AddComponent<RawImage>();Setup(child);ApplyUndo(child);
            UnityEngine.Object.DestroyImmediate(child.GetComponent<RawImage>());
            child.gameObject.AddComponent<Text>();Setup(child);ApplyUndo(child);
            Check(typeof(Image).Assembly.GetName().Name=="UnityEngine.UI","Exact supported uGUI assembly");
            var snapshot=AnchorScene.Capture(child);
            var layout=parent.gameObject.AddComponent<HorizontalLayoutGroup>();
            Refuse(()=>AnchorScene.Apply(snapshot,Pt(0,0),Pt(0,0)),"Parent layout group refuses apply");
            UnityEngine.Object.DestroyImmediate(layout);Setup(child);
            var fitter=child.gameObject.AddComponent<ContentSizeFitter>();
            Refuse(()=>AnchorScene.Capture(child),"Content fitter refuses capture");
            UnityEngine.Object.DestroyImmediate(fitter);Setup(child);
            var tracker=new DrivenRectTransformTracker();
            tracker.Add(parent,child,DrivenTransformProperties.Anchors);
            Refuse(()=>AnchorScene.Capture(child),"Actual driven rect refuses capture");
            tracker.Clear();Setup(child);
            // Real prefab instance is an explicitly excluded authoring context.
            const string asset="Assets/PrivateAnchorFixture.prefab";
            Check(!File.Exists(asset),"Fresh private prefab fixture");
            var prefab=PrefabUtility.SaveAsPrefabAsset(child.gameObject,asset);
            Check(prefab!=null,"Private prefab fixture saved");
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(prefab,parent);
            try{Refuse(()=>AnchorScene.Capture((RectTransform)instance.transform),"Actual prefab instance refused");}
            finally{UnityEngine.Object.DestroyImmediate(instance);}
            using(var w=new StreamWriter(new FileStream(Path.Combine(output,"result.txt"),FileMode.CreateNew,FileAccess.Write)))
                w.WriteLine("HPR_ANCHOR_UGUI_PASS "+Application.unityVersion+" checks="+checks);
            Debug.Log("HPR_ANCHOR_UGUI_PASS "+Application.unityVersion+" checks="+checks);
        }
        finally{Undo.ClearUndo(child);UnityEngine.Object.DestroyImmediate(root);}
    }
}
#endif
