#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
namespace HPR.FocusCheckpoint
{
    public enum Verdict { Match, Mismatch, NotReady, Ambiguous, Unavailable, Invalid, Limit }
    public sealed class Observation
    {
        public Verdict verdict;
        public string expected, actual, detail;
        public int scanned;
    }
    public static class FocusCheckpointProbe
    {
        public const int Limit=10000;
        static bool Good(float x)=>!float.IsNaN(x)&&!float.IsInfinity(x);
        static bool Layout(VisualElement e)
        {
            var r=e.worldBound;
            return Good(r.x)&&Good(r.y)&&Good(r.width)&&Good(r.height)&&r.width>0&&r.height>0;
        }
        static bool Visible(VisualElement e)
        {
            for(var p=e;p!=null;p=p.parent)
                if(!p.visible||p.resolvedStyle.display==DisplayStyle.None||p.resolvedStyle.visibility==Visibility.Hidden)return false;
            return true;
        }
        static bool Within(VisualElement item,VisualElement root)
        {for(var p=item;p!=null;p=p.parent)if(ReferenceEquals(p,root))return true;return false;}
        static string Label(VisualElement item,VisualElement root)
        {
            if(item==null)return "(no panel-reported focus)";
            if(!Within(item,root))return "(focus outside selected document)";
            // Names and type only, never read text input, labels or arbitrary user data.
            return string.IsNullOrEmpty(item.name)?"(unnamed "+item.GetType().Name+")":item.name+" ("+item.GetType().Name+")";
        }
        static Observation Result(Observation o,Verdict v,string why)
        {o.verdict=v;o.detail=why;return o;}
        public static Observation Inspect(UIDocument doc,string expected,bool expectNone=false,bool includeDescendants=false)
        {
            var o=new Observation{expected=expectNone?"No panel focus":expected??"",actual="(not observed)"};
            if(doc==null||!doc.isActiveAndEnabled)return Result(o,Verdict.NotReady,"Choose an active, enabled scene UI Document.");
            return InspectRoot(doc.rootVisualElement,expected,expectNone,includeDescendants);
        }
        public static Observation InspectRoot(VisualElement root,string expected,bool expectNone=false,bool includeDescendants=false)
        {
            var o=new Observation{expected=expectNone?"No panel focus":expected??"",actual="(not observed)"};
            if(!expectNone&&(string.IsNullOrWhiteSpace(expected)||expected.Length>256))
                return Result(o,Verdict.Invalid,"Enter an exact nonempty element name (up to 256 characters).");
            if(root==null||root.panel==null||root.panel.focusController==null||!Layout(root))
                return Result(o,Verdict.NotReady,"The document is detached or has no resolved positive layout.");
            var focused=root.panel.focusController.focusedElement;
            var actual=focused as VisualElement;
            if(focused!=null&&actual==null)
            {o.actual="(unrecognized focus object)";return Result(o,Verdict.NotReady,"Panel returned a focus object outside supported VisualElements.");}
            o.actual=Label(actual,root);
            if(!Visible(root)||!root.enabledInHierarchy)
                return Result(o,Verdict.Unavailable,"The selected document is hidden or disabled.");
            if(expectNone)
                return Result(o,focused==null?Verdict.Match:Verdict.Mismatch,focused==null?"Panel reports no focused element.":"Panel reports a focused element.");
            VisualElement match=null;
            var stack=new Stack<VisualElement>();stack.Push(root);
            while(stack.Count>0)
            {
                if(++o.scanned>Limit)return Result(o,Verdict.Limit,"Tree inspection limit reached; uniqueness is not established.");
                var e=stack.Pop();
                if(string.Equals(e.name,expected,StringComparison.Ordinal))
                {
                    if(match!=null)return Result(o,Verdict.Ambiguous,"More than one element has this exact name.");
                    match=e;
                }
                for(int i=e.hierarchy.childCount-1;i>=0;i--)
                {
                    if(stack.Count>=Limit)return Result(o,Verdict.Limit,"Tree inspection limit reached.");
                    stack.Push(e.hierarchy[i]);
                }
            }
            if(match==null)return Result(o,Verdict.Unavailable,"No element has this exact name in the current document.");
            if(!ReferenceEquals(match.panel,root.panel)||!Visible(match)||!match.enabledInHierarchy)
                return Result(o,Verdict.Unavailable,"The named element is detached, hidden or disabled.");
            if(!Layout(match))return Result(o,Verdict.NotReady,"The named element has no resolved positive layout.");
            bool isMatch=ReferenceEquals(actual,match)||(includeDescendants&&actual!=null&&Within(actual,match));
            if(!match.focusable&&!includeDescendants)
                return Result(o,Verdict.Unavailable,"The named element is not focusable. Enable descendant matching only for a deliberate composite control.");
            return Result(o,isMatch?Verdict.Match:Verdict.Mismatch,isMatch?"Panel-reported focus matches the expected control.":"Panel-reported focus does not match the expected control.");
        }
    }
}
#endif
