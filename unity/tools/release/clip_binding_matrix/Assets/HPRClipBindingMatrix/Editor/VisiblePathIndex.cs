// Original pure path-resolution core. No Unity runtime or Editor dependency.
using System;
using System.Collections.Generic;

namespace HPR.ClipBindingMatrix
{
    internal enum PathResolution { Resolved, Missing, Ambiguous, Invalid, ScopeReview }

    // Snapshot one visible hierarchy once. A duplicate intermediate segment
    // remains ambiguous even if exactly one branch contains the requested leaf.
    internal sealed class VisiblePathIndex<T> where T : class
    {
        sealed class Node
        {
            public readonly T value;
            public readonly Dictionary<string,Node> children = new Dictionary<string,Node>(StringComparer.Ordinal);
            public Node(T v){value=v;}
        }

        readonly Node root;
        readonly int maxPath;
        public string HoldReason { get; private set; }

        public VisiblePathIndex(T input,Func<T,int> count,Func<T,int,T> child,Func<T,string> name,int maxNodes,int maxPath)
        {
            this.maxPath=maxPath;
            if(input==null||count==null||child==null||name==null||maxNodes<1||maxPath<1)
            {HoldReason="Invalid hierarchy inspection scope.";return;}
            root=new Node(input);
            var pending=new Stack<Node>();pending.Push(root);
            int seen=1;
            while(pending.Count>0)
            {
                var parent=pending.Pop();
                int n=count(parent.value);
                if(n<0||n>maxNodes-seen)
                {HoldReason="Hierarchy exceeds bounded inspection.";return;}
                for(int i=0;i<n;i++)
                {
                    T value=child(parent.value,i);
                    string segment=value==null?null:name(value);
                    if(string.IsNullOrEmpty(segment)||segment.Contains("/"))
                    {HoldReason="An empty or slash-containing hierarchy name is not an unambiguous Unity path.";return;}
                    var node=new Node(value);
                    if(parent.children.ContainsKey(segment))parent.children[segment]=null;
                    else parent.children.Add(segment,node);
                    pending.Push(node);
                    seen++;
                }
            }
        }

        public PathResolution Resolve(string path,out T target)
        {
            target=null;
            if(HoldReason!=null)return PathResolution.ScopeReview;
            if(path==null||path.Length>maxPath)return PathResolution.Invalid;
            var node=root;
            if(path.Length==0){target=node.value;return PathResolution.Resolved;}
            var segments=path.Split('/');
            // Validate the entire input before traversal. An invalid suffix is
            // not a definite missing target merely because an earlier name is absent.
            foreach(var part in segments)if(part.Length==0)return PathResolution.Invalid;
            foreach(var part in segments)
            {
                Node next;
                if(!node.children.TryGetValue(part,out next))return PathResolution.Missing;
                if(next==null)return PathResolution.Ambiguous;
                node=next;
            }
            target=node.value;return PathResolution.Resolved;
        }
    }
}
