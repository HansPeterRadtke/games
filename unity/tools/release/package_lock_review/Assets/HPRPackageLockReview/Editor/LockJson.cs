// Original bounded JSON reader for offline Unity package observations.
// No external JSON package, no I/O, no source strings in errors.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
namespace HPR.PackageLockReview
{
    internal sealed class LockJson
    {
        const int MaxChars=1048576, MaxDepth=32, MaxValues=40000;
        readonly string s;
        int i,values;
        LockJson(string text){s=text;}
        static FormatException Bad()=>new FormatException("Malformed or unsupported bounded JSON.");
        public static Dictionary<string,object> Parse(string text)
        {
            if(text==null||text.Length==0||text.Length>MaxChars)throw Bad();
            var p=new LockJson(text);
            if(text[0]=='\ufeff')p.i++;
            var result=p.Value(0) as Dictionary<string,object>;
            p.Space();
            if(result==null||p.i!=text.Length)throw Bad();
            return result;
        }
        void Space(){while(i<s.Length&&(s[i]==' '||s[i]=='\t'||s[i]=='\n'||s[i]=='\r'))i++;}
        bool Take(char c){Space();if(i<s.Length&&s[i]==c){i++;return true;}return false;}
        void Need(char c){if(!Take(c))throw Bad();}
        object Value(int depth)
        {
            if(depth>MaxDepth||++values>MaxValues)throw Bad();
            Space();if(i>=s.Length)throw Bad();
            char c=s[i];
            if(c=='{')
            {
                i++;var d=new Dictionary<string,object>(StringComparer.Ordinal);
                if(Take('}'))return d;
                do{
                    Space();if(i>=s.Length||s[i]!='"')throw Bad();
                    string k=StringValue();Need(':');
                    if(d.ContainsKey(k))throw Bad();
                    d.Add(k,Value(depth+1));
                }while(Take(','));
                Need('}');return d;
            }
            if(c=='[')
            {
                i++;var a=new List<object>();
                if(Take(']'))return a;
                do{a.Add(Value(depth+1));}while(Take(','));
                Need(']');return a;
            }
            if(c=='"')return StringValue();
            if(c=='t'){Word("true");return true;}
            if(c=='f'){Word("false");return false;}
            if(c=='n'){Word("null");return null;}
            // Retain numeric syntax but only integer values are supported for depth.
            int start=i;
            if(s[i]=='-')i++;
            if(i>=s.Length)throw Bad();
            if(s[i]=='0')i++;
            else {
                if(s[i]<'1'||s[i]>'9')throw Bad();
                while(i<s.Length&&s[i]>='0'&&s[i]<='9')i++;
            }
            bool integer=true;
            if(i<s.Length&&s[i]=='.'){integer=false;i++;Digits();}
            if(i<s.Length&&(s[i]=='e'||s[i]=='E'))
            {integer=false;i++;if(i<s.Length&&(s[i]=='+'||s[i]=='-'))i++;Digits();}
            long n;
            if(integer&&long.TryParse(s.Substring(start,i-start),NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out n))return n;
            return new NonInteger();
        }
        sealed class NonInteger {}
        void Digits()
        {
            int start=i;
            while(i<s.Length&&s[i]>='0'&&s[i]<='9')i++;
            if(i==start)throw Bad();
        }
        void Word(string w)
        {
            if(i+w.Length>s.Length||string.CompareOrdinal(s,i,w,0,w.Length)!=0)throw Bad();
            i+=w.Length;
        }
        int Hex()
        {
            if(i+4>s.Length)throw Bad();
            int n=0;
            for(int j=0;j<4;j++)
            {
                char c=s[i++];int v=c>='0'&&c<='9'?c-'0':c>='a'&&c<='f'?c-'a'+10:c>='A'&&c<='F'?c-'A'+10:-1;
                if(v<0)throw Bad();n=n*16+v;
            }
            return n;
        }
        string StringValue()
        {
            if(s[i++]!='"')throw Bad();var b=new StringBuilder();
            while(i<s.Length)
            {
                char c=s[i++];
                if(c=='"')
                {
                    var r=b.ToString();
                    for(int j=0;j<r.Length;j++)
                        if(char.IsHighSurrogate(r[j])){if(++j>=r.Length||!char.IsLowSurrogate(r[j]))throw Bad();}
                        else if(char.IsLowSurrogate(r[j]))throw Bad();
                    return r;
                }
                if(c<' ')throw Bad();
                if(c!='\\')b.Append(c);
                else
                {
                    if(i>=s.Length)throw Bad();
                    switch(s[i++])
                    {
                        case '"':b.Append('"');break;case '\\':b.Append('\\');break;case '/':b.Append('/');break;
                        case 'b':b.Append('\b');break;case 'f':b.Append('\f');break;case 'n':b.Append('\n');break;
                        case 'r':b.Append('\r');break;case 't':b.Append('\t');break;case 'u':b.Append((char)Hex());break;
                        default:throw Bad();
                    }
                }
                if(b.Length>8192)throw Bad();
            }
            throw Bad();
        }
    }
}
