// Copyright (c) Multiverse. Original private evaluation source.
// AI-assisted original: OpenAI ChatGPT. No third-party implementation.
using System;
using System.Collections.Generic;

namespace HPR.CameraFrameLab
{
    [Serializable] public struct FramePoint
    {
        public double x,y,z;
        public FramePoint(double x,double y,double z){this.x=x;this.y=y;this.z=z;}
    }
    [Serializable] public struct FrameRect
    {
        public double left,bottom,right,top;
        public FrameRect(double l,double b,double r,double t){left=l;bottom=b;right=r;top=t;}
        public bool Fits(double margin)
        {return left>=margin-1e-10&&bottom>=margin-1e-10&&right<=1-margin+1e-10&&top<=1-margin+1e-10;}
    }
    [Serializable] public sealed class FrameCase
    {
        public string name;
        public double aspect,requiredLens;
        public FrameRect current,proposed;
        public bool currentFits,proposedFits;
    }
    [Serializable] public sealed class FrameReport
    {
        public string schema="hpr-camera-frame-lab-v1";
        public bool orthographic,depthValid,canFit;
        public double currentLens,proposedLens,margin,nearest,farthest,nearClip,farClip;
        public int cornerCount;
        public string reason;
        public FrameCase[] cases;
    }
    public static class FrameMath
    {
        public const int MaxPoints=512;
        public const double MaxMagnitude=1000000,MaxOrtho=100000,MinOrtho=.001,MinFov=1,MaxFov=179;
        public static bool Finite(double d)=>!double.IsNaN(d)&&!double.IsInfinity(d);
        static void Require(bool v,string m){if(!v)throw new ArgumentException(m);}
        static double HalfHeight(bool ortho,double lens,double z)
        {return ortho?lens:z*Math.Tan(lens*Math.PI/360);}
        public static FrameRect Project(IReadOnlyList<FramePoint> points,bool ortho,double lens,double aspect)
        {
            Require(points!=null&&points.Count>0&&points.Count<=MaxPoints,"Invalid corner count.");
            Require(Finite(aspect)&&aspect>=.1&&aspect<=10,"Aspect must be between 0.1 and 10.");
            Require(Finite(lens)&&lens>=(ortho?MinOrtho:MinFov)&&lens<=(ortho?MaxOrtho:MaxFov),"Lens outside supported range.");
            var r=new FrameRect(double.PositiveInfinity,double.PositiveInfinity,double.NegativeInfinity,double.NegativeInfinity);
            foreach(var p in points)
            {
                Require(Finite(p.x)&&Finite(p.y)&&Finite(p.z)&&p.z>0&&Math.Abs(p.x)<=MaxMagnitude&&Math.Abs(p.y)<=MaxMagnitude&&p.z<=MaxMagnitude,"Corner is not in the supported positive-depth range.");
                double h=HalfHeight(ortho,lens,p.z),x=.5+.5*p.x/(h*aspect),y=.5+.5*p.y/h;
                Require(Finite(x)&&Finite(y),"Projection not finite.");
                r.left=Math.Min(r.left,x);r.bottom=Math.Min(r.bottom,y);
                r.right=Math.Max(r.right,x);r.top=Math.Max(r.top,y);
            }
            return r;
        }
        public static FrameReport Solve(IReadOnlyList<FramePoint> points,bool ortho,double lens,double near,double far,double margin,double currentAspect,double customAspect)
        {
            Require(points!=null&&points.Count>0&&points.Count<=MaxPoints,"Invalid corner count.");
            Require(Finite(near)&&Finite(far)&&near>0&&far>near&&far<=MaxMagnitude,"Unsupported clipping planes.");
            Require(Finite(lens)&&lens>=(ortho?MinOrtho:MinFov)&&lens<=(ortho?MaxOrtho:MaxFov),"Lens outside supported range.");
            Require(Finite(margin)&&margin>=0&&margin<=.4,"Margin must be between zero and 40 percent on each edge.");
            double[] aspects={currentAspect,16d/9,9d/16,customAspect};
            string[] names={"Current","Landscape 16:9","Portrait 9:16","Custom"};
            foreach(double a in aspects)Require(Finite(a)&&a>=.1&&a<=10,"Aspect must be between 0.1 and 10.");
            double nearest=double.PositiveInfinity,farthest=double.NegativeInfinity;
            foreach(var p in points)
            {
                Require(Finite(p.x)&&Finite(p.y)&&Finite(p.z)&&Math.Abs(p.x)<=MaxMagnitude&&Math.Abs(p.y)<=MaxMagnitude&&Math.Abs(p.z)<=MaxMagnitude,"Non-finite or excessively large corner.");
                nearest=Math.Min(nearest,p.z);farthest=Math.Max(farthest,p.z);
            }
            var report=new FrameReport{orthographic=ortho,currentLens=lens,proposedLens=lens,margin=margin,nearest=nearest,farthest=farthest,
                nearClip=near,farClip=far,cornerCount=points.Count,depthValid=nearest>=near&&farthest<=far,cases=new FrameCase[0]};
            if(!report.depthValid)
            {report.reason="Selected bounds cross the near/far clipping planes. A lens change cannot solve depth; no lens edit offered.";return report;}
            var cases=new FrameCase[aspects.Length];
            double required=ortho?MinOrtho:MinFov;
            for(int i=0;i<aspects.Length;i++)
            {
                double half=0;
                foreach(var p in points)
                {
                    double extent=Math.Max(Math.Abs(p.y),Math.Abs(p.x)/aspects[i])/(1-2*margin);
                    half=Math.Max(half,ortho?extent:extent/p.z);
                }
                // A tiny outward numerical reserve is applied to the proposed lens, not to the required value.
                double fit=ortho?half:2*Math.Atan(half)*180/Math.PI;
                cases[i]=new FrameCase{name=names[i],aspect=aspects[i],requiredLens=fit,current=Project(points,ortho,lens,aspects[i])};
                cases[i].currentFits=cases[i].current.Fits(margin);
                required=Math.Max(required,fit);
            }
            double limit=ortho?MaxOrtho:MaxFov;
            report.proposedLens=Math.Min(limit,Math.Max(lens,required*(1+1e-6)));
            report.canFit=required<=limit;
            foreach(var c in cases)
            {
                c.proposed=Project(points,ortho,report.proposedLens,c.aspect);
                c.proposedFits=c.proposed.Fits(margin);report.canFit&=c.proposedFits;
            }
            report.cases=cases;
            report.reason=report.canFit?(report.proposedLens==lens?"Current lens already fits all modeled cases.":"One wider lens fits all modeled cases at this fixed pose."):"Required framing exceeds the supported lens limit; no edit offered.";
            return report;
        }
        public static FramePoint[] TeachingPoints()
        {
            // Fixed, camera-local example: wide subject at varying depth.
            var result=new FramePoint[8];int i=0;
            foreach(double x in new[]{-4.0,4.0})foreach(double y in new[]{-1.5,1.5})foreach(double z in new[]{8.0,10.0})result[i++]=new FramePoint(x,y,z);
            return result;
        }
    }
}
