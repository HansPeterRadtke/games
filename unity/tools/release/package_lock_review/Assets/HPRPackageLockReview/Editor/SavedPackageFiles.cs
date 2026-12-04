// Original bounded read-only saved package input reader; no Unity API calls.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
namespace HPR.PackageLockReview
{
    internal static class SavedPackageFiles
    {
        const int MaxBytes=1048576;
        static void Ordinary(string path,bool directory)
        {
            var f=File.GetAttributes(path);
            if((f&FileAttributes.ReparsePoint)!=0||((f&FileAttributes.Directory)!=0)!=directory)
                throw new IOException("Linked or wrong-kind input.");
        }
        static void DirectoryChain(string dir)
        {
            var d=new DirectoryInfo(Path.GetFullPath(dir));
            while(d!=null){Ordinary(d.FullName,true);d=d.Parent;}
        }
        static byte[] Bytes(string path)
        {
            Ordinary(path,false);
            // Reject empty/special/oversized inputs before opening, then check the
            // actual open stream. This is a cooperative saved-file inspection,
            // not a race-proof sandbox against malicious concurrent replacement.
            long expected=new FileInfo(path).Length;
            if(expected<1||expected>MaxBytes)throw new IOException("Input size outside supported scope.");
            using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))
            {
                long n=f.Length;if(n!=expected)throw new IOException("Input changed.");
                var bytes=new byte[(int)n];int at=0;
                while(at<bytes.Length){int k=f.Read(bytes,at,bytes.Length-at);if(k==0)throw new IOException("Input changed.");at+=k;}
                if(f.ReadByte()!=-1)throw new IOException("Input changed.");
                return bytes;
            }
        }
        public static SavedPair Read(string packages,out Dictionary<string,string> inventory)
        {
            DirectoryChain(packages);
            string mp=Path.Combine(packages,"manifest.json"),lp=Path.Combine(packages,"packages-lock.json");
            var m=Bytes(mp);var l=Bytes(lp);
            var utf=new UTF8Encoding(false,true);
            var pair=LockReview.Parse(utf.GetString(m),utf.GetString(l));
            inventory=new Dictionary<string,string>(StringComparer.Ordinal);
            foreach(var p in pair.Locked.Where(x=>x.Value.Source=="embedded"))
            {
                var path=Path.Combine(packages,p.Key);
                try
                {
                    var a=File.GetAttributes(path);
                    inventory[p.Key]=(a&FileAttributes.ReparsePoint)!=0?"linked":(a&FileAttributes.Directory)!=0?"ordinary":"non-directory";
                }
                catch(FileNotFoundException){inventory[p.Key]="absent";}
                catch(DirectoryNotFoundException){inventory[p.Key]="absent";}
                catch(IOException){inventory[p.Key]="unknown";}
                catch(UnauthorizedAccessException){inventory[p.Key]="unknown";}
            }
            if(!m.SequenceEqual(Bytes(mp))||!l.SequenceEqual(Bytes(lp)))throw new IOException("Input changed during capture.");
            return pair;
        }
    }
}
