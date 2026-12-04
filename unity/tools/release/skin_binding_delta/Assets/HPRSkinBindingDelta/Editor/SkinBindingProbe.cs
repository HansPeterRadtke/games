#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;

namespace HPR.SkinBindingDelta
{
    internal sealed class Slot
    {
        internal int index, influences, vertices, lastVertex=-1;
        internal double weight;
        internal bool hadBone, hasPose, finitePose, bindingUnavailable;
        internal Transform bone;
        internal string label;
        internal string State=>!hasPose?"Missing bind pose":!finitePose?"Invalid bind pose":
            bindingUnavailable?"Live binding not observable":!hadBone?"Missing weighted bone":"Assigned";
    }

    // Only immutable observations and live object references survive capture.
    // Unity's borrowed NativeArrays are never retained or disposed.
    internal sealed class Capture
    {
        internal Mesh mesh;
        internal string label, meshName, fingerprint="", reason="", editor;
        internal int vertices, weights, boneCount, poseCount, unweightedVertices, invalidInfluences, maxStoredInfluences;
        internal string rendererQuality="Not observed", projectQuality="Not observed", qualityLevel="Not observed", importer="Not a model importer asset";
        internal bool meshReadable,liveBindings=true;
        internal string hierarchy="Not observed";
        internal bool complete, applicable, hadRoot;
        internal Transform root;
        internal string rootLabel;
        internal readonly List<Slot> used=new List<Slot>();
    }

    internal sealed class DeltaRow
    {
        internal Slot before,after;
        internal string state;
    }

    internal sealed class Comparison
    {
        internal bool comparable;
        internal string reason,rootState,qualityState;
        internal readonly List<DeltaRow> rows=new List<DeltaRow>();
    }

