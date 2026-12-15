#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HPR.ArchivePreflight
{
    /// <summary>Read-only two-file pre-import comparison. No AssetDatabase import.</summary>
    public sealed class HprUnitypackageArchiveWindow : EditorWindow
    {
        private string previousPath = "";
        private string updatedPath = "";
        private string notice = "Choose existing and proposed .unitypackage files. Nothing is imported.";
        private HprArchiveUpgradePreview preview;
        private HprSavedReferenceImpactReport referenceImpact;
        private HprArchiveDependencyReport dependencyReview;
        private bool useDependencyBaseline;
        private HprArchiveCoexistencePreview coexistencePreview;
        private HprArchiveInspection previous;
        private HprArchiveInspection updated;
        private Vector2 scroll;
        private bool scanning;
        private bool showReferenceImpact = true;
        private bool showExamples;
        private bool showInputs = true;
        private bool showTechnical;
        private bool showCoverage;

        private bool HasResult => preview != null || coexistencePreview != null || dependencyReview != null;
        private void ClearResult()
        {
            preview = null; coexistencePreview = null; referenceImpact = null; dependencyReview = null;
            previous = null; updated = null;
            scroll = Vector2.zero; showInputs = true;
            notice = "Inputs changed. Run a new review; nothing has been imported.";
        }

        private void PickArchive(bool old)
        {
            string path = EditorUtility.OpenFilePanel(old ? "Existing Unitypackage" : "Proposed Unitypackage", "", "unitypackage");
            if (string.IsNullOrEmpty(path)) return;
            if (old) previousPath = path; else updatedPath = path;
            ClearResult();
        }

        private void DrawArchivePicker(bool old)
        {
            string path = old ? previousPath : updatedPath;
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button(old ? "Choose existing package" : "Choose updated package", GUILayout.Width(180)))
                PickArchive(old);
            // Show a readable basename by default; exact local paths are secondary.
            GUILayout.Label(new GUIContent(string.IsNullOrEmpty(path) ? "No archive selected" : Path.GetFileName(path), path),
                EditorStyles.wordWrappedLabel);
            EditorGUILayout.EndHorizontal();
        }

        [MenuItem("Tools/HPR/Unitypackage Upgrade Preflight")]
        public static void Open()
        {
            var view = GetWindow<HprUnitypackageArchiveWindow>("Unitypackage Preflight");
            view.minSize = new Vector2(740, 460);
            view.Show();
        }

        private void OnGUI()
        {
            GUILayout.Space(8);
            GUILayout.Label("Unitypackage Preflight", new GUIStyle(EditorStyles.boldLabel) { fontSize = 18 });
            EditorGUILayout.LabelField("Review archives before importing. No project changes.", EditorStyles.wordWrappedLabel);
            GUILayout.Space(5);
            EditorGUI.BeginDisabledGroup(scanning);
            showInputs = EditorGUILayout.Foldout(showInputs, "Package selection and review", true);
            if (showInputs)
            {
                DrawArchivePicker(true);
                DrawArchivePicker(false);
                bool baseline = EditorGUILayout.ToggleLeft("Use existing archive as a dependency baseline (not installed state)", useDependencyBaseline);
                if (baseline != useDependencyBaseline)
                {
                    useDependencyBaseline = baseline;
                    ClearResult();
                }
                EditorGUI.BeginDisabledGroup(string.IsNullOrEmpty(updatedPath) ||
                    (useDependencyBaseline && string.IsNullOrEmpty(previousPath)));
                if (GUILayout.Button("Review dependencies INSIDE proposed package", GUILayout.Height(28)))
                    BeginDependencyScan();
                EditorGUI.EndDisabledGroup();
                EditorGUI.BeginDisabledGroup(string.IsNullOrEmpty(previousPath) || string.IsNullOrEmpty(updatedPath));
                if (GUILayout.Button("Review an UPGRADE (old replaced by new)", GUILayout.Height(25)))
                    BeginScan(false);
                if (GUILayout.Button("Review UPGRADE + selected saved project files", GUILayout.Height(25)))
                    BeginScan(false, true);
                if (GUILayout.Button("Check COEXISTENCE (both packages together)", GUILayout.Height(25)))
                    BeginScan(true);
                EditorGUI.EndDisabledGroup();
                EditorGUILayout.LabelField("For saved reference review, select saved scenes, prefabs or assets in the Project window. Folders, unsaved edits and binary assets are not scanned.", EditorStyles.wordWrappedLabel);
                showExamples = EditorGUILayout.Foldout(showExamples, "Try included original examples", true);
                if (showExamples)
                {
                    EditorGUILayout.HelpBox("Original teaching examples, deliberately constructed; no engine bug or installation approval is implied.", MessageType.Info);
                    EditorGUILayout.BeginHorizontal();
                    if (GUILayout.Button("Try example: additions only")) TryIncludedExample(false);
                    if (GUILayout.Button("Try example: replaced GUID")) TryIncludedExample(true);
                    EditorGUILayout.EndHorizontal();
                    if (GUILayout.Button("Try coexistence: competing packages use the same path")) TryCoexistenceExample();
                }
            }
            else
            {
                EditorGUILayout.LabelField("Proposed: " + (string.IsNullOrEmpty(updatedPath) ? "None" : Path.GetFileName(updatedPath)), EditorStyles.wordWrappedLabel);
                if (!string.IsNullOrEmpty(previousPath))
                    EditorGUILayout.LabelField("Existing: " + Path.GetFileName(previousPath), EditorStyles.wordWrappedLabel);
            }
            EditorGUI.EndDisabledGroup();
            if (scanning) EditorGUILayout.HelpBox("Inspecting package archives. Cancel via the Unity progress panel.", MessageType.Warning);
            if (!HasResult || scanning || notice.StartsWith("New ", StringComparison.Ordinal) ||
                notice.StartsWith("Report was not written", StringComparison.Ordinal))
                EditorGUILayout.HelpBox(notice, scanning ? MessageType.Info : MessageType.None);
            GUILayout.Space(6);
            if (dependencyReview != null) { DrawDependencies(); return; }
            if (coexistencePreview != null) { DrawCoexistence(); return; }
            if (preview == null) return;
            GUILayout.Label("UPGRADE VERDICT — " + preview.status, EditorStyles.boldLabel);
            GUILayout.Label("Old assets: " + preview.legacyAssets + " | New assets: " + preview.updatedAssets +
                " | Added: " + preview.addedPaths + " | Removed: " + preview.removedPaths +
                " | Replaced GUID: " + preview.replacedGuids);
            GUILayout.Label("Same-GUID source changes: " + preview.sourceChanges +
                " | Import settings changes: " + preview.importerChanges +
                " | Moved paths: " + preview.movedPaths);
            if (preview.incomplete)
                EditorGUILayout.HelpBox("INCOMPLETE — do not use this result to approve installation.", MessageType.Error);
            EditorGUI.BeginDisabledGroup(scanning);
            if (GUILayout.Button("Export result to a NEW JSON file"))
            {
                string destination = EditorUtility.SaveFilePanel("Save upgrade preview (new file)", "",
                    "unitypackage-upgrade-preview.json", "json");
                if (!string.IsNullOrEmpty(destination))
                {
                    try { HprUnitypackageArchiveReader.ExportNew(preview, destination); notice = "New report saved."; }
                    catch (Exception e) { notice = "Report was not written: " + e.Message; }
                }
            }
            EditorGUI.EndDisabledGroup();
            scroll = EditorGUILayout.BeginScrollView(scroll);
            if (previous != null && previous.status == "INCOMPLETE")
                EditorGUILayout.HelpBox("Existing archive invalid: " + previous.reason, MessageType.Error);
            if (updated != null && updated.status == "INCOMPLETE")
                EditorGUILayout.HelpBox("Proposed archive invalid: " + updated.reason, MessageType.Error);
            if (referenceImpact != null) DrawReferenceImpact();
            foreach (var finding in preview.findings ?? new HprArchiveDifference[0])
            {
                GUILayout.Label(finding.kind, EditorStyles.boldLabel);
                EditorGUILayout.LabelField("Before: " + finding.before, EditorStyles.wordWrappedLabel);
                EditorGUILayout.LabelField("After: " + finding.after, EditorStyles.wordWrappedLabel);
                EditorGUILayout.LabelField(finding.guidance, EditorStyles.wordWrappedLabel);
                GUILayout.Space(7);
            }
            EditorGUILayout.HelpBox(preview.limitation, MessageType.Warning);
            EditorGUILayout.EndScrollView();
        }

        private void DrawDependencies()
        {
            var d = dependencyReview;
            string headline = d.incomplete ? "Review incomplete — do not approve installation" :
                d.externalCandidates > 0 ? "References outside the proposed archive" :
                "No external reference candidates in the checked text";
            GUILayout.Label(headline, new GUIStyle(EditorStyles.boldLabel) { fontSize = 16, wordWrap = true });
            EditorGUILayout.HelpBox(d.incomplete ? d.reason :
                d.externalCandidates > 0 ? "Review the external candidates below. They may require another package or an existing project asset." :
                "This checks selected saved text formats only. Test a real disposable project before distributing.",
                d.incomplete ? MessageType.Error : d.externalCandidates > 0 ? MessageType.Warning : MessageType.Info);
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label("External references: " + d.externalCandidates, EditorStyles.boldLabel);
            GUILayout.Label("Only in baseline: " + d.baselineOnlyCandidates, EditorStyles.boldLabel);
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.LabelField("Saved text scanned: " + d.scannedPayloads + " / " + d.supportedPayloads +
                " | Other payloads excluded: " + d.unsupportedPayloads, EditorStyles.wordWrappedLabel);
            EditorGUILayout.LabelField("Included candidates: " + d.includedCandidates + "  |  Built-in patterns: " + d.builtinCandidates,
                EditorStyles.wordWrappedLabel);
            EditorGUILayout.HelpBox(d.limitation, MessageType.Warning);
            EditorGUI.BeginDisabledGroup(scanning);
            if (GUILayout.Button("Export dependency review to a NEW JSON file"))
            {
                string destination = EditorUtility.SaveFilePanel("Save dependency review", "",
                    "unitypackage-dependency-review.json", "json");
                if (!string.IsNullOrEmpty(destination))
                {
                    try
                    {
                        HprArchiveSavedReferenceImpact.ExportNew(JsonUtility.ToJson(dependencyReview, true),
                            destination, Directory.GetParent(Application.dataPath).FullName);
                        notice = "New dependency report saved.";
                    }
                    catch (Exception e) { notice = "Report was not written: " + e.Message; }
                }
            }
            EditorGUI.EndDisabledGroup();
            scroll = EditorGUILayout.BeginScrollView(scroll);
            foreach (var row in d.findings.Take(80))
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                GUILayout.Label(string.IsNullOrEmpty(row.baselinePath) ?
                    "Not found in proposed archive" : "Target appears only in the baseline archive", EditorStyles.boldLabel);
                EditorGUILayout.LabelField("Referenced by: " + row.sourcePath + " (line " + row.line + ")", EditorStyles.wordWrappedLabel);
                if (!string.IsNullOrEmpty(row.baselinePath))
                    EditorGUILayout.LabelField("Target asset: " + row.baselinePath, EditorStyles.wordWrappedLabel);
                if (showTechnical)
                    EditorGUILayout.LabelField(row.kind + " | GUID " + row.targetGuid + " | local fileID " + row.fileID, EditorStyles.wordWrappedLabel);
                EditorGUILayout.EndVertical();
            }
            showTechnical = EditorGUILayout.Foldout(showTechnical, "Technical identifiers and status", true);
            if (showTechnical) EditorGUILayout.LabelField(d.status + " — " + d.reason, EditorStyles.wordWrappedLabel);
            showCoverage = EditorGUILayout.Foldout(showCoverage, "Per-file scan coverage (" + d.coverage.Length + " rows)", true);
            if (showCoverage)
                foreach (var row in d.coverage.Take(128))
                    EditorGUILayout.LabelField(row.status + " — " + row.assetPath +
                        " | Candidates: " + row.candidates.Length + " | Unclassified: " + row.unclassifiedMentions,
                        EditorStyles.wordWrappedLabel);
            if (dependencyReview.findings.Length > 80 || dependencyReview.coverage.Length > 128)
                EditorGUILayout.HelpBox("Display is bounded; export the retained rows for the full review.", MessageType.Info);
            EditorGUILayout.EndScrollView();
        }

        private void BeginDependencyScan()
        {
            if (scanning) return;
            scanning = true;
            preview = null; coexistencePreview = null; referenceImpact = null; dependencyReview = null;
            notice = "Checking saved text references inside the proposed package. Nothing is imported.";
            string newFile = updatedPath, oldFile = previousPath;
            bool baseline = useDependencyBaseline;
            EditorApplication.delayCall += () =>
            {
                try
                {
                    if (this == null) return;
                    Func<bool> cancel = () => EditorUtility.DisplayCancelableProgressBar(
                        "HPR Archive Dependency Review", "Inspecting bounded archive payloads", 0.5f);
                    previous = baseline ? HprUnitypackageArchiveReader.Inspect(oldFile, cancel) : null;
                    updated = previous != null && previous.status != "READABLE_STRICT_ARCHIVE" ? null :
                        HprUnitypackageArchiveReader.Inspect(newFile, cancel, true);
                    dependencyReview = HprArchiveSerializedDependencies.Analyze(updated, previous);
                    scroll = Vector2.zero; showInputs = false;
                    notice = dependencyReview.incomplete ? "Dependency review incomplete; inspect retained coverage." :
                        "Saved dependency candidates reviewed. Verify actual import and target resolution separately.";
                }
                catch (Exception e) { dependencyReview = null; notice = "Review stopped: " + e.Message; }
                finally { EditorUtility.ClearProgressBar(); scanning = false; if (this != null) Repaint(); }
            };
        }

        private void DrawReferenceImpact()
        {
            GUILayout.Space(10);
            showReferenceImpact = EditorGUILayout.Foldout(showReferenceImpact,
                "SAVED REFERENCE IMPACT — " + referenceImpact.status, true);
            if (!showReferenceImpact) return;
            EditorGUILayout.HelpBox(referenceImpact.reason, referenceImpact.incomplete ? MessageType.Warning : MessageType.Info);
            GUILayout.Label("Selected / scanned: " + referenceImpact.selectedFiles + " / " + referenceImpact.scannedFiles +
                " | Affected: " + referenceImpact.affectedCandidates + " | Unclassified mentions: " +
                referenceImpact.unclassifiedMentions);
            EditorGUILayout.HelpBox(referenceImpact.limitation, MessageType.Warning);
            if (GUILayout.Button("Export saved reference review to a NEW JSON file"))
            {
                string destination = EditorUtility.SaveFilePanel("Save selected reference review", "",
                    "unitypackage-reference-impact.json", "json");
                if (!string.IsNullOrEmpty(destination))
                {
                    try
                    {
                        HprArchiveSavedReferenceImpact.ExportNew(JsonUtility.ToJson(referenceImpact, true),
                            destination, Directory.GetParent(Application.dataPath).FullName);
                        notice = "New selected-reference report saved.";
                    }
                    catch (Exception e) { notice = "Report was not written: " + e.Message; }
                }
            }
            foreach (var row in referenceImpact.files.Take(128))
            {
                EditorGUILayout.LabelField(row.status + " — " + row.assetPath +
                    " | Candidates: " + row.oldGuidCandidates + " | Affected: " + row.affectedCandidates,
                    EditorStyles.wordWrappedLabel);
                if (!string.IsNullOrEmpty(row.detail))
                    EditorGUILayout.LabelField(row.detail, EditorStyles.wordWrappedLabel);
            }
            foreach (var row in referenceImpact.findings.Take(80))
            {
                GUILayout.Label(row.kind, EditorStyles.boldLabel);
                EditorGUILayout.LabelField(row.assetPath + " : line " + row.line +
                    (string.IsNullOrEmpty(row.fileID) ? "" : " | local fileID " + row.fileID),
                    EditorStyles.wordWrappedLabel);
                EditorGUILayout.LabelField("Old: " + row.oldArchivePath + " | Proposed GUID location: " +
                    (string.IsNullOrEmpty(row.updatedArchivePath) ? "(not present / unclassified)" : row.updatedArchivePath),
                    EditorStyles.wordWrappedLabel);
                if (row.pathChanged || row.sourceChanged || row.importerChanged || row.assetKindChanged)
                    EditorGUILayout.LabelField("Changed: path " + row.pathChanged + ", source " + row.sourceChanged +
                        ", importer " + row.importerChanged + ", asset kind " + row.assetKindChanged,
                        EditorStyles.wordWrappedLabel);
                EditorGUILayout.LabelField(row.guidance, EditorStyles.wordWrappedLabel);
                GUILayout.Space(4);
            }
            if (referenceImpact.findings.Length > 80)
                EditorGUILayout.HelpBox("First 80 findings displayed; the new JSON report includes all retained findings.", MessageType.Info);
            GUILayout.Space(10);
        }

        private void DrawCoexistence()
        {
            GUILayout.Label("INDEPENDENT-PACKAGE COEXISTENCE — " + coexistencePreview.status,
                EditorStyles.boldLabel);
            GUILayout.Label("First archive: " + coexistencePreview.firstArchiveAssets +
                " assets | Second: " + coexistencePreview.secondArchiveAssets +
                " | GUID collisions: " + coexistencePreview.guidCollisions +
                " | Path collisions: " + coexistencePreview.pathCollisions +
                " | Case-only path collisions: " + coexistencePreview.caseOnlyPathCollisions);
            GUILayout.Label("Shared identity with different source/settings: " +
                coexistencePreview.overwriteRisks + " | Exactly shared assets: " +
                coexistencePreview.identicalSharedAssets);
            GUILayout.Label("File/directory or folder-case hierarchy risks: " + coexistencePreview.hierarchyCollisions);
            if (coexistencePreview.incomplete)
                EditorGUILayout.HelpBox("INCOMPLETE — do not infer that simultaneous installation is safe.",
                    MessageType.Error);
            else if (coexistencePreview.status == "REVIEW_SHARED_IDENTITIES")
                EditorGUILayout.HelpBox("The archives contain exactly shared asset identities. This is not a clean independent-package result: coordinate ownership, updates and removal of the shared content before distributing them as separate products.", MessageType.Warning);
            EditorGUI.BeginDisabledGroup(scanning);
            if (GUILayout.Button("Export coexistence review to a NEW JSON file"))
            {
                string destination = EditorUtility.SaveFilePanel("Save independent package coexistence preview", "",
                    "unitypackage-coexistence-review.json", "json");
                if (!string.IsNullOrEmpty(destination))
                {
                    try { HprArchiveCoexistence.ExportNew(coexistencePreview, destination);
                        notice = "New coexistence report saved."; }
                    catch (Exception e) { notice = "Report not written: " + e.Message; }
                }
            }
            EditorGUI.EndDisabledGroup();
            scroll = EditorGUILayout.BeginScrollView(scroll);
            if (previous != null && previous.status == "INCOMPLETE")
                EditorGUILayout.HelpBox("First archive incomplete: " + previous.reason, MessageType.Error);
            if (updated != null && updated.status == "INCOMPLETE")
                EditorGUILayout.HelpBox("Second archive incomplete: " + updated.reason, MessageType.Error);
            foreach (var finding in coexistencePreview.findings ?? new HprArchiveDifference[0])
            {
                GUILayout.Label(finding.kind, EditorStyles.boldLabel);
                EditorGUILayout.LabelField("First: " + finding.before, EditorStyles.wordWrappedLabel);
                EditorGUILayout.LabelField("Second: " + finding.after, EditorStyles.wordWrappedLabel);
                EditorGUILayout.LabelField(finding.guidance, EditorStyles.wordWrappedLabel);
                GUILayout.Space(7);
            }
            EditorGUILayout.HelpBox(coexistencePreview.limitation, MessageType.Warning);
            EditorGUILayout.EndScrollView();
        }

        private void TryCoexistenceExample()
        {
            const string root = "Assets/HPRArchivePreflight/Samples";
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string source = Path.Combine(projectRoot, root, "HprExample-baseline.unitypackage");
            string competing = Path.Combine(projectRoot, root, "HprExample-changed_guid.unitypackage");
            if (!File.Exists(source) || !File.Exists(competing))
            {
                preview = null; coexistencePreview = null; referenceImpact = null; dependencyReview = null;
                notice = "Original examples missing. Re-import the complete package or select two archives.";
                return;
            }
            previousPath = source;
            updatedPath = competing;
            BeginScan(true);
        }

        private void TryIncludedExample(bool deliberateGuidChange)
        {
            const string root = "Assets/HPRArchivePreflight/Samples";
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string source = Path.Combine(projectRoot, root, "HprExample-baseline.unitypackage");
            string proposed = Path.Combine(projectRoot, root,
                deliberateGuidChange ? "HprExample-changed_guid.unitypackage" :
                    "HprExample-additions_only.unitypackage");
            if (!File.Exists(source) || !File.Exists(proposed))
            {
                preview = null; coexistencePreview = null; referenceImpact = null; dependencyReview = null;
                notice = "The original example archives are missing. Re-import the complete " +
                    "package or choose two existing local .unitypackage files yourself.";
                return;
            }
            previousPath = source;
            updatedPath = proposed;
            BeginScan(false);
        }

        private void BeginScan(bool checkIndependentPackageCoexistence, bool scanSelectedReferences = false)
        {
            if (scanning) return;
            string[] selectedFiles;
            string projectRoot;
            try
            {
                selectedFiles = scanSelectedReferences ?
                    Selection.assetGUIDs.Take(129).Select(g => AssetDatabase.GUIDToAssetPath(g)).ToArray() : null;
                projectRoot = Directory.GetParent(Application.dataPath).FullName;
            }
            catch (Exception e)
            {
                preview = null; coexistencePreview = null; referenceImpact = null; dependencyReview = null;
                notice = "Cannot capture the explicit saved-file selection: " + e.Message;
                return;
            }
            scanning = true;
            preview = null; coexistencePreview = null; referenceImpact = null; dependencyReview = null;
            notice = checkIndependentPackageCoexistence ?
                "Checking two independent packages for collisions without importing." :
                "Scanning old and new archives. The progress panel supports cancellation.";
            Repaint();
            string oldFile = previousPath;
            string newFile = updatedPath;
            // Capture the explicit Project selection before the delayed scan. Do not
            // open scenes or select/load assets to manufacture evidence.
            EditorApplication.delayCall += () =>
            {
                try
                {
                    if (this == null) return;
                    Func<bool> cancelOld = () => EditorUtility.DisplayCancelableProgressBar(
                        "HPR Upgrade Preflight", "Reading existing archive", 0.28f);
                    Func<bool> cancelNew = () => EditorUtility.DisplayCancelableProgressBar(
                        "HPR Upgrade Preflight", "Reading proposed archive", 0.72f);
                    previous = HprUnitypackageArchiveReader.Inspect(oldFile, cancelOld);
                    updated = previous.status == "INCOMPLETE" ? null :
                        HprUnitypackageArchiveReader.Inspect(newFile, cancelNew);
                    if (checkIndependentPackageCoexistence)
                    {
                        coexistencePreview = HprArchiveCoexistence.Compare(previous, updated);
                        scroll = Vector2.zero; showInputs = false;
                        notice = coexistencePreview.incomplete ?
                            "Cannot evaluate two independent packages: invalid, incomplete or canceled input." :
                            "Coexistence preview complete. Test the two packages together in a disposable project.";
                    }
                    else
                    {
                        preview = HprUnitypackageArchiveReader.Compare(previous, updated);
                        scroll = Vector2.zero; showInputs = false;
                        notice = preview.incomplete ? "Cannot approve: incomplete/malformed archive or canceled scan." :
                            "Upgrade preview finished. Test actual customer project references.";
                        if (scanSelectedReferences && !preview.incomplete)
                        {
                            Func<bool> cancelImpact = () => EditorUtility.DisplayCancelableProgressBar(
                                "HPR Upgrade Preflight", "Reading selected saved project files", 0.9f);
                            referenceImpact = HprArchiveSavedReferenceImpact.Analyze(previous, updated,
                                projectRoot, selectedFiles, cancelImpact);
                            notice = referenceImpact.incomplete ?
                                "Saved reference review incomplete; inspect the coverage and candidate rows." :
                                "Selected saved reference review complete within its text-only limits.";
                        }
                    }
                }
                catch (Exception e) { preview = null; coexistencePreview = null; referenceImpact = null; dependencyReview = null;
                    notice = "Scan stopped: " + e.Message; }
                finally { EditorUtility.ClearProgressBar(); scanning = false; if (this != null) Repaint(); }
            };
        }
    }
}
#endif
