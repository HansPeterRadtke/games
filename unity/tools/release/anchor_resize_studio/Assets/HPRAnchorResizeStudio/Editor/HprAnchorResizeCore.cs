// Copyright (c) Multiverse. Original private evaluation source.
using System;

namespace HPR.AnchorResizeStudio
{
    [Serializable]
    public struct Pair
    {
        public double x,y;
        public Pair(double x,double y){this.x=x;this.y=y;}
        public static Pair operator +(Pair a,Pair b)=>new Pair(a.x+b.x,a.y+b.y);
        public static Pair operator -(Pair a,Pair b)=>new Pair(a.x-b.x,a.y-b.y);
        public static Pair Mul(Pair a,Pair b)=>new Pair(a.x*b.x,a.y*b.y);
        public static Pair Div(Pair a,Pair b)=>new Pair(a.x/b.x,a.y/b.y);
        public bool Same(Pair b)=>x.Equals(b.x)&&y.Equals(b.y);
    }

    [Serializable]
    public struct Bounds2
    {
        public Pair min,max;
        public Bounds2(Pair min,Pair max){this.min=min;this.max=max;}
        public Pair Size=>max-min;
        public bool HasArea=>Size.x>0&&Size.y>0;
        public bool Same(Bounds2 b)=>min.Same(b.min)&&max.Same(b.max);
    }

    [Serializable]
    public struct AnchorState
    {
        public Pair anchorMin,anchorMax,pivot,offsetMin,offsetMax;
        public AnchorState(Pair min,Pair max,Pair pivot,Pair low,Pair high)
        {anchorMin=min;anchorMax=max;this.pivot=pivot;offsetMin=low;offsetMax=high;}
        public Pair SizeDelta=>offsetMax-offsetMin;
        public Pair AnchoredPosition=>offsetMin+Pair.Mul(pivot,SizeDelta);
        public bool Same(AnchorState b)=>anchorMin.Same(b.anchorMin)&&anchorMax.Same(b.anchorMax)&&
            pivot.Same(b.pivot)&&offsetMin.Same(b.offsetMin)&&offsetMax.Same(b.offsetMax);
    }

    [Serializable]
    public sealed class ResizeCase
    {
        public string name;
        public Pair parentSize;
        public Bounds2 before,proposed;
        public string beforeStatus,proposedStatus;
    }

    [Serializable]
    public sealed class AnchorComparison
    {
        public string schema="hpr-anchor-resize-studio-v1";
        public Pair referenceParent;
        public AnchorState before,proposed;
        public ResizeCase[] cases;
    }

    public static class AnchorMath
    {
        public const double MaxDimension=100000,MaxOffset=200000;
        static bool Finite(double x)=>!double.IsNaN(x)&&!double.IsInfinity(x);
        static bool Between(double n,double lo,double hi)=>Finite(n)&&n>=lo&&n<=hi;
        static bool Both(Pair a,double lo,double hi)=>Between(a.x,lo,hi)&&Between(a.y,lo,hi);
        public static void ValidateSize(Pair s)
        {if(!Both(s,1,MaxDimension))throw new ArgumentException("Parent width and height must be finite, from 1 to 100000 local units.");}
        public static void ValidateAnchors(Pair low,Pair high)
        {if(!Both(low,0,1)||!Both(high,0,1)||low.x>high.x||low.y>high.y)throw new ArgumentException("Anchor min/max must be ordered values from zero to one.");}
        public static void Validate(AnchorState s)
        {
            ValidateAnchors(s.anchorMin,s.anchorMax);
            if(!Both(s.pivot,0,1)||!Both(s.offsetMin,-MaxOffset,MaxOffset)||!Both(s.offsetMax,-MaxOffset,MaxOffset))
                throw new ArgumentException("Pivot or offsets are outside the supported finite bounds.");
        }
        // Coordinates measured from the parent's lower-left, independent of parent pivot.
        // An inverted or collapsed predicted box is retained rather than normalized away.
        public static Bounds2 At(AnchorState s,Pair size)
        {
            Validate(s);ValidateSize(size);
            return new Bounds2(Pair.Mul(size,s.anchorMin)+s.offsetMin,Pair.Mul(size,s.anchorMax)+s.offsetMax);
        }
        public static AnchorState Preserve(AnchorState old,Pair reference,Pair min,Pair max)
        {
            ValidateAnchors(min,max);
            var box=At(old,reference);
            if(!box.HasArea)throw new ArgumentException("The captured rectangle must have positive width and height.");
            var proposed=new AnchorState(min,max,old.pivot,box.min-Pair.Mul(reference,min),box.max-Pair.Mul(reference,max));
            Validate(proposed);
            return proposed;
        }
        public static string Status(Bounds2 b,Pair parent)
        {
            if(!b.HasArea)return "Collapsed / inverted";
            const double tolerance=0.00001;
            return b.min.x < -tolerance || b.min.y < -tolerance ||
                b.max.x>parent.x+tolerance||b.max.y>parent.y+tolerance ? "Outside parent" : "Within parent";
        }
        static ResizeCase Case(string name,AnchorState old,AnchorState proposed,Pair size)
        {
            var a=At(old,size);var b=At(proposed,size);
            return new ResizeCase{name=name,parentSize=size,before=a,proposed=b,beforeStatus=Status(a,size),proposedStatus=Status(b,size)};
        }
        public static AnchorComparison Compare(AnchorState old,Pair reference,Pair min,Pair max,Pair compact,Pair wide)
        {
            var proposed=Preserve(old,reference,min,max);
            return new AnchorComparison{referenceParent=reference,before=old,proposed=proposed,
                cases=new[]{Case("Reference",old,proposed,reference),Case("Compact",old,proposed,compact),Case("Wide",old,proposed,wide)}};
        }
        public static AnchorState Example()
        {
            // Fixed center anchors with a top-right rectangle at 1000 x 600.
            // At 600 x 510 it overflows on the right; right/top anchors retain margins.
            return new AnchorState(new Pair(.5,.5),new Pair(.5,.5),new Pair(.5,.5),new Pair(220,140),new Pair(450,260));
        }
    }
}
