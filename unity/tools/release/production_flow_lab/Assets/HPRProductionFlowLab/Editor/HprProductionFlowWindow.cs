// Copyright (c) Multiverse. Original private evaluation source.
#if UNITY_EDITOR
using System;
using System.Globalization;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HPR.ProductionFlowLab
{
    public sealed class HprProductionFlowWindow : EditorWindow
    {
        [SerializeField] LineSpec line;
        [SerializeField] int changeStation, variantCycle = 4, variantMachines = 2, variantBuffer = 2;
        FlowComparison comparison;
        UpgradeReport upgrades;
        string error, scenarioMessage;
        Vector2 scroll;

        [MenuItem("Tools/HPR/Production Flow Lab")]
        public static void Open() => GetWindow<HprProductionFlowWindow>("Production Flow Lab");

        void OnEnable()
        {
            // Reserve room for the full input labels and result values even
            // when the window is docked. A scroll view handles vertical space.
            minSize = new Vector2(560, 360);
            if (line == null || line.stations == null || line.stations.Length == 0) LoadExample();
        }

        void LoadExample()
        {
            line = FlowSimulator.Example(); changeStation = 1;
            variantCycle = 7; variantMachines = 2; variantBuffer = 2; ClearResult();
        }

        void ClearResult() { comparison = null; upgrades = null; error = null; scenarioMessage = null; }

        void CopyScenario()
        {
            try
            {
                string encoded=FlowScenarioCodec.Encode(line,changeStation,variantCycle,variantMachines,variantBuffer);
                // Do not change the clipboard until every input has passed.
                EditorGUIUtility.systemCopyBuffer=encoded;
                error=null;scenarioMessage="Scenario copied. Save this text separately to reproduce the study.";
            }
            catch(Exception ex)
            {
                scenarioMessage=null;error="Scenario not copied: "+ex.Message;
            }
        }

        void LoadScenario()
        {
            try
            {
                var incoming=FlowScenarioCodec.Decode(EditorGUIUtility.systemCopyBuffer);
                if(!EditorUtility.DisplayDialog("Replace current scenario?",
                    "The validated clipboard scenario will replace the current window inputs and clear old results. No project assets will change.",
                    "Replace scenario","Cancel"))
                {
                    error=null;scenarioMessage="Scenario replacement cancelled.";return;
                }
                line=incoming.line;changeStation=incoming.stationIndex;
                variantCycle=incoming.processingTicks;variantMachines=incoming.machines;
                variantBuffer=incoming.waitingSlots;
                ClearResult();scenarioMessage="Scenario loaded. Run the study again to calculate new results.";
            }
            catch(Exception ex)
            {
                // Invalid input leaves every original input and report intact.
                scenarioMessage=null;error="Scenario not loaded; current inputs and results kept: "+ex.Message;
            }
        }

        void ResetVariantFromBase()
        {
            StationSpec s = line.stations[changeStation];
            variantCycle = s.processingTicks;
            variantMachines = s.machines;
            variantBuffer = s.waitingSlots;
            ClearResult();
        }

        // A shared EditorGUIUtility value is global to the current GUI
        // context. Restore it even when a control interrupts the GUI event.
        void OnGUI()
        {
            float previousWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = Mathf.Clamp(position.width * 0.44f, 230f, 310f);
            try { DrawContents(); }
            finally { EditorGUIUtility.labelWidth = previousWidth; }
        }

        void DrawContents()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            GUILayout.Label("Production Flow Lab", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Compare a finite-buffer serial production line without building a scene. Integer ticks are your chosen time unit. This is a planning model, not physical simulation or a safety system.", MessageType.Info);
            if (GUILayout.Button("Load example")) LoadExample();
            EditorGUI.BeginChangeCheck();
            line.horizonTicks = EditorGUILayout.IntField("Horizon (ticks)", line.horizonTicks);
            line.arrivalIntervalTicks = EditorGUILayout.IntField("Arrival interval (ticks)", line.arrivalIntervalTicks);
            line.arrivalLimit = EditorGUILayout.IntField("Maximum source offers", line.arrivalLimit);
            for (int i = 0; i < line.stations.Length; i++)
            {
                StationSpec s = line.stations[i];
                if (s == null) { s = new StationSpec { id = "Station " + (i+1) }; line.stations[i] = s; ClearResult(); }
                EditorGUILayout.BeginVertical("box");
                GUILayout.Label("Station " + (i+1), EditorStyles.boldLabel);
                s.id = EditorGUILayout.TextField("Name", s.id);
                s.processingTicks = EditorGUILayout.IntField("Cycle (ticks)", s.processingTicks);
                s.machines = EditorGUILayout.IntField("Parallel machines", s.machines);
                s.waitingSlots = EditorGUILayout.IntField("Waiting slots (not machines)", s.waitingSlots);
                EditorGUILayout.EndVertical();
            }
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Add station") && line.stations.Length < FlowSimulator.MaxStations)
            {
                var old = line.stations;
                string name = "Station " + (old.Length+1);
                while (old.Any(s => s != null && s.id == name)) name += "_";
                line.stations = old.Concat(new[] { new StationSpec { id = name } }).ToArray();
                ClearResult();
            }
            if (GUILayout.Button("Remove last") && line.stations.Length > 1)
            { line.stations = line.stations.Take(line.stations.Length-1).ToArray(); ClearResult(); }
            EditorGUILayout.EndHorizontal();
            int clamped = Mathf.Clamp(changeStation, 0, line.stations.Length-1);
            int selected = EditorGUILayout.Popup("Variant station", clamped,
                line.stations.Select((s,i) => (i+1) + ": " + (s?.id ?? "")).ToArray());
            if (selected != changeStation)
            {
                changeStation = selected;
                ResetVariantFromBase();
            }
            if (GUILayout.Button("Reset variant from base")) ResetVariantFromBase();
            variantCycle = EditorGUILayout.IntField("Variant cycle", variantCycle);
            variantMachines = EditorGUILayout.IntField("Variant machines", variantMachines);
            variantBuffer = EditorGUILayout.IntField("Variant waiting slots", variantBuffer);
            if (EditorGUI.EndChangeCheck()) ClearResult();
            EditorGUILayout.HelpBox("Copy or restore the complete scenario (not the result JSON). Loading validates the text before asking to replace the current window inputs.", MessageType.Info);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Copy current scenario")) CopyScenario();
            if (GUILayout.Button("Replace scenario from clipboard")) LoadScenario();
            EditorGUILayout.EndHorizontal();
            if (!string.IsNullOrEmpty(scenarioMessage)) EditorGUILayout.HelpBox(scenarioMessage,MessageType.Info);
            if (GUILayout.Button("Compare base and variant")) Compare();
            if (GUILayout.Button("Rank single-machine upgrades")) RankUpgrades();
            if (GUILayout.Button("Explore base / variant timeline")) OpenTimeline();
            if (!string.IsNullOrEmpty(error)) EditorGUILayout.HelpBox(error, MessageType.Error);
            if (comparison != null)
            {
                Show("Base", comparison.baseline);
                Show("Variant", comparison.variant);
                EditorGUILayout.LabelField("Completed units difference",
                    (comparison.variant.completed-comparison.baseline.completed).ToString(CultureInfo.InvariantCulture));
                if (GUILayout.Button("Copy both results as JSON"))
                {
                    EditorGUIUtility.systemCopyBuffer = JsonUtility.ToJson(comparison, true);
                }
            }
            if (upgrades != null) ShowUpgrades(upgrades);
            EditorGUILayout.EndScrollView();
        }

        void OpenTimeline()
        {
            try
            {
                var snapshot=FlowSimulator.CompareTimeline(line,changeStation,variantCycle,variantMachines,variantBuffer);
                HprProductionFlowTimelineWindow.Open(snapshot);
                error=null;scenarioMessage="Timeline opened for the current inputs. It is an independent snapshot.";
            }
            catch(Exception ex){error="Timeline not opened: "+ex.Message;}
        }

        void RankUpgrades()
        {
            ClearResult();
            try { upgrades = FlowSimulator.RankSingleMachineUpgrades(line); }
            catch (Exception ex) { error = ex.Message; }
        }

        static string Signed(int value) => (value > 0 ? "+" : "") + value.ToString(CultureInfo.InvariantCulture);
        static void ShowUpgrades(UpgradeReport report)
        {
            EditorGUILayout.BeginVertical("box");
            GUILayout.Label("One extra machine at a time", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Base completed / rejected", report.baseline.completed + " / " + report.baseline.rejected);
            EditorGUILayout.HelpBox("Ranked by completed units, fewer rejected offers, then lower average work in process. Same demand and horizon for all options. No purchase cost or profit calculation.", MessageType.Info);
            if (report.upgrades.Length == 0)
                EditorGUILayout.HelpBox("Every station is already at the model's machine limit.", MessageType.Info);
            else if (report.upgrades[0].completedDelta <= 0)
                EditorGUILayout.HelpBox("No single extra machine increases completed output under these assumptions.", MessageType.Info);
            foreach (MachineUpgrade row in report.upgrades)
            {
                GUILayout.Label(row.stationId + " (" + row.originalMachines + " to " + row.upgradedMachines + " machines)", EditorStyles.boldLabel);
                EditorGUILayout.LabelField("Completed change / rejected change", Signed(row.completedDelta) + " / " + Signed(row.rejectedDelta));
                EditorGUILayout.LabelField("Unfinished change / mean WIP change", Signed(row.remainingDelta) + " / " +
                    Number((double)row.wipItemTicksDelta / report.baseline.horizonTicks));
            }
            if (report.atMachineLimit.Length > 0)
                EditorGUILayout.HelpBox("At machine limit: " + string.Join(", ", report.atMachineLimit), MessageType.Info);
            if (GUILayout.Button("Copy upgrade ranking as JSON"))
                EditorGUIUtility.systemCopyBuffer = JsonUtility.ToJson(report, true);
            EditorGUILayout.EndVertical();
        }

        void Compare()
        {
            ClearResult();
            try
            {
                comparison = FlowSimulator.Compare(line, changeStation,
                    variantCycle, variantMachines, variantBuffer);
            }
            catch (Exception ex) { error = ex.Message; }
        }

        static string Number(double n) => n.ToString("0.##", CultureInfo.InvariantCulture);

        static void Show(string name, FlowReport r)
        {
            EditorGUILayout.BeginVertical("box");
            GUILayout.Label(name, EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Offered / admitted / rejected", r.offered + " / " + r.accepted + " / " + r.rejected);
            EditorGUILayout.LabelField("Completed / still in line", r.completed + " / " + r.remaining);
            EditorGUILayout.LabelField("Completed per 100 ticks", Number(r.CompletedPer100Ticks));
            EditorGUILayout.LabelField("Mean completed lead (ticks)", r.completed == 0 ? "No completions" : Number(r.MeanCompletedLeadTicks));
            EditorGUILayout.LabelField("Mean / peak work in process", Number(r.MeanWip) + " / " + r.peakWip);
            foreach (StationResult s in r.stations)
            {
                double cap = (double)r.horizonTicks * s.machines;
                EditorGUILayout.Space();
                GUILayout.Label(s.id, EditorStyles.boldLabel);
                EditorGUILayout.LabelField("Processing / blocked / idle", Number(100*s.busyMachineTicks/cap) + "% / " +
                    Number(100*s.blockedMachineTicks/cap) + "% / " + Number(100*s.idleMachineTicks/cap) + "%");
                EditorGUILayout.LabelField("Mean / peak waiting", Number((double)s.queueItemTicks/r.horizonTicks) + " / " + s.peakWaiting);
                EditorGUILayout.LabelField("Processed / released", s.processed + " / " + s.released);
            }
            EditorGUILayout.EndVertical();
        }
    }
}
#endif
