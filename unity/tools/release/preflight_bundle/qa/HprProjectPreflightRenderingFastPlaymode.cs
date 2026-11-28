// PRIVATE only; actual Edit -> Play -> Edit under Domain Reload disabled.
// NEVER ship this native QA source in a buyer package.
#if UNITY_EDITOR && UNITY_6000_6_OR_NEWER
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using HPR.ProjectPreflight;
public static class HprProjectPreflightRenderingFastPlaymode
{
    private static string receipt;
    private static bool previousEnabled;
    private static EnterPlayModeOptions previousOptions;
    private static double started;
    private static int entered, returned;
    private static bool finished;
    private static string[] savedPaths;
    private static string[] originalHashes;
    private static string originalManifest;

    private static string Hash(string path)
    {
        using (var stream=File.OpenRead(path))
        using (var sha=SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
    }

    private static void Require(bool ok, string message)
    { if (!ok) throw new InvalidOperationException("HPR_GATE_PLAY_QA: " + message); }

    private static void Check(string state)
    {
        var report=HprProjectPreflightWindow.ScanBoth("Assets/HPRPrivateRenderQA");
        Require(report.status=="ISSUES_FOUND" &&
            report.input!=null && report.input.scriptsRead >= 1 &&
            report.animator!=null && report.rendering!=null &&
            report.animator.findings.Count(x=>x.rule=="UNSATISFIABLE_TRANSITION_CONDITIONS")==6 &&
            report.rendering.definiteFailures==1 && report.rendering.reviews==1 &&
            report.rendering.unverified==0 &&
            report.rendering.findings.Exists(x=>x.code=="BROKEN_SHADER_REFERENCE") &&
            report.rendering.findings.Exists(x=>x.code=="EMPTY_RENDERER_MATERIAL_SLOT"),
            "Unexpected actual combined Input/Animator/saved Shader results in " + state);
    }

    private static void Finish(int code, string error)
    {
        if (finished) return;
        finished=true;
        EditorApplication.playModeStateChanged-=Changed;
        EditorApplication.update-=Tick;
        try
        {
            EditorSettings.enterPlayModeOptionsEnabled=previousEnabled;
            EditorSettings.enterPlayModeOptions=previousOptions;
            if (code==0)
            {
                Require(entered==1 && returned==1,"Real Edit Play Edit transitions not observed");
                Require(originalManifest==Hash("Packages/manifest.json") &&
                    originalHashes.SequenceEqual(savedPaths.Select(Hash)),
                    "Native Play Mode test changed real saved controller, clip or prefab files");
                using(var f=new FileStream(receipt,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                using(var writer=new StreamWriter(f))
                {
                    writer.WriteLine("HPR_PROJECT_PREFLIGHT_RENDER_DOMAIN_RELOAD_DISABLED_PASS");
                    writer.WriteLine("unity="+Application.unityVersion);
                    writer.WriteLine("entered_play="+entered);
                    writer.WriteLine("returned_edit="+returned);
                    writer.WriteLine("actual_three_module_rendering_input_animator_scan_in_both_states=PASS");
                    writer.WriteLine("original_7_saved_rendering_animator_assets_and_manifest_unchanged=PASS");
                    writer.WriteLine("original_Play_Mode_options_restored=PASS");
                }
                Debug.Log("HPR_PROJECT_PREFLIGHT_RENDER_DOMAIN_RELOAD_DISABLED_PASS");
            }
            else Debug.LogError("HPR_PROJECT_PREFLIGHT_RENDER_FAST_PLAY_QA_FAIL "+error);
        }
        catch(Exception e)
        {
            Debug.LogError("HPR_PROJECT_PREFLIGHT_RENDER_FAST_PLAY_QA_FAIL "+e);
            code=7;
        }
        EditorApplication.Exit(code);
    }

    private static void Tick()
    {
        if (!finished && EditorApplication.timeSinceStartup-started>120)
            Finish(8,"Timed out on actual Unity Play Mode transition");
    }

    private static void Changed(PlayModeStateChange state)
    {
        try
        {
            if (state==PlayModeStateChange.EnteredPlayMode)
            {
                entered++;
                Require(EditorApplication.isPlaying,"EnteredPlayMode did not actually run");
                Require(EditorSettings.enterPlayModeOptionsEnabled &&
                    (EditorSettings.enterPlayModeOptions & EnterPlayModeOptions.DisableDomainReload)!=0,
                    "Domain Reload not actually disabled");
                Check("Play Mode");
                EditorApplication.ExitPlaymode();
            }
            if (state==PlayModeStateChange.EnteredEditMode && entered==1)
            {
                returned++;
                Check("returned Edit Mode");
                Finish(0,"Success");
            }
        }
        catch(Exception e){Finish(6,e.ToString());}
    }

    public static void Run()
    {
        Require(!finished && !EditorApplication.isPlayingOrWillChangePlaymode,
            "Start this private QA in genuine Editor Edit Mode");
        receipt=Environment.GetEnvironmentVariable("HPR_PROJECT_PREFLIGHT_RENDER_FAST_PLAY_RECEIPT");
        Require(!string.IsNullOrEmpty(receipt) && Path.IsPathRooted(receipt) &&
            !File.Exists(receipt),"Fresh outside-project receipt required");
        previousEnabled=EditorSettings.enterPlayModeOptionsEnabled;
        previousOptions=EditorSettings.enterPlayModeOptions;
        savedPaths=new[]{"Assets/HPRPrivateRenderQA/TemporaryShader.mat",
                "Assets/HPRPrivateRenderQA/StandardGood.mat",
                "Assets/HPRPrivateRenderQA/MissingSlot.prefab",
                "Assets/HprAnimatorQaBroken.controller", "Assets/HprAnimatorQaGood.controller",
                "Assets/HprAnimatorQaImpossible.controller", "Assets/HprAnimatorQaFeasible.controller"}
            .OrderBy(x=>x,StringComparer.Ordinal).ToArray();
        Require(savedPaths.Length==7 && savedPaths.All(File.Exists),
            "Seven actual saved material/prefab/controller private fixture assets required");
        originalHashes=savedPaths.Select(Hash).ToArray();
        originalManifest=Hash("Packages/manifest.json");
        started=EditorApplication.timeSinceStartup;
        Check("initial Edit Mode");
        EditorSettings.enterPlayModeOptionsEnabled=true;
        EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
        EditorApplication.playModeStateChanged+=Changed;
        EditorApplication.update+=Tick;
        Debug.Log("HPR_PROJECT_PREFLIGHT_RENDER_FAST_PLAY_ENTER_REQUESTED");
        EditorApplication.EnterPlaymode();
    }
}
#endif
