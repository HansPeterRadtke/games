// Private executable QA only.
using System;
using HPR.AnchorResizeStudio;
static class CoreTests
{
    static int checks;
    static void Check(bool v,string m){checks++;if(!v)throw new Exception(m);}
    static bool Near(double a,double b)=>Math.Abs(a-b)<1e-8;
    static bool Near(Pair a,Pair b)=>Near(a.x,b.x)&&Near(a.y,b.y);
    static bool Near(Bounds2 a,Bounds2 b)=>Near(a.min,b.min)&&Near(a.max,b.max);
    static Pair Pt(double x,double y)=>new Pair(x,y);
    // Independent representation, using interpolated anchor at pivot, then
    // Unity-style anchored position and sizeDelta (not AnchorMath.At).
    static Bounds2 Oracle(AnchorState s,Pair size)
    {
        double sx=size.x*(s.anchorMax.x-s.anchorMin.x)+s.offsetMax.x-s.offsetMin.x;
        double sy=size.y*(s.anchorMax.y-s.anchorMin.y)+s.offsetMax.y-s.offsetMin.y;
        double px=size.x*((1-s.pivot.x)*s.anchorMin.x+s.pivot.x*s.anchorMax.x)+(1-s.pivot.x)*s.offsetMin.x+s.pivot.x*s.offsetMax.x;
        double py=size.y*((1-s.pivot.y)*s.anchorMin.y+s.pivot.y*s.anchorMax.y)+(1-s.pivot.y)*s.offsetMin.y+s.pivot.y*s.offsetMax.y;
        return new Bounds2(Pt(px-s.pivot.x*sx,py-s.pivot.y*sy),Pt(px+(1-s.pivot.x)*sx,py+(1-s.pivot.y)*sy));
    }
    static void Reject(Action a,string label)
    {
        try{a();}catch(ArgumentException){Check(true,label);return;}
        throw new Exception("Invalid input accepted: "+label);
    }
    static void Main()
    {
        var example=AnchorMath.Example();var reference=Pt(1000,600);
        var report=AnchorMath.Compare(example,reference,Pt(1,1),Pt(1,1),Pt(600,510),Pt(1500,540));
        Check(Near(report.cases[0].before,new Bounds2(Pt(720,440),Pt(950,560))),"example original");
        Check(Near(report.cases[0].before,report.cases[0].proposed),"reference equal");
        Check(report.cases[1].beforeStatus=="Outside parent"&&report.cases[1].proposedStatus=="Within parent","compact overflow and corrected margin");
        Check(Near(report.cases[1].proposed,new Bounds2(Pt(320,350),Pt(550,470))),"compact exact margins");
        Check(Near(report.proposed.SizeDelta,Pt(230,120))&&Near(report.proposed.AnchoredPosition,Pt(-165,-100)),"reference transform representation");
        var stretch=AnchorMath.Compare(example,reference,Pt(0,0),Pt(1,1),Pt(600,100),Pt(1500,900));
        Check(stretch.cases[1].proposedStatus=="Collapsed / inverted","inverted shrink not silently normalized");
        Check(AnchorMath.Status(new Bounds2(Pt(0,0),Pt(1,1)),Pt(1,1))=="Within parent","exact boundary fits");
        Check(AnchorMath.Status(new Bounds2(Pt(0,0),Pt(0,1)),Pt(1,1))=="Collapsed / inverted","zero dimension");
        Check(AnchorMath.Status(new Bounds2(Pt(-1,0),Pt(1,1)),Pt(1,1))=="Outside parent","negative edge");
        foreach(var p in new[]{Pt(0,1),Pt(1,-1),Pt(double.NaN,1),Pt(1,double.PositiveInfinity),Pt(1,100001)})
            Reject(()=>AnchorMath.At(example,p),"invalid parent");
        foreach(var p in new[]{Pt(-.1,0),Pt(0,1.1),Pt(double.NaN,0),Pt(1,double.PositiveInfinity)})
            Reject(()=>AnchorMath.Preserve(example,reference,p,Pt(1,1)),"invalid anchors");
        Reject(()=>AnchorMath.Preserve(example,reference,Pt(.8,.3),Pt(.5,.4)),"unordered anchors");
        var invalid=example;invalid.offsetMax=invalid.offsetMin;
        Reject(()=>AnchorMath.Preserve(invalid,reference,Pt(0,0),Pt(1,1)),"collapsed reference");
        invalid=example;invalid.pivot=Pt(2,0);
        Reject(()=>AnchorMath.At(invalid,reference),"invalid pivot");
        invalid=example;invalid.offsetMin=Pt(double.NaN,0);
        Reject(()=>AnchorMath.At(invalid,reference),"nonfinite offset");
        invalid=example;invalid.offsetMax=Pt(200001,0);
        Reject(()=>AnchorMath.At(invalid,reference),"over-bound offset");
        var rng=new Random(41293);
        double R(double a,double b)=>a+rng.NextDouble()*(b-a);
        Pair P(double a,double b)=>Pt(R(a,b),R(a,b));
        for(int i=0;i<1200;i++)
        {
            var parent=P(1,4000);var low=P(0,1);var high=low+Pair.Mul(Pt(1,1)-low,P(0,1));
            var p=P(0,1);var edge=P(-100,6000);var child=new Bounds2(edge,edge+P(.01,2000));
            var src=new AnchorState(low,high,p,child.min-Pair.Mul(low,parent),child.max-Pair.Mul(high,parent));
            var a=P(0,1);var b=a+Pair.Mul(Pt(1,1)-a,P(0,1));
            var proposed=AnchorMath.Preserve(src,parent,a,b);
            Check(Near(AnchorMath.At(src,parent),child),"input reference case "+i);
            Check(Near(Oracle(proposed,parent),child)&&Near(AnchorMath.At(proposed,parent),child),"preserves geometry "+i);
            Check(proposed.pivot.Same(p)&&proposed.anchorMin.Same(a)&&proposed.anchorMax.Same(b),"exact anchors and pivot "+i);
            var target=P(1,8000);var shift=target-parent;
            var expected=new Bounds2(child.min+Pair.Mul(shift,a),child.max+Pair.Mul(shift,b));
            Check(Near(Oracle(proposed,target),expected)&&Near(AnchorMath.At(proposed,target),expected),"resized proposed "+i);
            Check(Near(Oracle(src,target),AnchorMath.At(src,target)),"resized original "+i);
            var undo=AnchorMath.Preserve(proposed,parent,low,high);
            Check(Near(undo.offsetMin,src.offsetMin)&&Near(undo.offsetMax,src.offsetMax),"inverse parameterization "+i);
            var data=AnchorMath.Compare(src,parent,a,b,target,Pt(8000,4000));
            Check(data.before.Same(src)&&Near(data.cases[0].before,data.cases[0].proposed)&&Near(data.cases[1].proposed,expected),"reproducible report "+i);
        }
        Console.WriteLine("HPR_ANCHOR_CORE_PASS assertions="+checks+" randomized=1200");
    }
}
