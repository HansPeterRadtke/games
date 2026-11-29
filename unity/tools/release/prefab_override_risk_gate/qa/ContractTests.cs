// Actual .NET execution against private Unity API test doubles; NOT native Unity QA.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HPR.PrefabOverrideRisk;
using UnityEditor;
using UnityEngine;

public static class ContractTests
{
    static int verified;
    static void Assert(bool cond, string msg) { if (!cond) throw new Exception("FAILED: " + msg); verified++; }
    static GameObject Setup(params PropertyModification[] changes)
    {
        AssetDatabase.guids = new [] { "abc" };
        AssetDatabase.paths.Clear();
        AssetDatabase.paths.Add("abc", "Assets/Variant.prefab");
        PrefabUtility.prefabs.Clear();
        PrefabUtility.mods.Clear();
        PrefabUtility.unloadCount = 0;
        PrefabUtility.throwOnUnload = false;
        PrefabUtility.otherNonDefaultOverrides = false;
        PrefabUtility.throwOnOverrideSummary = false;
        PrefabUtility.throwOnStructuralQuery = false;
        PrefabUtility.addedComponents.Clear();
        PrefabUtility.removedComponents.Clear();
        PrefabUtility.addedObjects.Clear();
        PrefabUtility.removedObjects.Clear();
        EditorApplication.isCompiling = false;
        EditorUtility.progressCalls = 0;
        EditorUtility.progressClears = 0;
        EditorUtility.cancelProgress = false;
        EditorUtility.cancelOnCall = 0;
        EditorUtility.throwProgress = false;
        var obj = new GameObject { name = "Variant", isInstanceRoot = true };
        obj.nodes = new[] { new Transform { gameObject = obj } };
        PrefabUtility.prefabs.Add("Assets/Variant.prefab", obj);
        PrefabUtility.mods.Add(obj, changes);
        return obj;
    }
    static void Main()
    {
        Setup();
        var clean = RiskScanner.Scan();
        Assert(clean.status == "CLEAR_WITH_LIMITS", "empty modifications clear only within scope");
        Assert(clean.prefabsVisited == 1 && clean.instancesVisited == 1, "exact one prefab instance visited");
        Assert(PrefabUtility.unloadCount == 1, "always unload isolated preview scene");
        Assert(EditorUtility.progressCalls == 1 && EditorUtility.progressClears == 1,
            "normal scan progress displays and reliably clears");
        var boundRoot = Setup();
        var normalChild = new GameObject {name="Unmodified child",isInstanceRoot=false};
        boundRoot.nodes = new Transform[RiskScanner.MaximumTransforms + 1];
        boundRoot.nodes[0] = new Transform {gameObject=boundRoot};
        for (int k = 1; k < boundRoot.nodes.Length; ++k)
            boundRoot.nodes[k] = new Transform {gameObject=normalChild};
        var tooDeep = RiskScanner.Scan();
        Assert(tooDeep.status == "INCOMPLETE" && tooDeep.incomplete,
            "Oversized nested prefab hierarchy must not report clear");
        Assert(tooDeep.transformsVisited == RiskScanner.MaximumTransforms + 1 &&
            tooDeep.findings.Any(x => x.kind == "SCAN_LIMIT"),
            "Hierarchy traversal cap and reason are included in original report");
        Assert(PrefabUtility.unloadCount == 1 && EditorUtility.progressClears == 1,
            "Hierarchy cap still unloads preview and clears Editor progress UI");
        Setup(); EditorUtility.cancelProgress = true;
        var cancelled = RiskScanner.Scan();
        Assert(cancelled.status == "INCOMPLETE" && cancelled.incomplete,
            "user cancellation is incomplete, not clear");
        Assert(PrefabUtility.unloadCount == 0 && EditorUtility.progressClears == 1,
            "cancel before loading and clear progress UI");
        Assert(cancelled.findings.Any(x => x.kind == "SCAN_CANCELLED"),
            "cancel reason is included in exported findings");
        Setup(); EditorUtility.throwProgress = true;
        Assert(RiskScanner.Scan().status == "INCOMPLETE" && EditorUtility.progressClears == 1,
            "progress API exception fails closed and releases UI");
        Setup();
        AssetDatabase.guids = new [] { "abc", "def" };
        AssetDatabase.paths.Add("def", "Assets/ZSecond.prefab");
        var second = new GameObject { name = "Second", isInstanceRoot = true };
        second.nodes = new [] { new Transform { gameObject = second } };
        PrefabUtility.prefabs.Add("Assets/ZSecond.prefab", second);
        EditorUtility.cancelOnCall = 2;
        var partial = RiskScanner.Scan();
        Assert(partial.status == "INCOMPLETE" && partial.prefabsVisited == 1,
            "cancel after first inspected prefab cannot report clean");
        Assert(EditorUtility.progressCalls == 2 && EditorUtility.progressClears == 1 &&
            PrefabUtility.unloadCount == 1,
            "cancel between prefabs retains first unload and clears progress");
        Assert(partial.findings.Any(x => x.kind == "SCAN_CANCELLED"),
            "partial scan records explicit cancellation reason");
        Setup(new PropertyModification { propertyPath = "m_Stale", target = null });
        var missingTarget = RiskScanner.Scan();
        Assert(missingTarget.status == "REVIEW_REQUIRED", "missing target reviewed");
        Assert(missingTarget.findings.Single().kind == "SUSPECT_MISSING_TARGET", "explicit kind");
        Assert(PrefabUtility.unloadCount == 1, "unload even when finding exists");
        var known = new FakeTarget { properties = new HashSet<string> { "m_Real" } };
        Setup(new PropertyModification { target = known, propertyPath = "m_Real" });
        Assert(RiskScanner.Scan().status == "CLEAR_WITH_LIMITS", "known path valid");
        Setup(new PropertyModification { target = known, propertyPath = "m_Deprecated" });
        var stale = RiskScanner.Scan();
        Assert(stale.status == "REVIEW_REQUIRED" && stale.findings[0].kind == "SUSPECT_UNRESOLVED_PATH", "missing serialized property is reviewed");
        Setup(new PropertyModification { target = known, propertyPath = "m_Deprecated", isDefault = true });
        Assert(RiskScanner.Scan().status == "CLEAR_WITH_LIMITS", "Unity default override not false alarm");
        Setup(new PropertyModification { target = known, propertyPath = "" });
        Assert(RiskScanner.Scan().findings[0].kind == "SUSPECT_EMPTY_PATH", "empty field review");
        Setup(new PropertyModification { target = new GameObject(), propertyPath = "m_Test" });
        Assert(RiskScanner.Scan().status == "INCOMPLETE", "uninspectable target fails closed");
        Setup(); EditorApplication.isCompiling = true;
        Assert(RiskScanner.Scan().status == "INCOMPLETE", "compiling fails closed");
        var parent = Setup();
        var child = new GameObject { name = "Nested", isInstanceRoot = true };
        parent.nodes = new [] { new Transform { gameObject = parent },
            new Transform { gameObject = child } };
        PrefabUtility.mods.Add(child, new [] { new PropertyModification { target = null, propertyPath = "m_StaleChild" } });
        var nested = RiskScanner.Scan();
        Assert(nested.instancesVisited == 2 && nested.status == "REVIEW_REQUIRED",
            "nested prefab instance and source variant both inspected");
        Setup(); PrefabUtility.mods.Clear();
        Assert(RiskScanner.Scan().status == "CLEAR_WITH_LIMITS", "Null property records and no other override can clear within scope");
        Setup(); PrefabUtility.mods.Clear(); PrefabUtility.otherNonDefaultOverrides = true;
        var nullButPresent = RiskScanner.Scan();
        Assert(nullButPresent.status == "REVIEW_REQUIRED", "Null property records cannot silently certify other overrides");
        Assert(nullButPresent.instancesWithUncoveredOverrides == 1 &&
            nullButPresent.findings[0].kind == "OTHER_OVERRIDES_NOT_COVERED",
            "Explicit non-property override finding is preserved");
        Setup(new PropertyModification { target = new FakeTarget(), propertyPath = "m_LocalPosition.x", isDefault = true });
        PrefabUtility.otherNonDefaultOverrides = true;
        var onlyDefaultButOther = RiskScanner.Scan();
        Assert(onlyDefaultButOther.status == "REVIEW_REQUIRED" &&
            onlyDefaultButOther.instancesWithUncoveredOverrides == 1,
            "Default property records with other reported nondefault override require review");
        Setup(); PrefabUtility.throwOnOverrideSummary = true; PrefabUtility.mods.Clear();
        Assert(RiskScanner.Scan().status == "INCOMPLETE", "Override-summary API failure is not a clean pass");
        var structuralInstance = Setup(new PropertyModification {
            target = new FakeTarget { properties = new HashSet<string> { "m_Value" } },
            propertyPath = "m_Value" });
        PrefabUtility.addedComponents[structuralInstance] = new List<int>{1, 2};
        PrefabUtility.removedComponents[structuralInstance] = new List<int>{3};
        PrefabUtility.addedObjects[structuralInstance] = new List<int>{4, 5, 6};
        PrefabUtility.removedObjects[structuralInstance] = new List<int>{7};
        PrefabUtility.otherNonDefaultOverrides = true;
        var structural = RiskScanner.Scan();
        Assert(structural.status == "REVIEW_REQUIRED" && structural.reviews == 4,
            "structural overrides remain visible even when valid property modifications exist");
        Assert(structural.addedComponents == 2 && structural.removedComponents == 1 &&
            structural.addedGameObjects == 3 && structural.removedGameObjects == 1 &&
            structural.structuralRecordsVisited == 7 && structural.instancesWithStructuralOverrides == 1,
            "all four official structural categories are counted independently");
        Assert(structural.findings.All(x => x.kind == "STRUCTURAL_OVERRIDE_REVIEW"),
            "intended structural edits are labeled review, never asserted defects");
        Assert(structural.instancesWithUncoveredOverrides == 0,
            "known structural edits do not generate duplicate unexplained-override warnings");
        string indexed = "m_Waypoints.Array.data[2].m_Position";
        Setup(new PropertyModification { target = new FakeTarget { properties =
            new HashSet<string> { indexed } }, propertyPath = indexed });
        var arrayReview = RiskScanner.Scan();
        Assert(arrayReview.status == "REVIEW_REQUIRED" && arrayReview.indexedCollectionOverrides == 1,
            "valid element-index override must be reviewed for source collection reorder");
        Assert(arrayReview.findings.Count == 1 &&
            arrayReview.findings[0].kind == "INDEXED_COLLECTION_OVERRIDE_REVIEW",
            "valid collection path reported as reorder risk and not as broken property");
        Setup(new PropertyModification { target = new FakeTarget { properties =
            new HashSet<string> { indexed } }, propertyPath = indexed, isDefault = true });
        Assert(RiskScanner.Scan().indexedCollectionOverrides == 0,
            "default override is not an indexed collection risk");
        Setup(new PropertyModification { target = new FakeTarget(), propertyPath = indexed });
        var missingIndexed = RiskScanner.Scan();
        Assert(missingIndexed.reviews == 1 && missingIndexed.indexedCollectionOverrides == 0 &&
            missingIndexed.findings[0].kind == "SUSPECT_UNRESOLVED_PATH",
            "unresolved array property is flagged once, not duplicated");
        string looksSimilar = "m_Serialized.Array.data[x]";
        Setup(new PropertyModification { target = new FakeTarget { properties =
            new HashSet<string>{ looksSimilar } }, propertyPath = looksSimilar });
        Assert(RiskScanner.Scan().indexedCollectionOverrides == 0,
            "non-numeric Array.data-like name is not a collection-index signal");
        Assert(PrefabUtility.unloadCount == 1 && EditorUtility.progressClears == 1,
            "source preview and progress UI released after structural review");
        var structureOnly = Setup();
        PrefabUtility.removedObjects[structureOnly] = new List<int>{1};
        PrefabUtility.mods.Clear(); PrefabUtility.otherNonDefaultOverrides = true;
        var knownStructure = RiskScanner.Scan();
        Assert(knownStructure.status == "REVIEW_REQUIRED" && knownStructure.removedGameObjects == 1,
            "no property records does not hide known removed GameObject overrides");
        Assert(knownStructure.instancesWithUncoveredOverrides == 0,
            "known structure suppresses speculative uncovered category");
        var partialStructure = Setup();
        PrefabUtility.removedComponents[partialStructure] = null;
        Assert(RiskScanner.Scan().status == "INCOMPLETE",
            "null structural API list cannot be treated as empty");
        Setup(); PrefabUtility.throwOnStructuralQuery = true;
        Assert(RiskScanner.Scan().status == "INCOMPLETE" && PrefabUtility.unloadCount == 1,
            "structural API exception fails closed and releases preview prefab");
        var overLimit = Setup();
        PrefabUtility.addedObjects[overLimit] = Enumerable.Range(0,
            RiskScanner.MaximumStructuralRecords + 1).ToList();
        Assert(RiskScanner.Scan().status == "INCOMPLETE" &&
            RiskScanner.MaximumStructuralRecords > 0, "structural record cap fails closed");
        Setup(); PrefabUtility.prefabs["Assets/Variant.prefab"].isInstanceRoot = false;
        var ordinaryPrefab = RiskScanner.Scan();
        Assert(ordinaryPrefab.instancesVisited == 0 && ordinaryPrefab.status == "REVIEW_REQUIRED",
            "No instance roots were inspected, so avoid unqualified project-clear");
        Setup(); PrefabUtility.throwOnUnload = true;
        Assert(RiskScanner.Scan().status == "INCOMPLETE", "unload failure fails closed");
        Setup(); AssetDatabase.guids = new [] { "abc", "abc" };
        Assert(RiskScanner.Scan().status == "INCOMPLETE", "duplicate GUID result fails closed");
        Setup(); AssetDatabase.guids = null;
        Assert(RiskScanner.Scan().status == "INCOMPLETE", "null AssetDatabase scan fails closed");
        Setup(); AssetDatabase.guids = Array.Empty<string>();
        Assert(RiskScanner.Scan().status == "REVIEW_REQUIRED", "no prefabs cannot certify risk absent");
        Setup(); AssetDatabase.paths.Clear();
        Assert(RiskScanner.Scan().status == "INCOMPLETE", "unresolved GUID fails closed");
        Setup(); AssetDatabase.guids = new [] { "throw" };
        Assert(RiskScanner.Scan().status == "INCOMPLETE", "GUID lookup exception fails closed");
        Setup(); AssetDatabase.paths["abc"] = "Packages/Alien.prefab";
        Assert(RiskScanner.Scan().status == "INCOMPLETE", "out-of-scope asset refused");
        Setup(); AssetDatabase.paths["abc"] = "Assets/../Other.prefab";
        Assert(RiskScanner.Scan().status == "INCOMPLETE", "traversal asset refused");
        Setup(); PrefabUtility.prefabs.Clear();
        Assert(RiskScanner.Scan().status == "INCOMPLETE", "load failure fails closed");
        Assert(PrefabUtility.unloadCount == 0, "no fabricated unloading when nothing loaded");
        Setup(); Assert(RiskScanner.Scan("Packages").status == "INCOMPLETE", "refuse non-Assets folder");
        Setup(); AssetDatabase.guids = Enumerable.Range(0, 2001).Select(x => "guid" + x).ToArray();
        Assert(RiskScanner.Scan().status == "INCOMPLETE", "cap fails closed");
        Setup();
        string dir = Path.Combine(Path.GetTempPath(), "hpr-private-contract-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string oldDataPath = Application.dataPath;
        string project = Path.Combine(dir, "buyer-project");
        Directory.CreateDirectory(Path.Combine(project, "Assets"));
        Application.dataPath = Path.Combine(project, "Assets");
        try
        {
            string filename = Path.Combine(dir, "fresh.json");
            RiskWindow.ExportFreshJson(filename, RiskScanner.Scan());
            Assert(File.ReadAllText(filename).Contains("CLEAR_WITH_LIMITS"), "create fresh JSON result");
            bool rejected = false;
            try { RiskWindow.ExportFreshJson(filename, RiskScanner.Scan()); } catch (IOException) { rejected = true; }
            Assert(rejected, "existing report cannot be overwritten");
            rejected = false;
            try { RiskWindow.ExportFreshJson(Path.Combine(project, "Assets", "no.json"), RiskScanner.Scan()); }
            catch (IOException) { rejected = true; }
            Assert(rejected, "cannot export within Unity project");
            try
            {
                string alias = Path.Combine(dir, "linked-output");
                Directory.CreateSymbolicLink(alias, Path.Combine(project, "Assets"));
                rejected = false;
                try { RiskWindow.ExportFreshJson(Path.Combine(alias, "bad.json"), RiskScanner.Scan()); }
                catch (IOException) { rejected = true; }
                Assert(rejected && !File.Exists(Path.Combine(project, "Assets", "bad.json")),
                    "symlinked parent cannot redirect reports into Assets");
                string aliasProject = Path.Combine(dir, "project-alias");
                Directory.CreateSymbolicLink(aliasProject, project);
                Application.dataPath = Path.Combine(aliasProject, "Assets");
                rejected = false;
                try { RiskWindow.ExportFreshJson(Path.Combine(dir, "export-through-linked-project.json"), RiskScanner.Scan()); }
                catch (IOException) { rejected = true; }
                Assert(rejected, "a linked Unity project path cannot be used for an unsafe export boundary");
                Application.dataPath = Path.Combine(project, "Assets");
                rejected = false;
                try { RiskWindow.ExportFreshJson(Path.Combine(dir, "nonexistent", "out.json"), RiskScanner.Scan()); }
                catch (IOException) { rejected = true; }
                Assert(rejected, "parent folder must exist rather than create unknown paths");
            }
            finally { Application.dataPath = oldDataPath; }
        }
        finally
        {
            Application.dataPath = oldDataPath;
            // These links are owned synthetic test fixtures only.
            foreach (var name in new [] { "linked-output", "project-alias" })
            {
                string link = Path.Combine(dir, name);
                if (Directory.Exists(link)) Directory.Delete(link);
            }
            Directory.Delete(dir, recursive: true);
        }
        var window = RiskWindow.Open();
        var field = typeof(RiskWindow).GetField("report", System.Reflection.BindingFlags.NonPublic |
            System.Reflection.BindingFlags.Instance);
        var onGui = typeof(RiskWindow).GetMethod("OnGUI", System.Reflection.BindingFlags.NonPublic |
            System.Reflection.BindingFlags.Instance);
        Assert(field != null && onGui != null, "GUI code accessible in private test");
        var sample = new RiskReport { status = "REVIEW_REQUIRED", prefabsVisited = 2,
            instancesVisited = 2 };
        for (int i = 0; i < 110; ++i)
            sample.findings.Add(new RiskFinding { prefab = i % 2 == 0 ? "Assets/A.prefab" : "Assets/B.prefab",
                property = "m_Path" + i, kind = "SUSPECT_UNRESOLVED_PATH", detail = "Review" });
        field.SetValue(window, sample);
        GUILayout.Buttons.Clear(); EditorGUILayout.Labels.Clear(); EditorGUILayout.HelpBoxes.Clear();
        onGui.Invoke(window, null);
        Assert(GUILayout.Buttons.Count(b => b.StartsWith("Select prefab:")) == 2,
            "one prefab navigation button per displayed group, not one per finding");
        Assert(EditorGUILayout.Labels.Count(x => x.StartsWith("SUSPECT_UNRESOLVED_PATH")) == 80,
            "large scan truncates UI rows without truncating report data");
        Assert(sample.findings.Count == 110 && EditorGUILayout.HelpBoxes.Any(x => x.Contains("110")),
            "full findings retained and precise visible-count warning displayed");
        Assert(EditorGUILayout.HelpBoxes.All(x => !x.Contains("Clear to release")),
            "risk summary does not promise buyer certification");
        Console.WriteLine("SIMULATED_GUI_READBACK groups=2 visible=80 total=110");
        Console.WriteLine("SIMULATED_EDITOR_API_CONTRACT_PASS assertions=" + verified);
        Console.WriteLine("NOT_NATIVE_UNITY_EDITOR_IMPORT_OR_BUYER_ACCEPTANCE");
    }
}
