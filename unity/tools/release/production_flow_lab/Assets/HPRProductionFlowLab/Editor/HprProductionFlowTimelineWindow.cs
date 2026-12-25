// Copyright (c) Multiverse. Original private evaluation source.
#if UNITY_EDITOR
using System;
using System.Globalization;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HPR.ProductionFlowLab
{
    // An independent scenario snapshot, not an automatically refreshed editor
    // or a physical animation. Reopen from the main window for changed inputs.
    public sealed class HprProductionFlowTimelineWindow:EditorWindow
    {
        FlowTimelineComparison study;
        int station, selected;
        Vector2 scroll;
        string notice;
        static readonly Color Busy=new Color(.20f,.68f,.78f);
        static readonly Color Blocked=new Color(.92f,.54f,.20f);
        static readonly Color Idle=new Color(.39f,.43f,.48f);
        static readonly Color Cursor=new Color(.93f,.93f,.93f);
        public static void Open(FlowTimelineComparison snapshot)
        {
            if(snapshot==null||snapshot.baseline==null||snapshot.variant==null||
                snapshot.baseline.intervals.Length==0)throw new ArgumentException("Valid timeline required.");
            var w=GetWindow<HprProductionFlowTimelineWindow>("Production Flow Timeline");
            w.minSize=new Vector2(560,420);w.study=snapshot;
            w.station=Array.FindIndex(snapshot.baseline.summary.stations,s=>s.id==snapshot.changedStationId);
            w.station=Math.Max(0,w.station);w.selected=0;w.scroll=Vector2.zero;w.notice=null;w.Show();w.Focus();
        }
        static string Number(double n)=>n.ToString("0.##",CultureInfo.InvariantCulture);
        static void Swatch(Color c,string label)
        {
            EditorGUILayout.BeginHorizontal();
            Rect r=GUILayoutUtility.GetRect(16,16,GUILayout.Width(16),GUILayout.Height(16));
            if(Event.current.type==EventType.Repaint)EditorGUI.DrawRect(r,c);
            GUILayout.Label(label);
            EditorGUILayout.EndHorizontal();
        }
        void Strip(string label,FlowTimeline t)
        {
            GUILayout.Label(label,EditorStyles.boldLabel);
            Rect r=GUILayoutUtility.GetRect(100,58,GUILayout.ExpandWidth(true),GUILayout.Height(58));
            if(Event.current.type!=EventType.Repaint)return;
            int n=t.intervals.Length;
            double horizon=t.summary.horizonTicks;
            for(int i=0;i<n;i++)
            {
                var b=t.intervals[i];var s=b.stations[station];
                double cap=(double)(b.endTick-b.startTick)*s.machines;
                float busy=(float)(r.height*s.busyMachineTicks/cap);
                float blocked=(float)(r.height*s.blockedMachineTicks/cap);
                float x=r.x+(float)(r.width*b.startTick/horizon);
                float right=r.x+(float)(r.width*b.endTick/horizon);
                float w=Math.Max(0,right-x-1);
                // Draw the whole idle background first; overlay the exact
                // processing and blocked fractions. No invented measurements.
                EditorGUI.DrawRect(new Rect(x,r.y,w,r.height),Idle);
                if(blocked>0)EditorGUI.DrawRect(new Rect(x,r.y,w,blocked),Blocked);
                if(busy>0)EditorGUI.DrawRect(new Rect(x,r.y+r.height-busy,w,busy),Busy);
                if(i==selected)
                {
                    EditorGUI.DrawRect(new Rect(x,r.y,w,2),Cursor);
                    EditorGUI.DrawRect(new Rect(x,r.yMax-2,w,2),Cursor);
                }
            }
        }
        static void Details(string name,FlowInterval b,int station)
        {
            var s=b.stations[station];int dt=b.endTick-b.startTick;long cap=(long)dt*s.machines;
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            GUILayout.Label(name,EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Processing / blocked / idle",Number(100.0*s.busyMachineTicks/cap)+"% / "+
                Number(100.0*s.blockedMachineTicks/cap)+"% / "+Number(100.0*s.idleMachineTicks/cap)+"%");
            EditorGUILayout.LabelField("Machine-ticks (same order)",s.busyMachineTicks+" / "+s.blockedMachineTicks+" / "+s.idleMachineTicks);
            EditorGUILayout.LabelField("Mean waiting / waiting slots",Number((double)s.queueItemTicks/dt)+" / "+s.waitingSlots);
            EditorGUILayout.LabelField("Mean line work in process",Number((double)b.wipItemTicks/dt));
            EditorGUILayout.LabelField("Source offers / rejected",b.offered+" / "+b.rejected);
            EditorGUILayout.LabelField("Sink completions",b.completed.ToString(CultureInfo.InvariantCulture));
            EditorGUILayout.EndVertical();
        }
        void OnGUI()
        {
            float old=EditorGUIUtility.labelWidth;EditorGUIUtility.labelWidth=Mathf.Clamp(position.width*.44f,230,310);
            try{Draw();}finally{EditorGUIUtility.labelWidth=old;}
        }
        void Draw()
        {
            GUILayout.Space(6);
            GUILayout.Label("Production Flow Timeline",new GUIStyle(EditorStyles.boldLabel){fontSize=20});
            if(study==null){EditorGUILayout.HelpBox("Open a new timeline from Production Flow Lab. This snapshot was not retained across an editor reload.",MessageType.Info);return;}
            scroll=EditorGUILayout.BeginScrollView(scroll);
            var b=study.baseline;var v=study.variant;int count=b.intervals.Length;
            EditorGUILayout.HelpBox("Snapshot of identical demand and horizon, changing only "+study.changedStationId+
                ". Reopen from the main window after changing inputs. These are exact model integrals, not measured factory data.",MessageType.Info);
            EditorGUILayout.LabelField("Full horizon completed / rejected","Base "+b.summary.completed+" / "+b.summary.rejected+
                "  |  Variant "+v.summary.completed+" / "+v.summary.rejected);
            station=EditorGUILayout.Popup("Station",Mathf.Clamp(station,0,b.summary.stations.Length-1),
                b.summary.stations.Select(s=>s.id).ToArray());
            EditorGUILayout.BeginHorizontal();
            Swatch(Busy,"Processing");Swatch(Blocked,"Blocked");Swatch(Idle,"Idle");
            EditorGUILayout.EndHorizontal();
            Strip("Base machine-time fractions",b);Strip("Variant machine-time fractions",v);
            EditorGUILayout.LabelField("Time axis","0 to "+b.summary.horizonTicks+" ticks; "+count+" intervals");
            selected=Mathf.Clamp(selected,0,count-1);
            EditorGUILayout.BeginHorizontal();
            EditorGUI.BeginDisabledGroup(selected==0);if(GUILayout.Button("Previous interval"))selected--;EditorGUI.EndDisabledGroup();
            EditorGUI.BeginDisabledGroup(selected==count-1);if(GUILayout.Button("Next interval"))selected++;EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndHorizontal();
            if(count>1)selected=EditorGUILayout.IntSlider("Selected interval",selected+1,1,count)-1;
            var interval=b.intervals[selected];
            GUILayout.Label("Interval "+(selected+1)+" of "+count+"  |  ticks "+interval.startTick+" to "+interval.endTick,EditorStyles.boldLabel);
            Details("Base interval",interval,station);Details("Variant interval",v.intervals[selected],station);
            EditorGUILayout.HelpBox("Machine occupancy and offers use [start,end). Completions use (start,end] so the horizon completion is counted. Idle includes any lack of work; blockage alone is not proof of a bottleneck.",MessageType.Info);
            if(GUILayout.Button("Copy selected interval JSON"))
            {
                var picked=b.intervals[selected];
                var selection=new FlowIntervalSelection {
                    scenario=study.scenario, changedStationId=study.changedStationId,
                    stationId=b.summary.stations[station].id, requestedIntervals=study.requestedIntervals, intervalIndex=selected,
                    startTick=picked.startTick, endTick=picked.endTick,
                    baseline=picked, variant=v.intervals[selected]
                };
                EditorGUIUtility.systemCopyBuffer=JsonUtility.ToJson(selection,true);
                notice="Selected interval, station and exact scenario identity copied.";
            }
            if(GUILayout.Button("Copy complete timeline JSON"))
            {EditorGUIUtility.systemCopyBuffer=JsonUtility.ToJson(study,true);notice="Full timeline and exact reproducible scenario copied.";}
            if(!string.IsNullOrEmpty(notice))EditorGUILayout.LabelField(notice,EditorStyles.wordWrappedLabel);
            EditorGUILayout.EndScrollView();
        }
    }
}
#endif
