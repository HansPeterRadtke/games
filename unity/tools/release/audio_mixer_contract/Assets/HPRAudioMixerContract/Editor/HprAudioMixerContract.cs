#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

namespace HPR.AudioMixerContract
{
    [Serializable] public sealed class MixerIdentity
    {
        public string path, guid, localId, dependencyHash;
    }
    [Serializable] public sealed class MixerNameFinding
    {
        public string mixerPath, mixerGuid, parameter, status;
    }
    [Serializable] public sealed class MixerContractReport
    {
        public string schema = "hpr.audio-mixer-contract.v1";
        public string status = "INCOMPLETE", reason, unityVersion;
        public int mixerCount, requiredCount, presentCount, missingCount;
        public List<string> requiredNames = new List<string>();
        public List<MixerIdentity> mixers = new List<MixerIdentity>();
        public List<MixerNameFinding> findings = new List<MixerNameFinding>();
    }
    public static class HprMixerContract
    {
        public const int MaxMixers = 8, MaxNames = 64, MaxNameLength = 256, MaxTextLength = 16384, MaxSubAssets = 2048;
        public static bool Stable => !EditorApplication.isCompiling && !EditorApplication.isUpdating &&
            !EditorApplication.isPlayingOrWillChangePlaymode;
        static string[] Names(string text)
        {
            if (string.IsNullOrEmpty(text) || text.Length > MaxTextLength)
                throw new InvalidOperationException("Enter a bounded list of required names.");
            // Preserve literal spaces and case. Only normalize line separators.
            var lines = text.Replace("\r\n", "\n").Replace('\r','\n').Split('\n').Where(x=>x.Length!=0).ToArray();
            if (lines.Length==0 || lines.Length>MaxNames || lines.Any(x=>string.IsNullOrWhiteSpace(x) ||
                x.Length>MaxNameLength || x.Any(char.IsControl)))
                throw new InvalidOperationException("Use one nonblank name per line, up to 64 names of 256 characters.");
            if (lines.Distinct(StringComparer.Ordinal).Count()!=lines.Length)
                throw new InvalidOperationException("Remove repeated exact names. Case and spaces are significant.");
            return lines;
        }
        static MixerIdentity Identify(AudioMixer mixer)
        {
            if (mixer == null || !EditorUtility.IsPersistent(mixer) || !AssetDatabase.IsMainAsset(mixer))
                throw new InvalidOperationException("Choose a saved main AudioMixer asset.");
            string path=AssetDatabase.GetAssetPath(mixer);
            if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets/",StringComparison.Ordinal) ||
                !path.EndsWith(".mixer",StringComparison.OrdinalIgnoreCase) || path.Contains("\\") ||
                path.Split('/').Any(s=>s.Length==0||s=="."||s=="..") ||
                !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(mixer,out string guid,out long id) ||
                string.IsNullOrEmpty(guid) || AssetDatabase.GUIDToAssetPath(guid)!=path ||
                AssetDatabase.LoadMainAssetAtPath(path)!=mixer)
                throw new InvalidOperationException("Mixer identity is not an ordinary saved Assets mixer.");
            var objects=AssetDatabase.LoadAllAssetsAtPath(path);
            if (objects==null || objects.Length==0 || objects.Length>MaxSubAssets ||
                objects.Any(x=>x==null||EditorUtility.IsDirty(x)) || EditorUtility.IsDirty(mixer))
                throw new InvalidOperationException("Save or resolve the mixer and its sub-assets before review: "+path);
            return new MixerIdentity{path=path,guid=guid,localId=id.ToString(System.Globalization.CultureInfo.InvariantCulture),
                dependencyHash=AssetDatabase.GetAssetDependencyHash(path).ToString()};
        }
        static bool Equal(MixerIdentity a,MixerIdentity b)=>a.path==b.path&&a.guid==b.guid&&
            a.localId==b.localId&&a.dependencyHash==b.dependencyHash;
        public static MixerContractReport Inspect(AudioMixer[] mixers,string requirements,Func<int,int,bool> cancel=null)
        {
            var report=new MixerContractReport{unityVersion=Application.unityVersion};
            try
            {
                if(!Stable)throw new InvalidOperationException("Inspect in stable Edit Mode.");
                if(mixers==null||mixers.Length<1||mixers.Length>MaxMixers)
                    throw new InvalidOperationException("Choose one to eight saved mixers.");
                var names=Names(requirements);
                var identities=mixers.Select(Identify).ToArray();
                if(identities.Select(x=>x.guid).Distinct(StringComparer.Ordinal).Count()!=identities.Length)
                    throw new InvalidOperationException("A mixer is selected more than once.");
                report.requiredNames.AddRange(names);report.mixerCount=mixers.Length;report.requiredCount=names.Length;
                report.mixers.AddRange(identities);
                int total=mixers.Length*names.Length,done=0;
                for(int i=0;i<mixers.Length;i++)
                {
                    if(!Equal(Identify(mixers[i]),identities[i]))
                        throw new InvalidOperationException("Mixer changed during review.");
                    foreach(string name in names)
                    {
                        if(!Stable||(cancel!=null&&cancel(done,total)))
                            throw new OperationCanceledException("Review interrupted.");
                        bool present=mixers[i].GetFloat(name,out _);
                        report.findings.Add(new MixerNameFinding{mixerPath=identities[i].path,mixerGuid=identities[i].guid,
                            parameter=name,status=present?"PRESENT":"MISSING"});
                        if(present)report.presentCount++;else report.missingCount++;
                        done++;
                    }
                }
                for(int i=0;i<mixers.Length;i++)
                    if(!Stable||!Equal(Identify(mixers[i]),identities[i]))
                        throw new InvalidOperationException("Mixer or editor context changed during review.");
                report.status=report.missingCount==0?"ALL_REQUIRED_NAMES_PRESENT":"MISSING_REQUIRED_NAMES";
                report.reason="Exact public AudioMixer.GetFloat name lookup in this editor; no routing, units, playback, code-reference or Player guarantee.";
            }
            catch(Exception e)
            {
                report.status="INCOMPLETE";report.reason=e.Message;report.mixers.Clear();report.requiredNames.Clear();
                report.findings.Clear();report.presentCount=report.missingCount=report.mixerCount=report.requiredCount=0;
            }
            return report;
        }
        public static bool TryCopy(MixerContractReport snapshot,AudioMixer[] mixers,string requirements,
            out string json,out string reason)
        {
            json=null;reason="Inspect the current mixers and names first.";
            if(snapshot==null||snapshot.status=="INCOMPLETE"||!Stable)return false;
            var fresh=Inspect(mixers,requirements);
            if(fresh.status=="INCOMPLETE"||JsonUtility.ToJson(fresh)!=JsonUtility.ToJson(snapshot))
            {reason="Review changed or is incomplete. Inspect again.";return false;}
            json=JsonUtility.ToJson(fresh,true);reason="Copied the complete current review.";return true;
        }
    }

    internal sealed class HprMixerContractImportObserver : AssetPostprocessor
    {
        internal static event Action Changed;
        static void OnPostprocessAllAssets(string[] imported,string[] deleted,string[] moved,string[] from)
        { if(imported.Length+deleted.Length+moved.Length+from.Length!=0)Changed?.Invoke(); }
    }

    public sealed class HprAudioMixerContractWindow : EditorWindow
    {
        [SerializeField] List<AudioMixer> mixers=new List<AudioMixer>{null};
        [SerializeField] string requirements="MasterVolume";
        MixerContractReport report;bool stale=true,missingOnly=false;
        string message="";Vector2 scroll;
        [MenuItem("Tools/HPR/Audio Mixer Contract Review")]
        public static HprAudioMixerContractWindow Open()
        {
            var w=GetWindow<HprAudioMixerContractWindow>("Audio Mixer Contract Review");
            w.minSize=new Vector2(640,460);return w;
        }
        void Invalidate(){stale=true;message="";Repaint();}
        void Changed(){report=null;Invalidate();}
        void PlayChanged(PlayModeStateChange s)=>Invalidate();
        void OnEnable()
        {
            report=null;stale=true;
            EditorApplication.projectChanged-=Invalidate;EditorApplication.projectChanged+=Invalidate;
            HprMixerContractImportObserver.Changed-=Invalidate;HprMixerContractImportObserver.Changed+=Invalidate;
            Undo.undoRedoPerformed-=Invalidate;Undo.undoRedoPerformed+=Invalidate;
            EditorApplication.playModeStateChanged-=PlayChanged;EditorApplication.playModeStateChanged+=PlayChanged;
        }
        void OnDisable()
        {
            EditorApplication.projectChanged-=Invalidate;HprMixerContractImportObserver.Changed-=Invalidate;
            Undo.undoRedoPerformed-=Invalidate;EditorApplication.playModeStateChanged-=PlayChanged;
        }
        void Scan()
        {
            try
            {
                report=HprMixerContract.Inspect(mixers.ToArray(),requirements,(i,n)=>i%16==0&&
                    EditorUtility.DisplayCancelableProgressBar("Audio Mixer Contract Review","Checking exact required names",(float)i/n));
                stale=report.status=="INCOMPLETE";message="";
            }
            finally{EditorUtility.ClearProgressBar();}
        }
        void Copy()
        {
            if(stale||!HprMixerContract.Stable)return;
            if(HprMixerContract.TryCopy(report,mixers.ToArray(),requirements,out string json,out string reason))
                EditorGUIUtility.systemCopyBuffer=json;
            else Invalidate();
            message=reason;
        }
        void OnGUI()
        {
            GUILayout.Space(10);
            GUILayout.Label("Audio Mixer Contract Review",new GUIStyle(EditorStyles.boldLabel){fontSize=22});
            EditorGUILayout.HelpBox("Compare explicitly required exposed parameter names across saved mixers. Exact case and spaces matter. No mixer or script is changed.",MessageType.Info);
            scroll=EditorGUILayout.BeginScrollView(scroll);
            GUILayout.Label("Mixers (one to eight)",EditorStyles.boldLabel);
            for(int i=0;i<mixers.Count;i++)
            {
                using(new EditorGUILayout.HorizontalScope())
                {
                    EditorGUI.BeginChangeCheck();
                    var m=(AudioMixer)EditorGUILayout.ObjectField("Mixer "+(i+1),mixers[i],typeof(AudioMixer),false);
                    if(EditorGUI.EndChangeCheck()){mixers[i]=m;Changed();}
                    using(new EditorGUI.DisabledScope(mixers.Count==1))
                        if(GUILayout.Button("Remove",GUILayout.Width(76))){mixers.RemoveAt(i);Changed();break;}
                }
            }
            using(new EditorGUI.DisabledScope(mixers.Count>=HprMixerContract.MaxMixers))
                if(GUILayout.Button("Add mixer",GUILayout.Width(120))) {mixers.Add(null);Changed();}
            GUILayout.Label("Required names (one per line)",EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            requirements=EditorGUILayout.TextArea(requirements,GUILayout.Height(86));
            if(EditorGUI.EndChangeCheck())Changed();
            using(new EditorGUI.DisabledScope(!HprMixerContract.Stable))
                if(GUILayout.Button("Inspect exact required names",GUILayout.Height(32)))Scan();
            if(report!=null)
            {
                if(!HprMixerContract.Stable)stale=true;
                if(stale)EditorGUILayout.HelpBox("Historical or incomplete result. Run a fresh inspection.",MessageType.Warning);
                GUILayout.Label(report.status,EditorStyles.boldLabel);
                GUILayout.Label(report.mixerCount+" mixers • "+report.requiredCount+" names • "+report.presentCount+" present • "+report.missingCount+" missing");
                EditorGUILayout.LabelField(report.reason,EditorStyles.wordWrappedLabel);
                if(report.status!="INCOMPLETE")
                {
                    using(new EditorGUILayout.HorizontalScope())
                    {
                        missingOnly=EditorGUILayout.ToggleLeft("Show missing only",missingOnly,GUILayout.Width(160));
                        using(new EditorGUI.DisabledScope(stale))
                            if(GUILayout.Button("Copy complete review (JSON)",GUILayout.Height(24)))Copy();
                    }
                    if(!string.IsNullOrEmpty(message))EditorGUILayout.LabelField(message,EditorStyles.wordWrappedMiniLabel);
                    foreach(var mixer in report.mixers)
                    {
                        using(new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                        {
                            EditorGUILayout.LabelField(mixer.path,EditorStyles.wordWrappedLabel);
                            var rows=report.findings.Where(x=>x.mixerGuid==mixer.guid&&(!missingOnly||x.status=="MISSING")).ToArray();
                            if(rows.Length==0)EditorGUILayout.LabelField("No missing names in this mixer.");
                            foreach(var row in rows)
                                EditorGUILayout.LabelField(row.status+"  |  "+row.parameter,EditorStyles.wordWrappedLabel);
                        }
                    }
                }
            }
            EditorGUILayout.EndScrollView();
        }
    }
}
#endif