    internal static class SkinBindingProbe
    {
        internal const int MaxVertices=250000, MaxInfluences=2000000, MaxSlots=4096;
        static bool Finite(float v)=>!float.IsNaN(v)&&!float.IsInfinity(v);
        static string PathOf(Transform t)
        {
            if(t==null)return "(unassigned)";
            // A readable label, not an identity: two equally named children
            // have distinct sibling indices and actual live references.
            var parts=new List<string>();
            for(int i=0;t!=null&&i<32;i++,t=t.parent)
            {
                string name=t.name??"";
                if(name.Length>96)name=name.Substring(0,96)+"…";
                parts.Add(name+" ["+t.GetSiblingIndex()+"]");
            }
            parts.Reverse();
            return (t!=null?"…/":"")+string.Join("/",parts);
        }
        internal static Capture Read(SkinnedMeshRenderer renderer)
        {
            var c=new Capture{editor=Application.unityVersion};
            if(EditorApplication.isPlayingOrWillChangePlaymode)
            {c.reason="Capture is available in stable Edit Mode only.";return c;}
            if(renderer==null){c.reason="Choose a Skinned Mesh Renderer.";return c;}
            c.label=PathOf(renderer.transform);c.mesh=renderer.sharedMesh;c.root=renderer.rootBone;
            c.hadRoot=c.root!=null;c.rootLabel=PathOf(c.root);
            if(c.mesh==null){c.reason="No mesh assigned.";return c;}
            c.meshName=c.mesh.name;
            c.meshReadable=c.mesh.isReadable;
            c.rendererQuality=renderer.quality.ToString();
            c.projectQuality=QualitySettings.skinWeights.ToString();
            var levels=QualitySettings.names;
            int level=QualitySettings.GetQualityLevel();
            c.qualityLevel=level>=0&&level<levels.Length?levels[level]:"Unknown";
            bool importedOptimized=false, internalAnimator=false;
            // Importer settings describe the imported asset, not the current
            // renderer's effective runtime deformation. Never reimport.
            try
            {
                var importer=AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(c.mesh)) as ModelImporter;
                if(importer!=null){importedOptimized=importer.optimizeGameObjects;c.importer=importer.skinWeights.ToString()+
                    (importer.skinWeights==ModelImporterSkinWeights.Custom?
                        " (max "+importer.maxBonesPerVertex+", min "+importer.minBoneWeight.ToString("G",System.Globalization.CultureInfo.InvariantCulture)+")":"")+
                    "; Read/Write "+(importer.isReadable?"on":"off");}
            }
            catch(Exception e){c.importer="Importer settings unavailable: "+e.GetType().Name;}
            try
            {
                c.vertices=c.mesh.vertexCount;c.poseCount=c.mesh.bindposeCount;
                if(c.vertices<0||c.vertices>MaxVertices||c.poseCount<0||c.poseCount>MaxSlots)
                {c.reason="Mesh exceeds the bounded inspection size.";return c;}
                var bones=renderer.bones;c.boneCount=bones.Length;
                // The live renderer may use an Animator's internal skeleton.
                // Import settings alone do not prove which runtime skeleton
                // drives it. In this ambiguous zero-array scope never call
                // hidden references missing or certify a live comparison.
                var animator=renderer.GetComponentInParent<Animator>(true);
                internalAnimator=animator!=null&&!animator.hasTransformHierarchy;
                c.hierarchy="Model optimization: "+(importedOptimized?"on":"not observed on")+
                    " | Nearest Animator: "+(animator==null?"none":internalAnimator?"internal hierarchy":"Transform hierarchy");
                if(c.boneCount==0&&(importedOptimized||internalAnimator))
                {
                    c.liveBindings=false;
                    c.hierarchy+=" | Zero exposed bone slots; live bindings not observable";
                }
                if(c.boneCount>MaxSlots){c.reason="Bone array exceeds the bounded inspection size.";return c;}
                var counts=c.mesh.GetBonesPerVertex();
                var weights=c.mesh.GetAllBoneWeights();c.weights=weights.Length;
                if(c.weights>MaxInfluences){c.reason="Weight stream exceeds the bounded inspection size.";return c;}
                if(c.weights==0)
                {
                    c.reason="No positive bone weights observed. Blend shapes, cloth and other deformation are outside this check.";
                    return c;
                }
                c.applicable=true;
                if(counts.Length!=c.vertices||c.poseCount<0)
                {c.reason="Native vertex/weight stream is inconsistent.";return c;}
                var poses=new List<Matrix4x4>(c.poseCount);
                c.mesh.GetBindposes(poses);
                if(poses.Count!=c.poseCount){c.reason="Native bind pose count changed.";return c;}
                int slots=Math.Max(c.boneCount,c.poseCount);
                var used=new Slot[slots];
                int cursor=0;
                using(var hash=SHA256.Create())
                {
                    using(var stream=new CryptoStream(Stream.Null,hash,CryptoStreamMode.Write))
                    {
                        using(var bytes=new BinaryWriter(stream,System.Text.Encoding.UTF8,true))
                        {
                            bytes.Write(c.vertices);bytes.Write(c.poseCount);bytes.Write(c.weights);
                            foreach(var pose in poses)
                                for(int j=0;j<16;j++)bytes.Write(pose[j]);
                            for(int vertex=0;vertex<counts.Length;vertex++)
                            {
                                int count=counts[vertex];bytes.Write(count);c.maxStoredInfluences=Math.Max(c.maxStoredInfluences,count);
                                if(count==0)c.unweightedVertices++;
                                if(count>weights.Length-cursor)
                                {c.reason="Native weight stream ended unexpectedly.";return c;}
                                for(int k=0;k<count;k++)
                                {
                                    var entry=weights[cursor++];
                                    bytes.Write(entry.boneIndex);bytes.Write(entry.weight);
                                    if(!Finite(entry.weight)||entry.weight<=0f)
                                    {c.reason="Native weight stream contains an invalid influence.";return c;}
                                    int index=entry.boneIndex;
                                    if(index<0||index>=slots){c.invalidInfluences++;continue;}
                                    var row=used[index];
                                    if(row==null)
                                    {
                                        var bone=index<bones.Length?bones[index]:null;
                                        bool pose=index<poses.Count,finite=pose;
                                        if(pose)for(int j=0;j<16;j++)finite&=Finite(poses[index][j]);
                                        row=new Slot{index=index,bone=bone,hadBone=bone!=null,label=c.liveBindings?PathOf(bone):"(not observable in this hierarchy)",hasPose=pose,finitePose=finite,bindingUnavailable=!c.liveBindings};
                                        used[index]=row;
                                    }
                                    row.influences++;row.weight+=entry.weight;
                                    if(row.lastVertex!=vertex){row.vertices++;row.lastVertex=vertex;}
                                }
                            }
                            if(cursor!=weights.Length){c.reason="Native weight stream has unmatched entries.";return c;}
                            bytes.Flush();
                        }
                        stream.FlushFinalBlock();
                        c.fingerprint=BitConverter.ToString(hash.Hash).Replace("-","").ToLowerInvariant();
                    }
                }
                foreach(var row in used)if(row!=null)c.used.Add(row);
                c.complete=true;
                c.reason=c.liveBindings?
                    "Observed stored bone slots and weights. Rendering settings are separate observations; no deformation or pixel check.":
                    "Stored weight data observed; internal or optimized hierarchy may hide live bone references. Missing-bone and live-binding verdict withheld.";
                return c;
            }
            catch(Exception e)
            {
                // In particular, never turn an unreadable or inaccessible
                // imported mesh into a clean result or modify its importer.
                c.complete=false;c.used.Clear();c.fingerprint="";
                c.reason="Mesh data unavailable: "+e.GetType().Name+". No import settings changed.";
                return c;
            }
        }
        static string RefState(bool hadA,Transform a,bool hadB,Transform b)
        {
            if(hadA&&a==null||hadB&&b==null)return "Reference no longer live";
            if(!hadA&&!hadB)return "Unassigned in both";
            if(!hadA||!hadB)return "Assignment changed";
            return a==b?"Same live reference":"Different live reference";
        }
        internal static Comparison Compare(Capture a,Capture b)
        {
            var r=new Comparison();
            if(a==null||b==null||!a.complete||!b.complete||!a.applicable||!b.applicable||
               a.mesh==null||b.mesh==null||a.mesh!=b.mesh||a.editor!=b.editor||
               string.IsNullOrEmpty(a.fingerprint)||a.fingerprint!=b.fingerprint)
            {
                r.reason="Not comparable: both captures need the same live mesh and exact observed bind pose/weight data.";
                return r;
            }
            if(!a.liveBindings||!b.liveBindings)
            {
                r.reason="Not comparable: live bone assignments are not observable in this optimized or ambiguous hierarchy. Stored data and quality settings are observations only.";
                r.qualityState=a.rendererQuality==b.rendererQuality&&a.projectQuality==b.projectQuality&&a.qualityLevel==b.qualityLevel
                    ?"Same observed rendering-quality settings":"Rendering-quality settings changed";
                return r;
            }
            // A different bone-array length is allowed. Compare the union of
            // weighted indices (invalid indices outside both arrays are counted
            // separately; do not silently certify their equality).
            var left=new Dictionary<int,Slot>();var right=new Dictionary<int,Slot>();
            var ids=new SortedSet<int>();
            foreach(var x in a.used){left.Add(x.index,x);ids.Add(x.index);}
            foreach(var x in b.used){right.Add(x.index,x);ids.Add(x.index);}
            r.comparable=true;
            r.rootState=RefState(a.hadRoot,a.root,b.hadRoot,b.root);
            r.qualityState=a.rendererQuality==b.rendererQuality&&a.projectQuality==b.projectQuality&&a.qualityLevel==b.qualityLevel
                ?"Same observed rendering-quality settings":"Rendering-quality settings changed";
            r.reason="Same observed stored skinning data; compare live assignments and separately observed quality settings.";
            foreach(int i in ids)
            {
                left.TryGetValue(i,out Slot x);right.TryGetValue(i,out Slot y);
                string state=x==null||y==null?"Weighted slot unavailable in one capture":
                    x.State!="Assigned"||y.State!="Assigned"?"Binding requires review":
                    RefState(x.hadBone,x.bone,y.hadBone,y.bone);
                r.rows.Add(new DeltaRow{before=x,after=y,state=state});
            }
            if(a.invalidInfluences!=0||b.invalidInfluences!=0)
                r.reason+=" Out-of-range weighted indices remain unresolved.";
            return r;
        }
    }
}
#endif
