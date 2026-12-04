// Copyright (c) Multiverse. Original private evaluation tool.
// Pure observation comparison and bounded portable text; no Unity API calls.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace HPR.ClipBindingMatrix
{
    internal sealed class SnapshotAsset
    {
        public readonly string Guid, Path, Label;
        public readonly long LocalId;
        public SnapshotAsset(string guid,long localId,string path,string label)
        { Guid=guid;LocalId=localId;Path=path;Label=label; }
        public string Key=>Guid+":"+LocalId.ToString(CultureInfo.InvariantCulture);
    }

    internal sealed class SnapshotCurve
    {
        public readonly string Path, Assembly, Type, Property, Kind;
        public readonly int Flags;
        readonly string[] states;
        public SnapshotCurve(string path,string assembly,string type,string property,string kind,int flags,IEnumerable<string> codes)
        {
            Path=path;Assembly=assembly;Type=type;Property=property;Kind=kind;Flags=flags;
            states=codes==null?null:codes.Take(BindingSnapshots.MaxRoots+1).ToArray();
        }
        public int Count=>states==null?-1:states.Length;
        public string Code(int i)=>states[i];
        public Tuple<string,string,string,string,string,int> Key=>Tuple.Create(Path,Assembly,Type,Property,Kind,Flags);
        public string Description=>
            (Path==""?"(root)":Path)+" · "+Assembly+":"+Type+" · "+Property+" · "+Kind+
            ((Flags&2)!=0?" / discrete":"")+((Flags&4)!=0?" / managed reference":"");
    }

    internal sealed class BindingSnapshot
    {
        public readonly string Editor;
        public readonly SnapshotAsset Clip;
        readonly SnapshotAsset[] roots;
        readonly SnapshotCurve[] curves;
        internal BindingSnapshot(string editor,SnapshotAsset clip,SnapshotAsset[] roots,SnapshotCurve[] curves)
        { Editor=editor;Clip=clip;this.roots=(SnapshotAsset[])roots.Clone();this.curves=(SnapshotCurve[])curves.Clone(); }
        public int RootCount=>roots.Length;
        public int CurveCount=>curves.Length;
        public SnapshotAsset Root(int i)=>roots[i];
        public SnapshotCurve Curve(int i)=>curves[i];
    }

    internal sealed class BindingChange
    {
        public readonly SnapshotAsset Root;
        public readonly SnapshotCurve Curve;
        public readonly string Change,Before,After;
        public BindingChange(SnapshotAsset root,SnapshotCurve curve,string change,string before,string after)
        {Root=root;Curve=curve;Change=change;Before=before;After=after;}
    }

    internal sealed class BindingComparison
    {
        public readonly string Error;
        public readonly int Unchanged,UnchangedNonResolved;
        readonly BindingChange[] changes;
        internal BindingComparison(string error,int unchanged,int unchangedNonResolved,BindingChange[] changes)
        { Error=error;Unchanged=unchanged;UnchangedNonResolved=unchangedNonResolved;this.changes=changes; }
        public bool Comparable=>Error==null;
        public int Count=>changes.Length;
        public BindingChange At(int i)=>changes[i];
        public int CountChange(string kind)=>changes.Count(c=>c.Change==kind);
    }

    internal static class BindingSnapshots
    {
        public const int MaxRoots=6,MaxCurves=256,MaxText=2*1024*1024;
        const string Header="HPR_CLIP_BINDING_OBSERVATIONS\t1";
        static readonly HashSet<string> Codes=new HashSet<string>(StringComparer.Ordinal){
            "RESOLVED","PATH_MISSING","COMPONENT_MISSING","AMBIGUOUS_PATH","AMBIGUOUS_COMPONENT",
            "SCOPE_REVIEW","BINDING_REVIEW","NATIVE_UNRESOLVED","NATIVE_TARGET_REVIEW","NATIVE_REVIEW"
        };
        static void Require(bool ok,string why){if(!ok)throw new FormatException(why);}
        static bool TextOK(string s,int max,bool empty=false)
        {
            if(s==null||s.Length>max||(!empty&&s.Length==0))return false;
            for(int i=0;i<s.Length;i++)
            {
                char c=s[i];
                if(char.IsControl(c)&&c!='\t'&&c!='\r'&&c!='\n')return false;
                if(char.IsHighSurrogate(c))
                {if(i+1==s.Length||!char.IsLowSurrogate(s[++i]))return false;}
                else if(char.IsLowSurrogate(c))return false;
            }
            return true;
        }
        static void AssetOK(SnapshotAsset a,bool root)
        {
            Require(a!=null&&a.Guid!=null&&a.Guid.Length==32&&a.Guid.Any(c=>c!='0')&&
                a.Guid.All(c=>(c>='0'&&c<='9')||(c>='a'&&c<='f'))&&a.LocalId!=0,"Invalid asset identity.");
            Require(TextOK(a.Path,1024)&&a.Path.StartsWith("Assets/",StringComparison.Ordinal)&&
                !a.Path.Contains("\\")&&a.Path.Split('/').All(x=>x!=""&&x!="."&&x!="..")&&
                (!root||a.Path.EndsWith(".prefab",StringComparison.OrdinalIgnoreCase))&&
                TextOK(a.Label,512),"Invalid asset label or path.");
        }
        static void CurveOK(SnapshotCurve c,int n)
        {
            Require(c!=null&&TextOK(c.Path,512,true)&&TextOK(c.Assembly,512)&&TextOK(c.Type,1024)&&
                TextOK(c.Property,1024)&&(c.Kind=="Numeric"||c.Kind=="Object reference")&&c.Flags>=0&&c.Flags<=7,
                "Invalid or unidentifiable curve binding.");
            Require((c.Kind=="Object reference")==((c.Flags&1)!=0),"Curve kind conflicts with object-reference flag.");
            Require(c.Count==n,"Wrong curve cell count.");
            for(int i=0;i<n;i++)Require(c.Code(i)!=null&&Codes.Contains(c.Code(i)),"Unknown cell state.");
        }
        public static BindingSnapshot Create(string editor,SnapshotAsset clip,IEnumerable<SnapshotAsset> roots,IEnumerable<SnapshotCurve> curves)
        {
            Require(TextOK(editor,128),"Invalid Editor version.");
            AssetOK(clip,false);
            Require(roots!=null&&curves!=null,"Missing snapshot inputs.");
            var rr=roots.Take(MaxRoots+1).ToArray();var cc=curves.Take(MaxCurves+1).ToArray();
            Require(rr.Length>=2&&rr.Length<=MaxRoots&&cc.Length<=MaxCurves,"Snapshot exceeds root or curve scope.");
            foreach(var r in rr)AssetOK(r,true);
            Require(rr.Select(r=>r.Key).Distinct(StringComparer.Ordinal).Count()==rr.Length,"Duplicate prefab identity.");
            foreach(var c in cc)CurveOK(c,rr.Length);
            Require(cc.Select(c=>c.Key).Distinct().Count()==cc.Length,"Duplicate or ambiguous exact curve identity.");
            // Sort roots with their corresponding cells; sort rows by the full binding key.
            var order=Enumerable.Range(0,rr.Length).OrderBy(i=>rr[i].Key,StringComparer.Ordinal).ToArray();
            var sorted=cc.OrderBy(c=>c.Path,StringComparer.Ordinal).ThenBy(c=>c.Assembly,StringComparer.Ordinal)
                .ThenBy(c=>c.Type,StringComparer.Ordinal).ThenBy(c=>c.Property,StringComparer.Ordinal)
                .ThenBy(c=>c.Kind,StringComparer.Ordinal).ThenBy(c=>c.Flags)
                .Select(c=>new SnapshotCurve(c.Path,c.Assembly,c.Type,c.Property,c.Kind,c.Flags,order.Select(i=>c.Code(i)))).ToArray();
            return new BindingSnapshot(editor,clip,order.Select(i=>rr[i]).ToArray(),sorted);
        }
        static string Escape(string s)=>s.Replace("\\","\\\\").Replace("\t","\\t").Replace("\r","\\r").Replace("\n","\\n");
        static string Unescape(string s)
        {
            var b=new StringBuilder(s.Length);
            for(int i=0;i<s.Length;i++)
            {
                char c=s[i];
                if(c!='\\'){b.Append(c);continue;}
                Require(++i<s.Length,"Truncated field escape.");
                switch(s[i])
                {
                    case '\\':b.Append('\\');break;
                    case 't':b.Append('\t');break;
                    case 'r':b.Append('\r');break;
                    case 'n':b.Append('\n');break;
                    default:throw new FormatException("Unknown field escape.");
                }
            }
            return b.ToString();
        }
        static string N(long x)=>x.ToString(CultureInfo.InvariantCulture);
        static void Line(StringBuilder b,params string[] fields)
        {
            b.Append(string.Join("\t",fields.Select(Escape)));b.Append('\n');
            Require(b.Length<=MaxText,"Snapshot text limit exceeded.");
        }
        static void WriteAsset(StringBuilder b,string kind,SnapshotAsset a)
            =>Line(b,kind,a.Guid,N(a.LocalId),a.Path,a.Label);
        public static string Write(BindingSnapshot s)
        {
            Require(s!=null,"No baseline captured.");
            var b=new StringBuilder();b.Append(Header).Append('\n');
            Line(b,"EDITOR",s.Editor);WriteAsset(b,"CLIP",s.Clip);Line(b,"ROOTS",N(s.RootCount));
            for(int i=0;i<s.RootCount;i++)WriteAsset(b,"ROOT",s.Root(i));
            Line(b,"CURVES",N(s.CurveCount));
            for(int i=0;i<s.CurveCount;i++)
            {
                var c=s.Curve(i);
                Line(b,new[]{"CURVE",c.Path,c.Assembly,c.Type,c.Property,c.Kind,N(c.Flags)}
                    .Concat(Enumerable.Range(0,s.RootCount).Select(j=>c.Code(j))).ToArray());
            }
            return b.ToString();
        }
        static long ReadLong(string s)
        {
            long x;
            Require(long.TryParse(s,NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out x)&&N(x)==s,
                "Invalid canonical integer.");
            return x;
        }
        static int ReadCount(string s,int min,int max)
        {
            long n=ReadLong(s);Require(n>=min&&n<=max,"Count outside supported scope.");return (int)n;
        }
        public static BindingSnapshot Read(string text)
        {
            Require(text!=null&&text.Length>0&&text.Length<=MaxText,"Missing or oversized snapshot text.");
            // Accept LF/CRLF transport only; escaped field CR remains distinguishable.
            string normalized=text.Replace("\r\n","\n");
            Require(!normalized.Contains("\r"),"Unexpected carriage return.");
            Require(normalized.Count(c=>c=='\n')<=5+MaxRoots+MaxCurves,"Too many snapshot records.");
            var lines=normalized.Split('\n');
            int end=lines.Length;
            if(end>0&&lines[end-1]=="")end--;
            Require(end>=7&&end<=5+MaxRoots+MaxCurves&&lines[0]==Header,"Unsupported or malformed snapshot header.");
            int at=1;
            Func<string,int,string[]> next=(tag,n)=>{
                Require(at<end,"Truncated snapshot.");
                var f=lines[at++].Split('\t');
                Require(f.Length==n&&f[0]==tag,"Unexpected snapshot record or field count.");
                for(int i=1;i<f.Length;i++)f[i]=Unescape(f[i]);
                return f;
            };
            Func<string,SnapshotAsset> readAsset=tag=>{
                var f=next(tag,5);return new SnapshotAsset(f[1],ReadLong(f[2]),f[3],f[4]);
            };
            var editor=next("EDITOR",2)[1];var clip=readAsset("CLIP");
            int roots=ReadCount(next("ROOTS",2)[1],2,MaxRoots);
            var rr=new SnapshotAsset[roots];
            for(int i=0;i<roots;i++)rr[i]=readAsset("ROOT");
            int count=ReadCount(next("CURVES",2)[1],0,MaxCurves);
            var cc=new SnapshotCurve[count];
            for(int i=0;i<count;i++)
            {
                var f=next("CURVE",7+roots);
                cc[i]=new SnapshotCurve(f[1],f[2],f[3],f[4],f[5],ReadCount(f[6],0,7),f.Skip(7));
            }
            Require(at==end,"Extra snapshot records.");
            return Create(editor,clip,rr,cc);
        }
        static bool Missing(string code)=>code=="PATH_MISSING"||code=="COMPONENT_MISSING";
        static string Transition(string a,string b)
        {
            if(b=="RESOLVED")return "NOW_RESOLVED";
            if(a=="RESOLVED")return Missing(b)?"RESOLUTION_LOST":"RESOLUTION_UNCERTAIN";
            if(Missing(b))return "MISSING_CHANGED";
            return "REVIEW_CHANGED";
        }
        static BindingComparison Refuse(string why)=>new BindingComparison(why,0,0,new BindingChange[0]);
        public static BindingComparison Compare(BindingSnapshot before,BindingSnapshot after)
        {
            if(before==null||after==null)return Refuse("Capture a valid baseline and current inspection.");
            if(before.Editor!=after.Editor)return Refuse("Different Editor versions; recapture the baseline in this version.");
            if(before.Clip.Key!=after.Clip.Key)return Refuse("Different clip asset or subasset identity.");
            if(before.RootCount!=after.RootCount)return Refuse("Different selected prefab identity set.");
            for(int i=0;i<before.RootCount;i++)
                if(before.Root(i).Key!=after.Root(i).Key)return Refuse("Different selected prefab identity set.");
            var old=Enumerable.Range(0,before.CurveCount).Select(before.Curve).ToDictionary(c=>c.Key);
            var now=Enumerable.Range(0,after.CurveCount).Select(after.Curve).ToDictionary(c=>c.Key);
            var changes=new List<BindingChange>();int same=0,sameIssues=0;
            // Each snapshot is already canonical. Removed rows and added/current rows
            // are separate; a new binding is never guessed to be a renamed old one.
            for(int i=0;i<before.CurveCount;i++)
            {
                var c=before.Curve(i);if(now.ContainsKey(c.Key))continue;
                for(int j=0;j<before.RootCount;j++)changes.Add(new BindingChange(after.Root(j),c,"CURVE_REMOVED",c.Code(j),""));
            }
            for(int i=0;i<after.CurveCount;i++)
            {
                var c=after.Curve(i);SnapshotCurve o;
                bool existed=old.TryGetValue(c.Key,out o);
                for(int j=0;j<after.RootCount;j++)
                {
                    var b=c.Code(j);
                    if(!existed){changes.Add(new BindingChange(after.Root(j),c,"CURVE_ADDED","",b));continue;}
                    var a=o.Code(j);
                    if(a==b){same++;if(a!="RESOLVED")sameIssues++;continue;}
                    changes.Add(new BindingChange(after.Root(j),c,Transition(a,b),a,b));
                }
            }
            return new BindingComparison(null,same,sameIssues,changes.ToArray());
        }
    }
}
