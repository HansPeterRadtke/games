// Copyright (c) Multiverse. Original PRIVATE first-party static metadata check.
// Reads already installed Unity.Timeline.dll metadata. Never loads Unity, calls Editor,
// executes Timeline code, accepts terms, or mutates any source or assembly.
using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
public static class InspectInstalledTimelineApi
{
    private static int inspected;
    private static void Require(bool condition,string why)
    {
        if(!condition)throw new InvalidOperationException(
            "PRIVATE_INSTALLED_TIMELINE_API_METADATA_MISMATCH "+why);
        inspected++;
    }
    private static HashSet<string> Methods(MetadataReader reader,string name)
    {
        foreach(var h in reader.TypeDefinitions)
        {
            var type=reader.GetTypeDefinition(h);
            if(reader.GetString(type.Namespace)+"."+reader.GetString(type.Name)!=name)
                continue;
            return new HashSet<string>(type.GetMethods()
                .Select(x=>reader.GetString(reader.GetMethodDefinition(x).Name)),
                StringComparer.Ordinal);
        }
        throw new InvalidOperationException("Installed Timeline type missing: "+name);
    }
    public static void Main(string[] args)
    {
        if(args.Length!=1 || !Path.IsPathRooted(args[0]))
            throw new InvalidOperationException("Exact absolute installed Timeline assembly path required.");
        string full=Path.GetFullPath(args[0]);
        string prefix="/data/apps/Unity/Hub/Editor/2022.3.22f1/Editor/Data/Resources/PackageManager/ProjectTemplates/libcache/";
        Require(full.StartsWith(prefix,StringComparison.Ordinal) &&
                full.EndsWith("/ScriptAssemblies/Unity.Timeline.dll",StringComparison.Ordinal),
                "Refuse untrusted or wrong host Unity DLL");
        var info=new FileInfo(full);
        Require(info.Exists && info.Length>10000 && info.Length<30*1024*1024,
                "Installed package DLL missing or outside size bound");
        using var stream=File.OpenRead(full);
        using var pe=new PEReader(stream,PEStreamOptions.LeaveOpen);
        Require(pe.HasMetadata,"Installed DLL has no .NET metadata");
        var reader=pe.GetMetadataReader();
        var requirements=new Dictionary<string,string[]> {
            ["UnityEngine.Timeline.SignalReceiver"]=new[]{"GetReaction"},
            ["UnityEngine.Timeline.SignalEmitter"]=new[]{"get_asset"},
            ["UnityEngine.Timeline.TimelineAsset"]=new[]{"GetRootTracks","get_markerTrack"},
            ["UnityEngine.Timeline.TrackAsset"]=new[]{"GetMarkers","GetChildTracks"},
        };
        foreach(var item in requirements)
        {
            var symbols=Methods(reader,item.Key);
            foreach(string method in item.Value)
                Require(symbols.Contains(method),item.Key+"."+method);
            Console.WriteLine("INSTALLED_UNITY2022_TIMELINE_API_SOURCE_MATCH "+item.Key+
                " ["+string.Join(",",item.Value)+"]");
        }
        Console.WriteLine("ACTUAL_INSTALLED_UNITY2022_TIMELINE_ASSEMBLY_PUBLIC_API_METADATA_PASS_checks="+inspected);
        Console.WriteLine("STATIC_METADATA_ONLY_NOT_NATIVE_TIMELINE_PLAYBACK_OR_UNITY_EDITOR_ACCEPTANCE");
    }
}
