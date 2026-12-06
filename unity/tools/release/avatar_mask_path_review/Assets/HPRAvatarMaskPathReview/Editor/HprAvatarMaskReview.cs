#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace HPR.AvatarMaskPathReview
{
    public static class HprAvatarMaskReview
    {
        public static MaskPathReport Scan(AvatarMask mask, GameObject root, AnimationClip clip = null, Func<bool> cancel = null)
        {
            var r=new MaskPathReport {unityVersion=Application.unityVersion,clipRequested=clip!=null};
            try
            {
                if(mask==null||root==null||!EditorUtility.IsPersistent(mask))
                    throw new ArgumentException("Select a saved Avatar Mask asset and an explicit rig root.");
                if(clip!=null&&!EditorUtility.IsPersistent(clip))
                    throw new ArgumentException("Optional clip must be a saved or imported asset.");
                if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)
                    throw new InvalidOperationException("Review in stable Edit Mode.");
                if(EditorUtility.IsDirty(mask)||(clip!=null&&EditorUtility.IsDirty(clip)))
                    throw new InvalidOperationException("Save changed mask/clip assets before review.");
                void Check(){if(cancel!=null&&cancel())throw new OperationCanceledException();}
                var paths=new List<string>();
                var stack=new Stack<(Transform node,string path)>();
                stack.Push((root.transform,""));
                while(stack.Count>0)
                {
                    Check();var n=stack.Pop();
                    if(paths.Count>=MaskPathCore.MaxTransforms||!MaskPathCore.ValidPath(n.path))
                        throw new InvalidOperationException("Visible hierarchy limit or unsupported path.");
                    paths.Add(n.path);
                    int children=n.node.childCount;
                    if(children>MaskPathCore.MaxTransforms-paths.Count-stack.Count)
                        throw new InvalidOperationException("Visible hierarchy limit reached.");
                    for(int i=children-1;i>=0;i--)
                    {
                        Transform child=n.node.GetChild(i);
                        if(child.name.Contains("/")||child.name=="."||child.name==".."||child.name.Length==0)
                            throw new InvalidOperationException("A child name cannot be represented unambiguously as a transform path.");
                        stack.Push((child,n.path.Length==0?child.name:n.path+"/"+child.name));
                    }
                }
                if(mask.transformCount>MaskPathCore.MaxMaskRows)
                    throw new InvalidOperationException("Mask row limit reached.");
                var rows=new List<MaskPath>();
                for(int i=0;i<mask.transformCount;i++)
                {Check();rows.Add(new MaskPath{index=i,path=mask.GetTransformPath(i),active=mask.GetTransformActive(i)});}
                var curves=new List<string>();int excluded=0;
                if(clip!=null)
                {
                    var floats=AnimationUtility.GetCurveBindings(clip);
                    var objects=AnimationUtility.GetObjectReferenceCurveBindings(clip);
                    if(floats.Length+objects.Length>MaskPathCore.MaxCurveBindings)
                        throw new InvalidOperationException("Clip curve binding limit reached.");
                    excluded=objects.Length;
                    foreach(var b in floats){Check();if(b.type==typeof(Transform))curves.Add(b.path);else excluded++;}
                }
                r=MaskPathCore.Compare(paths,rows,curves,clip!=null,cancel);
                r.unityVersion=Application.unityVersion;
                r.maskAsset=AssetDatabase.GetAssetPath(mask);r.maskGuid=AssetDatabase.AssetPathToGUID(r.maskAsset);
                r.rootName=root.name;r.rootAsset=AssetDatabase.GetAssetPath(root);
                r.clipAsset=clip==null?"":AssetDatabase.GetAssetPath(clip);
                r.clipGuid=clip==null?"":AssetDatabase.AssetPathToGUID(r.clipAsset);
                r.humanoidClip=clip!=null&&clip.humanMotion;r.excludedCurveBindings=excluded;
            }
            catch(OperationCanceledException){r.incomplete=true;r.reason="Canceled before complete review.";}
            catch(Exception e){r.incomplete=true;r.reason=e.Message;}
            return r;
        }

        public static void ExportNew(MaskPathReport report,string destination,string projectRoot)
        {
            if(report==null||string.IsNullOrEmpty(destination)||!Path.IsPathRooted(destination)||
                string.IsNullOrEmpty(projectRoot)||!Path.IsPathRooted(projectRoot))
                throw new ArgumentException("Choose a new absolute report path outside the project.");
            string root=Path.GetFullPath(projectRoot).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
            string target=Path.GetFullPath(destination);
            if(target.Equals(root,StringComparison.OrdinalIgnoreCase)||target.StartsWith(root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
                throw new IOException("Report must be outside the Unity project.");
            foreach(string start in new[]{root,Path.GetDirectoryName(target)})
                for(DirectoryInfo d=new DirectoryInfo(start);d!=null;d=d.Parent)
                    if(!d.Exists||(d.Attributes&FileAttributes.ReparsePoint)!=0)
                        throw new IOException("Use existing ordinary directories, not a link.");
            string json=JsonUtility.ToJson(report,true);
            if(json.Length>16*1024*1024)throw new IOException("Report exceeds output limit.");
            using(var s=new FileStream(target,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            using(var w=new StreamWriter(s,new UTF8Encoding(false)))w.Write(json);
        }
    }
}
#endif
