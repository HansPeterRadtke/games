// PRIVATE QA ONLY, deliberately excluded from exported buyer .unitypackage.
// Tests true Edit -> Play -> Edit transitions with Unity Domain Reload OFF.
#if UNITY_EDITOR && UNITY_6000_6_OR_NEWER
using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using HPR.AnimationEventAudit;
public static class HprFastPlaymodeAcceptance
{
    private static string output;
    private static bool oldEnabled;
    private static EnterPlayModeOptions oldOptions;
    private static double started;
    private static int enteredPlay;
    private static int returnedEdit;
    private static bool finished;

    private static void Check(HprEventAuditReport report, string when)
    {
        if (report == null || report.status != "FAIL" ||
            report.prefabsInspected != 8 || report.animationEventsInspected != 10 ||
            report.failures != 3 || report.reviews != 5)
            throw new InvalidOperationException("Incorrect actual scan in " + when);
    }

    private static void Stop(int code, string reason)
    {
        if (finished) return;
        finished = true;
        EditorApplication.update -= Tick;
        EditorApplication.playModeStateChanged -= Changed;
        try
        {
            EditorSettings.enterPlayModeOptionsEnabled = oldEnabled;
            EditorSettings.enterPlayModeOptions = oldOptions;
            if (code == 0)
            {
                string report = "HPR_FAST_PLAYMODE_DOMAIN_RELOAD_DISABLED_PASS\n" +
                    "unity=" + Application.unityVersion + "\n" +
                    "entered_play=" + enteredPlay + "\nreturned_edit=" + returnedEdit + "\n" +
                    "read_only_event_scan_in_both_states=PASS\n" +
                    "original_enter_play_mode_settings_restored=PASS\n";
                using (var stream = new FileStream(output, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (var writer = new StreamWriter(stream)) writer.Write(report);
                Debug.Log("HPR_FAST_PLAYMODE_DOMAIN_RELOAD_DISABLED_PASS");
            }
            else Debug.LogError("HPR_FAST_PLAYMODE_QA_FAIL " + reason);
        }
        catch (Exception e)
        {
            Debug.LogError("HPR_FAST_PLAYMODE_QA_FAIL saving result " + e);
            code = 5;
        }
        EditorApplication.Exit(code);
    }

    private static void Tick()
    {
        if (!finished && EditorApplication.timeSinceStartup - started > 100)
            Stop(8, "Timed out waiting for true Editor Play Mode transitions");
    }

    private static void Changed(PlayModeStateChange state)
    {
        try
        {
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                enteredPlay++;
                if (!EditorApplication.isPlaying)
                    throw new InvalidOperationException("Unity did not actually enter Play Mode");
                if (!EditorSettings.enterPlayModeOptionsEnabled ||
                    (EditorSettings.enterPlayModeOptions & EnterPlayModeOptions.DisableDomainReload) == 0)
                    throw new InvalidOperationException("Domain Reload was not actually disabled");
                Check(HprEventReceiverScanner.Scan(), "true Play Mode");
                EditorApplication.ExitPlaymode();
            }
            if (state == PlayModeStateChange.EnteredEditMode && enteredPlay == 1)
            {
                returnedEdit++;
                Check(HprEventReceiverScanner.Scan(), "return to Edit Mode");
                Stop(0, "Completed");
            }
        }
        catch (Exception e) { Stop(7, e.ToString()); }
    }

    public static void Run()
    {
        if (finished || EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Fast Play Mode QA must start in Edit Mode");
        output = Environment.GetEnvironmentVariable("HPR_EVENT_AUDIT_PLAYMODE_RECEIPT");
        if (string.IsNullOrEmpty(output) || File.Exists(output))
            throw new InvalidOperationException("Create-only private test receipt required");
        oldEnabled = EditorSettings.enterPlayModeOptionsEnabled;
        oldOptions = EditorSettings.enterPlayModeOptions;
        started = EditorApplication.timeSinceStartup;
        Check(HprEventReceiverScanner.Scan(), "before Play Mode");
        EditorSettings.enterPlayModeOptionsEnabled = true;
        EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
        EditorApplication.playModeStateChanged += Changed;
        EditorApplication.update += Tick;
        Debug.Log("HPR_FAST_PLAYMODE_ENTER_REQUESTED");
        EditorApplication.EnterPlaymode();
    }
}
#endif
