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
        static byte[] Bytes(string path,int limit=MaxBytes)
        {
            Ordinary(path,false);
            // Reject empty/special/oversized inputs before opening, then check the
            // actual open stream. This is a cooperative saved-file inspection,
            // not a race-proof sandbox against malicious concurrent replacement.
            long expected=new FileInfo(path).Length;
            if(expected<1||expected>limit)throw new IOException("Input size outside supported scope.");
            using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))
            {
                long n=f.Length;if(n!=expected)throw new IOException("Input changed.");
                var bytes=new byte[(int)n];int at=0;
                while(at<bytes.Length){int k=f.Read(bytes,at,bytes.Length-at);if(k==0)throw new IOException("Input changed.");at+=k;}
                if(f.ReadByte()!=-1)throw new IOException("Input changed.");
                return bytes;
            }
        }
        // Observe actual package.json identities in bounded immediate ordinary
        // directories, not assumptions from directory names. Never follow links.
        // Repeat exact observed bytes/statuses before accepting a saved snapshot.
        static EmbeddedInventory Embedded(string packages,out string signature)
        {
            const int MaxEntries=512,MaxManifestBytes=65536,MaxTotalBytes=8388608;
            var result=new EmbeddedInventory();
            var entries=Directory.EnumerateFileSystemEntries(packages).Take(MaxEntries+1)
                .OrderBy(x=>x,StringComparer.Ordinal).ToArray();
            if(entries.Length>MaxEntries)throw new IOException("Package inventory exceeds entry bound.");
            int total=0;
            var stamps=new StringBuilder();
            Action<string> add=value=>stamps.Append(value.Length).Append(':').Append(value);
            foreach(string path in entries)
            {
                string name=Path.GetFileName(path);
                if(name=="manifest.json"||name=="packages-lock.json")continue;
                add(name);
                try
                {
                    var attrs=File.GetAttributes(path);
                    if((attrs&FileAttributes.ReparsePoint)!=0){result.Unreadable++;add("linked");continue;}
                    if((attrs&FileAttributes.Directory)==0){add("non-directory");continue;}
                    var file=Path.Combine(path,"package.json");
                    try
                    {
                        var bytes=Bytes(file,MaxManifestBytes);
                        total+=bytes.Length;
                        if(total>MaxTotalBytes)throw new InventoryLimitException();
                        using(var hash=System.Security.Cryptography.SHA256.Create())
                            add(Convert.ToBase64String(hash.ComputeHash(bytes)));
                        result.Add(LockReview.ParseEmbeddedManifest(new UTF8Encoding(false,true).GetString(bytes),name));
                    }
                    catch(FileNotFoundException){add("no manifest");}
                    catch(DirectoryNotFoundException){add("no manifest");}
                    catch(FormatException){result.Unreadable++;add("malformed");}
                    catch(DecoderFallbackException){result.Unreadable++;add("invalid encoding");}
                }
                catch(InventoryLimitException){throw new IOException("Package inventory exceeds byte bound.");}
                catch(IOException){result.Unreadable++;add("unreadable");}
                catch(UnauthorizedAccessException){result.Unreadable++;add("unreadable");}
            }
            signature=stamps.ToString();return result;
        }
        sealed class InventoryLimitException:Exception {}
        static string Hash(byte[] bytes)
        {
            using(var h=System.Security.Cryptography.SHA256.Create())
                return Convert.ToBase64String(h.ComputeHash(bytes));
        }
        // The conventional path observations belong to the same captured identity.
        static Dictionary<string,string> Conventional(string packages,SavedPair pair)
        {
            var inventory=new Dictionary<string,string>(StringComparer.Ordinal);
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
            return inventory;
        }
        static bool SameInventory(Dictionary<string,string> a,Dictionary<string,string> b)
            =>a.Count==b.Count&&a.All(x=>b.TryGetValue(x.Key,out var value)&&value==x.Value);
        static string Identity(byte[] m,byte[] l,string embedded,Dictionary<string,string> conventional)
        {
            var b=new StringBuilder();
            Action<string> add=value=>b.Append(value.Length.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append(':').Append(value);
            add(Hash(m));add(Hash(l));add(embedded);
            foreach(var x in conventional.OrderBy(x=>x.Key,StringComparer.Ordinal)){add(x.Key);add(x.Value);}
            return Hash(Encoding.UTF8.GetBytes(b.ToString()));
        }
        internal static bool SameCapture(SavedPair a,SavedPair b)
            =>a!=null&&b!=null&&!string.IsNullOrEmpty(a.CaptureIdentity)&&a.CaptureIdentity==b.CaptureIdentity;
        public static SavedPair Read(string packages,out Dictionary<string,string> inventory)
        {
            DirectoryChain(packages);
            string mp=Path.Combine(packages,"manifest.json"),lp=Path.Combine(packages,"packages-lock.json");
            var m=Bytes(mp);var l=Bytes(lp);
            var utf=new UTF8Encoding(false,true);
            var pair=LockReview.Parse(utf.GetString(m),utf.GetString(l));
            inventory=Conventional(packages,pair);
            pair.Embedded=Embedded(packages,out var before);
            Embedded(packages,out var after);
            var second=Conventional(packages,pair);
            DirectoryChain(packages);
            if(before!=after||!SameInventory(inventory,second)||!m.SequenceEqual(Bytes(mp))||!l.SequenceEqual(Bytes(lp)))
                throw new IOException("Input changed during capture.");
            pair.CaptureIdentity=Identity(m,l,before,inventory);
            return pair;
        }
    }
}
