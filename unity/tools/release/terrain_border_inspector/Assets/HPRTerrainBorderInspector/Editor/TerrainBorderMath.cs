// Copyright (c) Multiverse. Original private evaluation implementation.
// AI-assisted original: OpenAI ChatGPT. No third-party implementation.
using System;
using System.Collections.Generic;

namespace HPR.TerrainBorders
{
    public enum Facing { PositiveX, NegativeX, PositiveZ, NegativeZ }

    [Serializable] public sealed class Footprint
    {
        public double x,z,width,length;
        public Footprint(double x,double z,double width,double length)
        { this.x=x;this.z=z;this.width=width;this.length=length; }
    }

    [Serializable] public sealed class BorderGeometry
    {
        public string status,axis;
        public double edgeA,edgeB,separation,startA,endA,startB,endB,commonStart,commonEnd;
        public bool correctSide,fullSpan,horizontalWithinTolerance,hasCommonSpan;
    }

    [Serializable] public struct HeightKnot
    {
        public double coordinate,a,b,delta;
        public HeightKnot(double coordinate,double a,double b)
        { this.coordinate=coordinate;this.a=a;this.b=b;delta=b-a; }
    }

    [Serializable] public sealed class BorderHeights
    {
        public double start,end,maxAbsolute,maxAt,signedAtMax,minDelta,maxDelta,rms;
        public int knotCount;
        public bool withinTolerance;
        public HeightKnot[] knots;
    }

    public static class TerrainBorderMath
    {
        public const int MaxResolution=4097;
        public const double MaxMagnitude=1000000,MaxTolerance=100;
        public static bool Finite(double x)=>!double.IsNaN(x)&&!double.IsInfinity(x);
        public static void Require(bool ok,string message)
        { if(!ok)throw new ArgumentException(message); }

        public static void ValidateTolerance(double value)
        { Require(Finite(value)&&value>=0&&value<=MaxTolerance,"Tolerance must be finite and between 0 and 100 world units."); }

        static void Validate(Footprint f)
        {
            Require(f!=null&&Finite(f.x)&&Finite(f.z)&&Finite(f.width)&&Finite(f.length)&&
                Math.Abs(f.x)<=MaxMagnitude&&Math.Abs(f.z)<=MaxMagnitude&&
                f.width>=.001&&f.length>=.001&&f.width<=MaxMagnitude&&f.length<=MaxMagnitude&&
                Math.Abs(f.x+f.width)<=MaxMagnitude&&Math.Abs(f.z+f.length)<=MaxMagnitude,
                "Invalid or unsupported footprint; use positive dimensions and bounded coordinates.");
        }

        public static Facing Opposite(Facing side)
        {
            switch(side)
            {
                case Facing.PositiveX:return Facing.NegativeX;
                case Facing.NegativeX:return Facing.PositiveX;
                case Facing.PositiveZ:return Facing.NegativeZ;
                case Facing.NegativeZ:return Facing.PositiveZ;
                default:throw new ArgumentException("Unknown edge direction.");
            }
        }

        public static BorderGeometry Geometry(Footprint a,Footprint b,Facing side,double tolerance)
        {
            Validate(a);Validate(b);ValidateTolerance(tolerance);
            var g=new BorderGeometry();
            bool x=side==Facing.PositiveX||side==Facing.NegativeX;
            g.axis=x?"Z":"X";
            g.startA=x?a.z:a.x;g.endA=g.startA+(x?a.length:a.width);
            g.startB=x?b.z:b.x;g.endB=g.startB+(x?b.length:b.width);
            switch(side)
            {
                case Facing.PositiveX:
                    g.edgeA=a.x+a.width;g.edgeB=b.x;g.separation=g.edgeB-g.edgeA;
                    g.correctSide=b.x+b.width*.5>a.x+a.width*.5;break;
                case Facing.NegativeX:
                    g.edgeA=a.x;g.edgeB=b.x+b.width;g.separation=g.edgeA-g.edgeB;
                    g.correctSide=b.x+b.width*.5<a.x+a.width*.5;break;
                case Facing.PositiveZ:
                    g.edgeA=a.z+a.length;g.edgeB=b.z;g.separation=g.edgeB-g.edgeA;
                    g.correctSide=b.z+b.length*.5>a.z+a.length*.5;break;
                case Facing.NegativeZ:
                    g.edgeA=a.z;g.edgeB=b.z+b.length;g.separation=g.edgeA-g.edgeB;
                    g.correctSide=b.z+b.length*.5<a.z+a.length*.5;break;
                default:throw new ArgumentException("Unknown edge direction.");
            }
            g.commonStart=Math.Max(g.startA,g.startB);g.commonEnd=Math.Min(g.endA,g.endB);
            g.hasCommonSpan=g.commonEnd>g.commonStart;
            g.fullSpan=g.hasCommonSpan&&Math.Abs(g.startA-g.startB)<=tolerance&&Math.Abs(g.endA-g.endB)<=tolerance;
            g.horizontalWithinTolerance=Math.Abs(g.separation)<=tolerance;
            g.status=!g.correctSide?"WRONG_SIDE":!g.hasCommonSpan?"NO_COMMON_SPAN":
                g.separation>tolerance?"HORIZONTAL_GAP":g.separation< -tolerance?"HORIZONTAL_OVERLAP":
                !g.fullSpan?"PARTIAL_EDGE":"FULL_EDGE_WITHIN_TOLERANCE";
            return g;
        }

