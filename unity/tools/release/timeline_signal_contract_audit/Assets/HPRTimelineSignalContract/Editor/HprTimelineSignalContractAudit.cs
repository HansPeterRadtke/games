// Copyright (c) Multiverse. Original PRIVATE first-party Editor-only source.
// No hard dependency on optional com.unity.timeline: reflection discovers actual public APIs.
// Source-scoped static review only: never mutate or execute customer Timeline/Signals.
#if UNITY_EDITOR
using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Events;
using UnityEditor;

namespace HPR.TimelineSignalContract
{
    public static class HprTimelineSignalContractScan
    {
        private static bool IsType(object obj,string fullName)
        {
            return obj!=null && obj.GetType().FullName==fullName;
        }
        private static object Call(object target,string method,params object[] args)
        {
            if(target==null)throw new InvalidOperationException("Missing Timeline reflection target.");
            var m=target.GetType().GetMethod(method,BindingFlags.Public|BindingFlags.Instance);
            if(m==null)throw new InvalidOperationException("Unavailable Timeline method: "+method);
            return m.Invoke(target,args);
        }
        private static object Get(object target,string property)
        {
            if(target==null)throw new InvalidOperationException("Missing Timeline reflection target.");
            var p=target.GetType().GetProperty(property,BindingFlags.Public|BindingFlags.Instance);
            if(p==null)throw new InvalidOperationException("Unavailable Timeline property: "+property);
            return p.GetValue(target,null);
        }
        private static IEnumerable Enumerate(object collection)
        {
            var rows=collection as IEnumerable;
            if(rows==null)throw new InvalidOperationException("Unrecognized Timeline marker collection.");
            return rows;
        }
        private static string SignalId(UnityEngine.Object asset)
        {
            if(!asset)return null;
            // A single persistent .asset can contain several distinct signal
            // sub-assets with ONE shared file GUID. GUID-only identity can
            // collapse unrelated emitters and hide a missing reaction.
            // Use Unity's persistent GUID + signed, nonzero local file ID.
            // Native Timeline tracks and SignalAsset sub-assets can have negative IDs.
            string guid;
            long localId;
            if(!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(
                    asset,out guid,out localId) ||
                string.IsNullOrEmpty(guid) || localId==0)
                return null;
            return guid+":"+localId.ToString(
                System.Globalization.CultureInfo.InvariantCulture);
        }
        private static string ObjectPath(Transform t,Transform root)
        {
            var parts=new List<string>();
            int max=0;
            while(t && t!=root && max++<48)
            {
                parts.Add(t.name);
                t=t.parent;
            }
            if(t!=root)throw new InvalidOperationException("Unbounded or detached prefab object chain.");
            parts.Add(root.name);
            parts.Reverse();
            return string.Join("/",parts.ToArray());
        }
        private static List<object> Tracks(object timeline)
        {
            var tracks=new List<object>();
            var pending=new Stack<object>();
            var marker=Get(timeline,"markerTrack");
            if(marker!=null)pending.Push(marker);
            foreach(var track in Enumerate(Call(timeline,"GetRootTracks")))
                if(track!=null)pending.Push(track);
            var seen=new HashSet<object>();
            while(pending.Count>0)
            {
                object current=pending.Pop();
                if(current==null || !seen.Add(current))continue;
                if(tracks.Count>=HprTimelineSignalContractCore.MaxEmitters)
                    throw new InvalidOperationException("More tracks than bounded source scan.");
                tracks.Add(current);
                foreach(var child in Enumerate(Call(current,"GetChildTracks")))
                    if(child!=null)pending.Push(child);
            }
            return tracks;
        }
        private static int PersistentCallCount(object evt,out int enabled)
        {
            enabled=0;
            if(evt==null)return 0;
            var reaction=evt as UnityEventBase;
            if(reaction==null)throw new InvalidOperationException("Unexpected saved UnityEvent type.");
            int total=reaction.GetPersistentEventCount();
            if(total<0 || total>HprTimelineSignalContractCore.MaxCallbacksPerReaction)
                throw new InvalidOperationException("Persistent callback count exceeds bounded reaction review.");
            for(int i=0;i<total;i++)
            {
                switch(reaction.GetPersistentListenerState(i))
                {
                    case UnityEventCallState.Off: break;
                    case UnityEventCallState.RuntimeOnly:
                    case UnityEventCallState.EditorAndRuntime: enabled++; break;
                    default: throw new InvalidOperationException("Unrecognized saved UnityEvent callback state.");
                }
            }
            return total;
        }
        private static List<object> Receivers(GameObject original)
        {
            var list=new List<object>();
            foreach(var component in original.GetComponentsInChildren<Component>(true))
            {
                if(component!=null &&
                    IsType(component,"UnityEngine.Timeline.SignalReceiver"))
                {
                    if(list.Count>HprTimelineSignalContractCore.MaxDirectors)
                        throw new InvalidOperationException("Too many receiver candidates.");
                    list.Add(component);
                }
            }
            return list;
        }
        private static void InspectDirector(PlayableDirector director,Transform root,
            string prefab,int directorOrdinal,List<object> receivers,List<SignalObservation> output)
        {
            var timeline=director.playableAsset;
            if(timeline==null)
                throw new InvalidOperationException("PlayableDirector has no playable asset; signal coverage unknown.");
            // Other PlayableAssets are not Timeline and have no SignalEmitter semantics.
            if(!IsType(timeline,"UnityEngine.Timeline.TimelineAsset"))return;
            string objectPath=ObjectPath(director.transform,root);
            var visited=new HashSet<object>();
            foreach(object track in Tracks(timeline))
            {
                var trackObject=track as UnityEngine.Object;
                string trackId=SignalId(trackObject);
                if(string.IsNullOrEmpty(trackId))
                    throw new InvalidOperationException("Cannot identify persistent Timeline TrackAsset local file ID.");
                // A signal on one track must not be treated as properly
                // bound merely because another receiver in this prefab has
                // a matching reaction. Inspect the actual saved director
                // track output binding; runtime/scene overrides remain unknown.
                object bound=director.GetGenericBinding(trackObject);
                bool boundHere=receivers.Any(x=>ReferenceEquals(x,bound));
                foreach(object marker in Enumerate(Call(track,"GetMarkers")))
                {
                    if(marker==null || !visited.Add(marker))continue;
                    if(!IsType(marker,"UnityEngine.Timeline.SignalEmitter"))continue;
                    if(output.Count>=HprTimelineSignalContractCore.MaxEmitters)
                        throw new InvalidOperationException("Signal marker scan cap exceeded.");
                    object signal=Get(marker,"asset");
                    var asset=signal as UnityEngine.Object;
                    string id=SignalId(asset);
                    bool missing=asset==null;
                    if(!missing && string.IsNullOrEmpty(id))
                        throw new InvalidOperationException("Cannot identify persistent SignalAsset GUID.");
                    int matched=0,callbacks=0,enabledCallbacks=0;
                    if(asset!=null && boundHere)
                    {
                        object reaction=Call(bound,"GetReaction",asset);
                        if(reaction!=null)
                        {
                            matched=1;
                            callbacks=PersistentCallCount(reaction,out enabledCallbacks);
                        }
                    }
                    string label=asset!=null?asset.name:"(missing SignalAsset)";
                    output.Add(new SignalObservation{
                        prefabPath=prefab,
                        directorPath=objectPath,
                        directorOrdinal=directorOrdinal,
                        signalId=id,
                        signalName=label,
                        trackId=trackId,
                        trackName=trackObject.name,
                        bindingInspected=true,
                        boundToSavedCandidateReceiver=boundHere,
                        missingSignalAsset=missing,
                        anyReceiverInPrefab=receivers.Count>0,
                        persistentReceivers=receivers.Count,
                        persistentReactionEvents=matched,
                        persistentCallbacks=callbacks,
                        persistentEnabledCallbacks=enabledCallbacks
                    });
                }
            }
        }
        public static SignalContractReport ScanSavedPrefabs()
        {
            var observations=new List<SignalObservation>();
            int prefabs=0,directors=0;
            bool completed=false;
            string message=null;
            try
            {
                var guids=AssetDatabase.FindAssets("t:Prefab",new[]{"Assets"});
                if(guids==null || guids.Length>HprTimelineSignalContractCore.MaxPrefabs)
                    throw new InvalidOperationException("Prefab count exceeds bounded scan or unavailable.");
                Array.Sort(guids,StringComparer.Ordinal);
                foreach(var guid in guids)
                {
                    string prefab=AssetDatabase.GUIDToAssetPath(guid);
                    if(string.IsNullOrEmpty(prefab) ||
                        !prefab.StartsWith("Assets/",StringComparison.Ordinal) ||
                        !prefab.EndsWith(".prefab",StringComparison.OrdinalIgnoreCase) ||
                        prefab.Contains(".."))
                        throw new InvalidOperationException("Unexpected or untrusted prefab path.");
                    if(EditorUtility.DisplayCancelableProgressBar(
                        "HPR Timeline Signal Contract",
                        "Inspecting read-only saved prefab: "+prefab,
                        guids.Length==0?0:(float)prefabs/guids.Length))
                        throw new InvalidOperationException("Owner canceled scan.");
                    GameObject loaded=null;
                    try
                    {
                        loaded=PrefabUtility.LoadPrefabContents(prefab);
                        if(!loaded)
                            throw new InvalidOperationException("Prefab import failed: "+prefab);
                        var actors=Receivers(loaded);
                        foreach(var director in loaded.GetComponentsInChildren<PlayableDirector>(true))
                        {
                            if(directors++>=HprTimelineSignalContractCore.MaxDirectors)
                                throw new InvalidOperationException("PlayableDirector scan cap exceeded.");
                            InspectDirector(director,loaded.transform,prefab,directors,actors,observations);
                        }
                        prefabs++;
                    }
                    finally
                    {
                        if(loaded)PrefabUtility.UnloadPrefabContents(loaded);
                    }
                }
                completed=true;
            }
            catch(Exception error)
            {
                message="Incomplete scan, no safe clear result: "+
                    error.GetType().Name+": "+error.Message;
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
            var report=HprTimelineSignalContractCore.Analyze(
                observations,prefabs,directors,observations.Count,completed);
            if(message!=null)
            {
                report.coverageComplete=false;
                report.status="INCOMPLETE";
                report.reason=message;
                report.findings.Clear();
                report.issueCount=0;
            }
            return report;
        }
    }

