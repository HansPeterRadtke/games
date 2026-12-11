#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using HPR.AnimatorContract;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class HprAnimatorContractNativeQa
{
    private const string BrokenPath = "Assets/HprAnimatorQaBroken.controller";
    private const string GoodPath = "Assets/HprAnimatorQaGood.controller";
    private const string LogicBrokenPath = "Assets/HprAnimatorQaImpossible.controller";
    private const string LogicGoodPath = "Assets/HprAnimatorQaFeasible.controller";
    private static void Check(bool valid, string message)
    { if (!valid) throw new InvalidOperationException("ANIMATOR_AUDIT_QA: " + message); }

    private static string Hash(string path)
    {
        using (var stream = File.OpenRead(path))
        using (var sha = SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
    }

    private static AnimatorController MakeController(string path, bool broken)
    {
        var controller = AnimatorController.CreateAnimatorControllerAtPath(path);
        Check(controller != null, "Controller creation failed " + path);
        controller.AddParameter("Walking", AnimatorControllerParameterType.Bool);
        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
        var root = controller.layers[0].stateMachine;
        var idle = root.AddState("Idle");
        var walk = root.AddState("Walk");
        var go = idle.AddTransition(walk);
        go.hasExitTime = false;
        if (broken)
        {
            go.AddCondition(AnimatorConditionMode.If, 0f, "DeletedParameter");
            go.AddCondition(AnimatorConditionMode.If, 0f, "Speed");
            walk.speedParameterActive = true;
            walk.speedParameter = "MissingSpeed";
            walk.mirrorParameterActive = true;
            walk.mirrorParameter = "Speed"; // A Float is invalid for mirror's Bool value.
            var nested = root.AddStateMachine("Nested Combat");
            var nestedAttack = nested.AddState("Attack");
            var nestedAny = nested.AddAnyStateTransition(nestedAttack);
            nestedAny.AddCondition(AnimatorConditionMode.If, 0f, "DeletedNested");
            nestedAttack.cycleOffsetParameterActive = true;
            nestedAttack.cycleOffsetParameter = "MissingCycleOffset";
            nestedAttack.timeParameterActive = true;
            nestedAttack.timeParameter = "Walking"; // A Bool is invalid for normalized time.
            var any = root.AddAnyStateTransition(walk);
            any.AddCondition(AnimatorConditionMode.If, 0f, "DeletedAnyState");
            var tree = new BlendTree { name = "BrokenBlend", blendType = BlendTreeType.Simple1D,
                blendParameter = "DeletedBlendSpeed" };
            AssetDatabase.AddObjectToAsset(tree, controller);
            idle.motion = tree;
            EditorUtility.SetDirty(tree);
        }
        else
        {
            go.AddCondition(AnimatorConditionMode.If, 0f, "Walking");
            var back = walk.AddTransition(idle);
            back.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");
            walk.speedParameterActive = true;
            walk.speedParameter = "Speed";
            walk.mirrorParameterActive = true;
            walk.mirrorParameter = "Walking";
            var tree = new BlendTree { name = "ValidBlend", blendType = BlendTreeType.Simple1D,
                blendParameter = "Speed" };
            AssetDatabase.AddObjectToAsset(tree, controller);
            idle.motion = tree;
            EditorUtility.SetDirty(tree);
        }
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        return controller;
    }

    // Intentionally different from the older missing/type-mismatch fixture:
    // all parameters exist and have valid modes, yet conjunctions cannot
    // be true. These are real, serialised native Animator Controller assets.
    private static AnimatorController MakeConditionLogicController(string path, bool broken)
    {
        var controller = AnimatorController.CreateAnimatorControllerAtPath(path);
        Check(controller != null, "Condition logic controller could not be created");
        controller.AddParameter("Flag", AnimatorControllerParameterType.Bool);
        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
        controller.AddParameter("Count", AnimatorControllerParameterType.Int);
        controller.AddParameter("Go", AnimatorControllerParameterType.Trigger);
        var root = controller.layers[0].stateMachine;
        var idle = root.AddState("Start");
        root.defaultState = idle;
        var done = root.AddState("Done");
        int count = broken ? 6 : 4;
        for (int i = 0; i < count; i++)
        {
            var transition = idle.AddTransition(done);
            transition.hasExitTime = false;
            if (broken)
            {
                switch (i)
                {
                    case 0: // Cannot be both true and false.
                        transition.AddCondition(AnimatorConditionMode.If, 0f, "Flag");
                        transition.AddCondition(AnimatorConditionMode.IfNot, 0f, "Flag");
                        break;
                    case 1: // Strict float intervals disjoint.
                        transition.AddCondition(AnimatorConditionMode.Greater, 0.8f, "Speed");
                        transition.AddCondition(AnimatorConditionMode.Less, 0.2f, "Speed");
                        break;
                    case 2: // Even equal boundaries are impossible.
                        transition.AddCondition(AnimatorConditionMode.Greater, 0.5f, "Speed");
                        transition.AddCondition(AnimatorConditionMode.Less, 0.5f, "Speed");
                        break;
                    case 3: // >2 and <4 allow 3, but explicitly exclude 3.
                        transition.AddCondition(AnimatorConditionMode.Greater, 2f, "Count");
                        transition.AddCondition(AnimatorConditionMode.Less, 4f, "Count");
                        transition.AddCondition(AnimatorConditionMode.NotEqual, 3f, "Count");
                        break;
                    case 4: // Cannot equal two different integers.
                        transition.AddCondition(AnimatorConditionMode.Equals, 3f, "Count");
                        transition.AddCondition(AnimatorConditionMode.Equals, 4f, "Count");
                        break;
                    case 5: // Equal and not equal the same integer.
                        transition.AddCondition(AnimatorConditionMode.Equals, 5f, "Count");
                        transition.AddCondition(AnimatorConditionMode.NotEqual, 5f, "Count");
                        break;
                }
            }
            else
            {
                switch (i)
                {
                    case 0: // A repeated If condition is harmless.
                        transition.AddCondition(AnimatorConditionMode.If, 0f, "Flag");
                        transition.AddCondition(AnimatorConditionMode.If, 0f, "Flag");
                        break;
                    case 1: // Nonempty Float interval exists.
                        transition.AddCondition(AnimatorConditionMode.Greater, 0.8f, "Speed");
                        transition.AddCondition(AnimatorConditionMode.Less, 1.2f, "Speed");
                        break;
                    case 2: // >2 and <4 allow exactly 3 (not excluded).
                        transition.AddCondition(AnimatorConditionMode.Greater, 2f, "Count");
                        transition.AddCondition(AnimatorConditionMode.Less, 4f, "Count");
                        transition.AddCondition(AnimatorConditionMode.NotEqual, 4f, "Count");
                        break;
                    case 3: // A Trigger is not a Bool contradictory pair.
                        transition.AddCondition(AnimatorConditionMode.If, 0f, "Go");
                        break;
                }
            }
        }
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        return controller;
    }

    public static void Run()
    {
        if (!Application.dataPath.StartsWith("/data/var/marketplace-account-setup/unity-producer-current/receipt-CALTASK_de5f22043868fec5a9ff/native/", StringComparison.Ordinal)) throw new InvalidOperationException("Exact private receipt scope");
        string dir = Environment.GetEnvironmentVariable("HPR_ANIM_QA_OUT");
        Check(Application.isBatchMode && !string.IsNullOrWhiteSpace(dir) &&
              dir.StartsWith("/data/var/marketplace-account-setup/", StringComparison.Ordinal) &&
              !Directory.Exists(dir) && !File.Exists(dir), "Fresh private QA output required");
        Check(AssetDatabase.LoadAssetAtPath<AnimatorController>(BrokenPath) == null &&
              AssetDatabase.LoadAssetAtPath<AnimatorController>(GoodPath) == null &&
              AssetDatabase.LoadAssetAtPath<AnimatorController>(LogicBrokenPath) == null &&
              AssetDatabase.LoadAssetAtPath<AnimatorController>(LogicGoodPath) == null,
              "Test fixtures must not already exist");
        Directory.CreateDirectory(dir);
        var broken = MakeController(BrokenPath, true);
        var good = MakeController(GoodPath, false);
        var impossible = MakeConditionLogicController(LogicBrokenPath, true);
        var feasible = MakeConditionLogicController(LogicGoodPath, false);
        string firstHash = Hash(BrokenPath);
        string secondHash = Hash(GoodPath);
        string thirdHash = Hash(LogicBrokenPath);
        string fourthHash = Hash(LogicGoodPath);
        var bad = HprAnimatorContractAudit.ScanController(broken, BrokenPath);
        var clean = HprAnimatorContractAudit.ScanController(good, GoodPath);
        var contradicted = HprAnimatorContractAudit.ScanController(impossible, LogicBrokenPath);
        var validLogic = HprAnimatorContractAudit.ScanController(feasible, LogicGoodPath);
        Debug.Log("HPR_ANIM_QA_CONTRADICTED_TRANSITIONS " + contradicted.status + " " +
                  string.Join(",", contradicted.findings.Select(x => x.scope + "=" + x.rule)));
        Check(contradicted.status == "ISSUES_FOUND" && contradicted.definiteFindings == 6 &&
              contradicted.findings.Count == 6 && contradicted.transitionsChecked == 6 &&
              contradicted.findings.All(x => x.rule == "UNSATISFIABLE_TRANSITION_CONDITIONS" &&
                  x.severity == "ERROR" && x.scope.Contains("/Transition ")),
              "Missed contradictory Boolean, Float or Int condition set, or false-positive extra finding");
        Check(contradicted.findings.Count(x => x.parameter == "Flag") == 1 &&
              contradicted.findings.Count(x => x.parameter == "Speed") == 2 &&
              contradicted.findings.Count(x => x.parameter == "Count") == 3,
              "Condition contradictions lost parameter identity");
        Check(validLogic.status == "NO_ISSUES_IN_CHECKED_CONTRACTS" &&
              validLogic.definiteFindings == 0 && validLogic.transitionsChecked == 4,
              "Provably feasible Bool/Float/Int/Trigger transitions incorrectly marked impossible");
        Debug.Log("HPR_ANIM_QA_BAD_RESULT " + bad.status + " " +
                  string.Join(",", bad.findings.Select(x => x.rule + ":" + x.parameter)));
        Debug.Log("HPR_ANIM_QA_GOOD_RESULT " + clean.status + " count=" + clean.definiteFindings);
        Check(bad.findings.Any(x => x.rule == "MISSING_PARAMETER" && x.parameter == "DeletedParameter"),
              "Missed deliberately invalid transition condition");
        Check(bad.findings.Any(x => x.rule == "PARAMETER_TYPE_MISMATCH" && x.parameter == "Speed"),
              "Missed deliberately incompatible float-as-boolean condition");
        Check(bad.findings.Any(x => x.rule == "MISSING_PARAMETER" && x.parameter == "MissingSpeed"),
              "Missed deliberately stale state speed parameter");
        Check(bad.findings.Any(x => x.rule == "MISSING_PARAMETER" && x.parameter == "DeletedNested"),
              "Missed nested state-machine transition");
        Check(bad.findings.Any(x => x.rule == "MISSING_PARAMETER" && x.parameter == "MissingCycleOffset"),
              "Missed nested state cycle-offset parameter");
        Check(bad.findings.Any(x => x.rule == "MISSING_PARAMETER" && x.parameter == "DeletedAnyState"),
              "Missed root Any State transition");
        Check(bad.findings.Any(x => x.rule == "MISSING_PARAMETER" && x.parameter == "DeletedBlendSpeed"),
              "Missed broken Blend Tree parameter binding");
        Check(bad.findings.Any(x => x.rule == "STATE_PARAMETER_TYPE_MISMATCH" &&
            x.parameter == "Speed" && x.scope.EndsWith("/Mirror", StringComparison.Ordinal)),
            "Missed mirror state Float/Bool mismatch");
        Check(bad.findings.Any(x => x.rule == "STATE_PARAMETER_TYPE_MISMATCH" &&
            x.parameter == "Walking" && x.scope.EndsWith("/Time", StringComparison.Ordinal)),
            "Missed normalized time state Bool/Float mismatch");
        Check(clean.status == "NO_ISSUES_IN_CHECKED_CONTRACTS" && clean.definiteFindings == 0,
              "Valid controller produced false positives");
        var project = HprAnimatorContractAudit.ScanProject();
        Check(project.controllersChecked >= 4 && project.definiteFindings >= 9 &&
              project.status == "ISSUES_FOUND", "Real project search missed bad controller");
        Check(firstHash == Hash(BrokenPath) && secondHash == Hash(GoodPath) &&
              thirdHash == Hash(LogicBrokenPath) && fourthHash == Hash(LogicGoodPath),
              "Audit modified an Animator asset");
        string exportPath = Path.Combine(dir, "user-export.json");
        HprAnimatorContractAudit.SaveReportFresh(bad, exportPath);
        string exported = File.ReadAllText(exportPath);
        Check(exported.Contains("DeletedParameter"), "Explicit JSON report lost a finding");
        bool refusedOverwrite = false;
        try { HprAnimatorContractAudit.SaveReportFresh(clean, exportPath); }
        catch (IOException) { refusedOverwrite = true; }
        Check(refusedOverwrite && File.ReadAllText(exportPath) == exported,
              "JSON report export overwrote an existing report");
        File.WriteAllText(Path.Combine(dir, "broken.json"), JsonUtility.ToJson(bad, true));
        File.WriteAllText(Path.Combine(dir, "valid.json"), JsonUtility.ToJson(clean, true));
        File.WriteAllText(Path.Combine(dir, "contradictory.json"), JsonUtility.ToJson(contradicted, true));
        File.WriteAllText(Path.Combine(dir, "feasible.json"), JsonUtility.ToJson(validLogic, true));
        File.WriteAllText(Path.Combine(dir, "project.json"), JsonUtility.ToJson(project, true));
        File.WriteAllText(Path.Combine(dir, "receipt.txt"),
            "native_qa=PASS\nmissing_condition=PASS\ncondition_type_mismatch=PASS\n" +
            "missing_active_speed=PASS\nnested_transition=PASS\n" +
            "nested_cycle_offset=PASS\nany_state_transition=PASS\n" +
            "blend_tree_parameter=PASS\nstate_mirror_requires_bool=PASS\n" +
            "state_time_requires_float=PASS\nvalid_controller=PASS\nwhole_project=PASS\n" +
            "original_controller_bytes_unchanged=PASS\n" +
            "manual_export_creates_new_json_only=PASS\n" +
            "six_native_bool_float_int_contradictions=PASS\n" +
            "four_native_feasible_bool_float_int_trigger_controls=PASS\n" +
            "all_four_controller_bytes_unchanged=PASS\n");
        Debug.Log("HPR_ANIMATOR_CONTRACT_NATIVE_QA_PASS");
    }
}
#endif
