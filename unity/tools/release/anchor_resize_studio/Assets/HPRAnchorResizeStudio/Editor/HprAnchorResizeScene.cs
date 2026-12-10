// Copyright (c) Multiverse. Original private evaluation source.
#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HPR.AnchorResizeStudio
{
    public sealed class SceneSnapshot
    {
        public readonly RectTransform target,parent;
        public readonly AnchorState state;
        public readonly Pair parentSize;
        public readonly Rect parentRect;
        public readonly Bounds2 observed;
        public readonly float z;
        internal SceneSnapshot(RectTransform target,RectTransform parent,AnchorState state,Bounds2 observed)
        {
            this.target=target;this.parent=parent;this.state=state;this.observed=observed;
            parentRect=parent.rect;parentSize=new Pair(parentRect.width,parentRect.height);z=target.localPosition.z;
        }
    }

    public static class AnchorScene
    {
        static Pair P(Vector2 v)=>new Pair(v.x,v.y);
        static Vector2 V(Pair p)=>new Vector2((float)p.x,(float)p.y);
        static bool SameRect(Rect a,Rect b)=>a.x.Equals(b.x)&&a.y.Equals(b.y)&&a.width.Equals(b.width)&&a.height.Equals(b.height);
        static bool Near(double a,double b)=>Math.Abs(a-b)<=.025+1e-7*Math.Max(Math.Abs(a),Math.Abs(b));
        static bool NearPair(Pair a,Pair b)=>Near(a.x,b.x)&&Near(a.y,b.y);
        public static bool NearBox(Bounds2 a,Bounds2 b)=>NearPair(a.min,b.min)&&NearPair(a.max,b.max);
        static bool Unit(Vector3 s)=>s.x.Equals(1f)&&s.y.Equals(1f)&&s.z.Equals(1f);
        static bool Identity(Quaternion q)=>q.x.Equals(0f)&&q.y.Equals(0f)&&q.z.Equals(0f)&&Math.Abs(q.w).Equals(1f);
        static bool Finite(float x)=>!float.IsNaN(x)&&!float.IsInfinity(x);

        static bool Allowed(Component c,bool leaf)
        {
            if(c==null)return false;
            if(c is RectTransform||c is CanvasRenderer||(!leaf&&(c is Transform||c is Canvas||c is CanvasGroup)))return true;
            // Do not load or depend on a particular uGUI package version.
            // Only these built-in simple graphics and passive parent helpers.
            var type=c.GetType();
            if(type.Assembly.GetName().Name!="UnityEngine.UI")return false;
            switch(type.FullName)
            {
                case "UnityEngine.UI.Image":
                case "UnityEngine.UI.RawImage":
                case "UnityEngine.UI.Text": return true;
                case "UnityEngine.UI.CanvasScaler":
                case "UnityEngine.UI.GraphicRaycaster": return !leaf;
                default:return false;
            }
        }

        static void Eligibility(RectTransform target)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Use the tool in Edit Mode only.");
            if(target==null||!(target.parent is RectTransform)||target.childCount!=0)
                throw new InvalidOperationException("Select a leaf RectTransform with a RectTransform parent.");
            var go=target.gameObject;var scene=go.scene;
            if(!scene.IsValid()||!scene.isLoaded||scene!=SceneManager.GetActiveScene()||
               EditorSceneManager.IsPreviewScene(scene)||PrefabStageUtility.GetCurrentPrefabStage()!=null||
               EditorUtility.IsPersistent(target)||PrefabUtility.IsPartOfPrefabInstance(target)||!go.activeInHierarchy)
                throw new InvalidOperationException("Use an active, ordinary scene object outside prefab instances and Prefab Mode.");
            if(!Unit(target.localScale)||!Identity(target.localRotation)||!Finite(target.localPosition.z)||
               Math.Abs(target.localPosition.z)>AnchorMath.MaxOffset||target.drivenByObject!=null)
                throw new InvalidOperationException("Only a non-driven, unit-scale, unrotated leaf with finite depth is supported.");
            for(Transform t=target;t!=null;t=t.parent)
            {
                if((t.hideFlags&(HideFlags.NotEditable|HideFlags.DontSave))!=0||
                   (t.gameObject.hideFlags&(HideFlags.NotEditable|HideFlags.DontSave))!=0||
                   PrefabUtility.IsPartOfPrefabInstance(t)||EditorUtility.IsPersistent(t))
                    throw new InvalidOperationException("Hidden, noneditable or prefab hierarchy is not supported.");
                if(!Finite(t.localScale.x)||!Finite(t.localScale.y)||!Finite(t.localScale.z)||
                   t.localScale.x==0||t.localScale.y==0||t.localScale.z==0)
                    throw new InvalidOperationException("Singular or non-finite hierarchy scale.");
                foreach(var c in t.GetComponents<Component>())
                    if(!Allowed(c,t==target))
                        throw new InvalidOperationException("Unsupported hierarchy component: "+(c==null?"missing script":c.GetType().Name)+
                            ". Layout drivers, animation and custom scripts are excluded.");
            }
        }

        public static Bounds2 Observe(RectTransform target,RectTransform parent)
        {
            var corners=new Vector3[4];target.GetWorldCorners(corners);
            var p=parent.rect.min;
            var lower=new Pair(double.PositiveInfinity,double.PositiveInfinity);
            var upper=new Pair(double.NegativeInfinity,double.NegativeInfinity);
            foreach(var c in corners)
            {
                Vector3 v=parent.InverseTransformPoint(c);
                if(!Finite(v.x)||!Finite(v.y)||!Finite(v.z))throw new InvalidOperationException("Non-finite observed rectangle.");
                var x=(double)v.x-p.x;var y=(double)v.y-p.y;
                lower=new Pair(Math.Min(lower.x,x),Math.Min(lower.y,y));upper=new Pair(Math.Max(upper.x,x),Math.Max(upper.y,y));
            }
            return new Bounds2(lower,upper);
        }
        public static SceneSnapshot Capture(RectTransform target)
        {
            Eligibility(target);
            var parent=(RectTransform)target.parent;
            var state=new AnchorState(P(target.anchorMin),P(target.anchorMax),P(target.pivot),P(target.offsetMin),P(target.offsetMax));
            var observed=Observe(target,parent);
            var snapshot=new SceneSnapshot(target,parent,state,observed);
            var calculated=AnchorMath.At(state,snapshot.parentSize);
            if(!calculated.HasArea||!NearBox(calculated,observed))
                throw new InvalidOperationException("Observed native geometry disagrees with the supported simple rectangle model.");
            return snapshot;
        }
        static SceneSnapshot Fresh(SceneSnapshot saved)
        {
            if(saved==null||saved.target==null||saved.parent==null)
                throw new InvalidOperationException("Capture an eligible scene object first.");
            var current=Capture(saved.target);
            if(current.parent!=saved.parent||!current.state.Same(saved.state)||!SameRect(current.parentRect,saved.parentRect)||
               !current.z.Equals(saved.z)||!NearBox(current.observed,saved.observed))
                throw new InvalidOperationException("Source geometry changed. Capture again before applying.");
            return current;
        }
        public static bool IsCurrent(SceneSnapshot saved,out string reason)
        {try{Fresh(saved);reason=null;return true;}catch(Exception ex){reason=ex.Message;return false;}}
        public static SceneSnapshot Apply(SceneSnapshot saved,Pair min,Pair max)
        {
            var current=Fresh(saved);
            var proposed=AnchorMath.Preserve(current.state,current.parentSize,min,max);
            if(current.state.Same(proposed))return current;
            var t=current.target;
            Undo.IncrementCurrentGroup();
            int group=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Apply Anchor Resize Studio");
            Undo.RegisterCompleteObjectUndo(t,"Apply Anchor Resize Studio");
            try
            {
                t.anchorMin=V(proposed.anchorMin);t.anchorMax=V(proposed.anchorMax);
                t.sizeDelta=V(proposed.SizeDelta);t.anchoredPosition=V(proposed.AnchoredPosition);
                t.ForceUpdateRectTransforms();
                var result=Capture(t);
                if(result.parent!=current.parent||!SameRect(result.parentRect,current.parentRect)||
                   !result.z.Equals(current.z)||!result.state.pivot.Same(current.state.pivot)||
                   !result.state.anchorMin.Same(P(V(proposed.anchorMin)))||!result.state.anchorMax.Same(P(V(proposed.anchorMax)))||
                   !NearPair(result.state.offsetMin,proposed.offsetMin)||!NearPair(result.state.offsetMax,proposed.offsetMax)||
                   !NearBox(result.observed,current.observed))
                    throw new InvalidOperationException("Native post-apply geometry check failed.");
                Undo.CollapseUndoOperations(group);return result;
            }
            catch(Exception original)
            {
                Undo.RevertAllDownToGroup(group);
                var restored=Capture(t);
                if(!restored.state.Same(current.state)||!NearBox(restored.observed,current.observed))
                    throw new InvalidOperationException("Apply failed and exact restoration could not be verified.",original);
                throw new InvalidOperationException("Apply refused; original rectangle restored. "+original.Message,original);
            }
        }
    }
}
#endif
