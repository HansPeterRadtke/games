// Private fixture in a new empty isolated Unity project. Never buyer Assets.
#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using HPR.AnchorResizeStudio;

public static class HprAnchorNativeQa
{
    static int checks;
    static string Output=>Environment.GetEnvironmentVariable("HPR_ANCHOR_OUT")??"";
    static void Scope()
    {
        if(!Application.isBatchMode||!Directory.Exists(Output)||
           Directory.GetParent(Application.dataPath).FullName!=Environment.GetEnvironmentVariable("HPR_ANCHOR_PROJECT"))
            throw new InvalidOperationException("Exact isolated batch project required.");
    }
    static void Check(bool v,string m){checks++;if(!v)throw new InvalidOperationException(m);}
    static Pair P(Vector2 v)=>new Pair(v.x,v.y);
    static Vector2 V(Pair p)=>new Vector2((float)p.x,(float)p.y);
    static Pair Pt(double x,double y)=>new Pair(x,y);
    static void Write(string name,string text)
    {using(var w=new StreamWriter(new FileStream(Path.Combine(Output,name),FileMode.CreateNew,FileAccess.Write)))w.WriteLine(text);}
    static RectTransform Make(string name,RectTransform parent=null)
    {
        var t=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
        if(parent!=null)t.SetParent(parent,false);
        t.localScale=Vector3.one;t.localRotation=Quaternion.identity;return t;
    }
    static void Setup(RectTransform t,AnchorState s)
    {
        t.anchorMin=V(s.anchorMin);t.anchorMax=V(s.anchorMax);t.pivot=V(s.pivot);
        t.sizeDelta=V(s.SizeDelta);t.anchoredPosition=V(s.AnchoredPosition);
        t.ForceUpdateRectTransforms();
    }
    // Independent observed geometry from actual world corners.
    static Bounds2 Observe(RectTransform t,RectTransform parent)
    {
        var corners=new Vector3[4];t.GetWorldCorners(corners);
        var bottom=parent.InverseTransformPoint(corners[0])-new Vector3(parent.rect.xMin,parent.rect.yMin,0);
        var top=parent.InverseTransformPoint(corners[2])-new Vector3(parent.rect.xMin,parent.rect.yMin,0);
        return new Bounds2(Pt(bottom.x,bottom.y),Pt(top.x,top.y));
    }
    static void Match(Bounds2 a,Bounds2 b,string m)
    {
        Check(Math.Abs(a.min.x-b.min.x)<.06&&Math.Abs(a.min.y-b.min.y)<.06&&
            Math.Abs(a.max.x-b.max.x)<.06&&Math.Abs(a.max.y-b.max.y)<.06,m);
    }
    static void Refuse(Action a,string m)
    {
        try{a();}catch(InvalidOperationException){Check(true,m);return;}
        throw new Exception("Expected native refusal "+m);
    }
    public static void Verify()
    {
        Scope();checks=0;
        var parent=Make("Private QA Parent");var child=Make("Private QA Rectangle",parent);
        try
        {
            parent.anchorMin=parent.anchorMax=Vector2.zero;parent.pivot=new Vector2(.27f,.73f);
            parent.sizeDelta=new Vector2(1000,600);parent.localRotation=Quaternion.Euler(0,0,17);
            parent.localScale=new Vector3(1.3f,.8f,1);
            Setup(child,AnchorMath.Example());
            var snap=AnchorScene.Capture(child);var reference=snap.parentSize;
            var old=Observe(child,parent);
            Match(old,new Bounds2(Pt(720,440),Pt(950,560)),"native example exact lower-left bounds");
            var preview=AnchorMath.Compare(snap.state,reference,Pt(1,1),Pt(1,1),Pt(600,510),Pt(1500,540));
            Check(preview.cases[1].beforeStatus=="Outside parent"&&preview.cases[1].proposedStatus=="Within parent","known compact example");
            foreach(var c in preview.cases)
            {
                parent.sizeDelta=V(c.parentSize);parent.ForceUpdateRectTransforms();child.ForceUpdateRectTransforms();
                Match(Observe(child,parent),c.before,"actual original at "+c.name);
            }
            parent.sizeDelta=V(reference);parent.ForceUpdateRectTransforms();child.ForceUpdateRectTransforms();
            Match(Observe(child,parent),old,"original geometry restored after native resizing");
            snap=AnchorScene.Capture(child);
            var applied=AnchorScene.Apply(snap,Pt(1,1),Pt(1,1));
            Match(Observe(child,parent),old,"native apply preserves reference");
            Check(applied.state.anchorMin.Same(Pt(1,1))&&applied.state.anchorMax.Same(Pt(1,1)),"native anchors actually changed");
            foreach(var c in preview.cases)
            {
                parent.sizeDelta=V(c.parentSize);parent.ForceUpdateRectTransforms();child.ForceUpdateRectTransforms();
                Match(Observe(child,parent),c.proposed,"actual proposed at "+c.name);
            }
            parent.sizeDelta=V(reference);parent.ForceUpdateRectTransforms();child.ForceUpdateRectTransforms();
            Undo.PerformUndo();child.ForceUpdateRectTransforms();
            var restored=AnchorScene.Capture(child);
            Check(restored.state.Same(snap.state),"actual Unity Undo restores exact anchor/pivot/offset properties");
            Match(Observe(child,parent),old,"actual Unity Undo restores geometry");
            // Refuse stale snapshot, unsupported components/scale, nested children.
            var stale=AnchorScene.Capture(child);child.anchoredPosition+=Vector2.one;
            var edited=AnchorScene.Capture(child);
            Refuse(()=>AnchorScene.Apply(stale,Pt(0,0),Pt(0,0)),"stale source refused");
            Check(AnchorScene.Capture(child).state.Same(edited.state),"stale refusal leaves changed source intact");
            Setup(child,AnchorMath.Example());var oldParent=AnchorScene.Capture(child);
            parent.sizeDelta=new Vector2(900,600);
            Refuse(()=>AnchorScene.Apply(oldParent,Pt(0,0),Pt(0,0)),"stale parent refused");
            parent.sizeDelta=new Vector2(1000,600);
            child.localScale=new Vector3(2,1,1);Refuse(()=>AnchorScene.Capture(child),"scaled child refused");child.localScale=Vector3.one;
            child.localRotation=Quaternion.Euler(0,0,10);Refuse(()=>AnchorScene.Capture(child),"rotated child refused");child.localRotation=Quaternion.identity;
            var nested=Make("Nested",child);Refuse(()=>AnchorScene.Capture(child),"non-leaf refused");UnityEngine.Object.DestroyImmediate(nested.gameObject);
            var c3=parent.gameObject.AddComponent<Animator>();Refuse(()=>AnchorScene.Capture(child),"ancestor animator refused");UnityEngine.Object.DestroyImmediate(c3);
            child.gameObject.SetActive(false);Refuse(()=>AnchorScene.Capture(child),"inactive object refused");child.gameObject.SetActive(true);
            // Real native geometry, including noncenter pivots and stretch anchor pairs.
            var rng=new System.Random(893);
            double R(double a,double b)=>a+(b-a)*rng.NextDouble();
            Pair P2(double a,double b)=>Pt(R(a,b),R(a,b));
            for(int i=0;i<140;i++)
            {
                var size=P2(200,1600);parent.sizeDelta=V(size);parent.pivot=V(P2(0,1));parent.ForceUpdateRectTransforms();
                var a=P2(0,.6);var b=a+Pair.Mul(Pt(1,1)-a,P2(0,1));var pivot=P2(0,1);
                var edge=P2(-50,200);var end=edge+P2(180,420);
                var src=new AnchorState(a,b,pivot,edge-Pair.Mul(size,a),end-Pair.Mul(size,b));
                Setup(child,src);var source=AnchorScene.Capture(child);var observed=Observe(child,parent);
                Match(observed,AnchorMath.At(source.state,source.parentSize),"native source "+i);
                var m=P2(0,.6);var n=m+Pair.Mul(Pt(1,1)-m,P2(0,1));var plan=AnchorMath.Preserve(source.state,source.parentSize,m,n);
                // Only 12 actual Undo transactions; independent geometry witness
                // for the remaining cases directly sets the predicted representation.
                if(i<12)
                {
                    AnchorScene.Apply(source,m,n);Match(Observe(child,parent),observed,"native apply "+i);
                    Undo.PerformUndo();child.ForceUpdateRectTransforms();
                    Check(AnchorScene.Capture(child).state.Same(source.state),"native undo "+i);
                }
                else Setup(child,plan);
                if(i<12)Setup(child,plan);
                var larger=source.parentSize+P2(5,350);
                parent.sizeDelta=V(larger);parent.ForceUpdateRectTransforms();child.ForceUpdateRectTransforms();
                var actualSize=P(parent.rect.size);
                Match(Observe(child,parent),AnchorMath.At(plan,actualSize),"actual resized rectangle "+i);
            }
            Write("teaching-comparison.json",JsonUtility.ToJson(preview,true));
            Write("result.txt","HPR_ANCHOR_NATIVE_PASS "+Application.unityVersion+" checks="+checks+" randomized=140");
            Debug.Log("HPR_ANCHOR_NATIVE_PASS "+Application.unityVersion+" checks="+checks);
        }
        finally{Undo.ClearUndo(child);UnityEngine.Object.DestroyImmediate(parent.gameObject);}
    }
    public static void Export()
    {
        Scope();string p=Environment.GetEnvironmentVariable("HPR_ANCHOR_ARCHIVE")??"";
        Check(Path.IsPathRooted(p)&&!File.Exists(p),"New private archive only.");
#pragma warning disable 0618
        AssetDatabase.ExportPackage("Assets/HPRAnchorResizeStudio",p,ExportPackageOptions.Recurse);
#pragma warning restore 0618
        Check(File.Exists(p),"Native export missing.");Debug.Log("HPR_ANCHOR_EXPORT_PASS");
    }
}
#endif