    public sealed class HprTimelineSignalContractWindow : EditorWindow
    {
        private SignalContractReport report;
        private Vector2 scroll;
        private const int MaxVisible=80;

        [MenuItem("Tools/HPR/Timeline Signal Contract Audit")]
        private static void Open()
        {
            GetWindow<HprTimelineSignalContractWindow>(
                "HPR Timeline Signal Contract").minSize=new Vector2(630,340);
        }
        private static bool IsUnlinkedExistingDirectory(DirectoryInfo directory)
        {
            while(directory!=null)
            {
                if(!directory.Exists ||
                    (directory.Attributes & FileAttributes.ReparsePoint)!=0)
                    return false;
                directory=directory.Parent;
            }
            return true;
        }
        private static bool ExportCreateOnly(string fullPath,string payload)
        {
            if(string.IsNullOrWhiteSpace(fullPath) ||
                !Path.IsPathRooted(fullPath) ||
                !string.Equals(Path.GetExtension(fullPath),".json",
                    StringComparison.OrdinalIgnoreCase) ||
                File.Exists(fullPath) || Directory.Exists(fullPath) ||
                payload==null || payload.Length>4*1024*1024)
                return false;
            string abs=Path.GetFullPath(fullPath);
            string project=Path.GetFullPath(
                Directory.GetParent(Application.dataPath).FullName)
                .TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
            if(abs.StartsWith(project,StringComparison.OrdinalIgnoreCase))
                return false;
            if(!IsUnlinkedExistingDirectory(new DirectoryInfo(Path.GetDirectoryName(abs))))
                return false;
            using(var file=new FileStream(abs,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            using(var writer=new StreamWriter(file))
                writer.Write(payload);
            return true;
        }
        private void OnGUI()
        {
            EditorGUILayout.LabelField("SAVED PREFAB TIMELINE SIGNAL REACTION REVIEW",
                EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Read-only saved-prefab SignalEmitter/SignalReceiver candidate review. Saved track-to-receiver bindings are inspected, including saved callback Off flags. Callback target/method validity, scene overrides, runtime reactions and builds are NOT inspected; findings require human confirmation. Nothing is repaired.",
                MessageType.Info);
            if(GUILayout.Button("Scan saved prefab SignalEmitter contracts (read only)",
                GUILayout.Height(31)))
                report=HprTimelineSignalContractScan.ScanSavedPrefabs();
            if(report==null)
            {
                EditorGUILayout.HelpBox("No scan run. This optional Timeline tool cannot certify absent scene/runtime signals.",MessageType.Warning);
                return;
            }
            EditorGUILayout.LabelField(report.status,EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(report.reason,
                report.status=="INCOMPLETE"?MessageType.Error:
                report.status=="REVIEW_REQUIRED"?MessageType.Warning:MessageType.Info);
            EditorGUILayout.LabelField("Prefabs "+report.prefabsInspected+
                " | Directors "+report.directorsInspected+
                " | Emitters "+report.emittersInspected+
                " | Review findings "+report.issueCount,EditorStyles.wordWrappedLabel);
            if(GUILayout.Button("Export complete report to NEW external JSON file"))
            {
                string selected=EditorUtility.SaveFilePanel(
                    "Export first-party Timeline Signal report",
                    "","HPRTimelineSignalContract","json");
                if(!string.IsNullOrEmpty(selected))
                {
                    try
                    {
                        bool saved=ExportCreateOnly(selected,
                            JsonUtility.ToJson(report,true));
                        if(!saved)EditorGUILayout.HelpBox(
                            "Export refused: choose a new ordinary external .json file outside the Unity project.",
                            MessageType.Warning);
                    }
                    catch(Exception ex)
                    {
                        Debug.LogException(ex);
                    }
                }
            }
            if(report.findings==null)return;
            scroll=EditorGUILayout.BeginScrollView(scroll);
            int shown=Math.Min(MaxVisible,report.findings.Count);
            for(int i=0;i<shown;i++)
            {
                var finding=report.findings[i];
                EditorGUILayout.LabelField(finding.rule+" | "+finding.signalName,
                    EditorStyles.boldLabel);
                EditorGUILayout.LabelField(finding.prefabPath+" | "+
                    finding.directorPath,EditorStyles.wordWrappedLabel);
                EditorGUILayout.LabelField("Director #"+finding.directorOrdinal+" | Track: "+finding.trackName,EditorStyles.wordWrappedLabel);
                EditorGUILayout.LabelField("Signal ID: "+(finding.signalId??"(missing)")+" | Track ID: "+finding.trackId,EditorStyles.wordWrappedLabel);
                EditorGUILayout.HelpBox(finding.detail,MessageType.Warning);
                if(GUILayout.Button("Select source prefab "+(i+1)))
                    Selection.activeObject=AssetDatabase.LoadMainAssetAtPath(
                        finding.prefabPath);
            }
            if(report.findings.Count>shown)
                EditorGUILayout.HelpBox("More review findings hidden from this bounded window; export the full external JSON report.",MessageType.Warning);
            EditorGUILayout.EndScrollView();
        }
    }
}
#endif