        static void ValidateProfile(double start,double end,double[] values)
        {
            Require(Finite(start)&&Finite(end)&&Math.Abs(start)<=MaxMagnitude&&Math.Abs(end)<=MaxMagnitude&&end-start>=.001,
                "Unsupported edge extent.");
            Require(values!=null&&values.Length>=2&&values.Length<=MaxResolution,"Unsupported edge sample count.");
            foreach(double h in values)
                Require(Finite(h)&&Math.Abs(h)<=MaxMagnitude,"Nonfinite or excessive world height.");
        }

        static double Sample(double start,double end,double[] values,double coordinate)
        {
            double u=(coordinate-start)/(end-start)*(values.Length-1);
            u=Math.Max(0,Math.Min(values.Length-1,u));
            int i=Math.Min(values.Length-2,(int)Math.Floor(u));
            return values[i]+(values[i+1]-values[i])*(u-i);
        }

        static void AddBreakpoints(SortedSet<double> positions,double start,double end,int n,double lo,double hi)
        {
            for(int i=1;i<n-1;i++)
            {
                double x=start+(end-start)*(double)i/(n-1);
                if(x>lo&&x<hi)positions.Add(x);
            }
        }

        // Each difference segment is linear between the union of both edge grids.
        // Its absolute maximum is attained at a segment endpoint; squared integral
        // is exact for that piecewise-linear model. No resampling to the coarser grid.
        public static BorderHeights Compare(double startA,double endA,double[] a,
            double startB,double endB,double[] b,double tolerance)
        {
            ValidateProfile(startA,endA,a);ValidateProfile(startB,endB,b);ValidateTolerance(tolerance);
            double lo=Math.Max(startA,startB),hi=Math.Min(endA,endB);
            Require(hi>lo,"No common edge span.");
            var positions=new SortedSet<double>{lo,hi};
            AddBreakpoints(positions,startA,endA,a.Length,lo,hi);
            AddBreakpoints(positions,startB,endB,b.Length,lo,hi);
            var knots=new HeightKnot[positions.Count];int k=0;
            var result=new BorderHeights{start=lo,end=hi,minDelta=double.PositiveInfinity,
                maxDelta=double.NegativeInfinity,maxAt=lo,knots=knots,knotCount=knots.Length};
            double integral=0;
            foreach(double x in positions)
            {
                var point=new HeightKnot(x,Sample(startA,endA,a,x),Sample(startB,endB,b,x));
                knots[k]=point;
                if(k==0||Math.Abs(point.delta)>result.maxAbsolute)
                { result.maxAbsolute=Math.Abs(point.delta);result.maxAt=x;result.signedAtMax=point.delta; }
                result.minDelta=Math.Min(result.minDelta,point.delta);result.maxDelta=Math.Max(result.maxDelta,point.delta);
                if(k>0)
                {
                    var p=knots[k-1];double dx=x-p.coordinate;
                    integral+=dx*(p.delta*p.delta+p.delta*point.delta+point.delta*point.delta)/3;
                }
                k++;
            }
            result.rms=Math.Sqrt(Math.Max(0,integral/(hi-lo)));
            result.withinTolerance=result.maxAbsolute<=tolerance;
            return result;
        }
    }
}
