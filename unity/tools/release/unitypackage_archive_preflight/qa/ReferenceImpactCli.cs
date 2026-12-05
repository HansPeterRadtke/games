// Private offline producer diagnostic, not a marketed buyer binary.
// Compiles the exact engine-independent vendor core; no Unity API doubles.
using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using HPR.ArchivePreflight;
internal static class ReferenceImpactCli
{
    static int Main(string[] args)
    {
        if (args.Length == 1 && args[0] == "--help")
        {
            Console.WriteLine("Usage: dotnet HprArchiveReferenceReview.dll OLD.unitypackage PROPOSED.unitypackage PROJECT_ROOT NEW_REPORT.json Assets/Selected.prefab [Assets/More.unity ...]");
            Console.WriteLine("       dotnet HprArchiveReferenceReview.dll --dependencies PROPOSED.unitypackage PROJECT_ROOT NEW_REPORT.json [BASELINE.unitypackage]");
            Console.WriteLine("Use absolute archive, project and new out-of-project report paths. Saved Unity text only; no import, no writes to project. Exit: 0 no affected candidates in checked text; 1 affected; 2 incomplete/refused.");
            return 0;
        }
        if (args.Length >= 1 && args[0] == "--dependencies")
        {
            if ((args.Length != 4 && args.Length != 5) || !args.Skip(1).All(Path.IsPathRooted))
            { Console.Error.WriteLine("Invalid dependency review arguments. See --help."); return 2; }
            try
            {
                var proposed = HprUnitypackageArchiveReader.Inspect(args[1], null, true);
                var baseline = args.Length == 5 ? HprUnitypackageArchiveReader.Inspect(args[4]) : null;
                var report = HprArchiveSerializedDependencies.Analyze(proposed, baseline);
                HprArchiveSavedReferenceImpact.ExportNew(JsonSerializer.Serialize(report,
                    new JsonSerializerOptions { IncludeFields = true, WriteIndented = true }), args[3], args[2]);
                Console.WriteLine(report.status + " | scanned=" + report.scannedPayloads +
                    " included=" + report.includedCandidates + " builtin=" + report.builtinCandidates +
                    " external=" + report.externalCandidates + " baseline-only=" + report.baselineOnlyCandidates);
                return report.incomplete ? 2 : report.externalCandidates != 0 ? 1 : 0;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException)
            { Console.Error.WriteLine("Review refused: " + e.GetType().Name); return 2; }
        }
        if (args.Length < 5 || args.Length > 132 || !args.Take(4).All(Path.IsPathRooted))
        {
            Console.Error.WriteLine("Invalid selection. See --help.");
            return 2;
        }
        try
        {
            if (File.Exists(args[3]) || Directory.Exists(args[3]))
                throw new IOException("Report destination already exists.");
            var old = HprUnitypackageArchiveReader.Inspect(args[0]);
            var proposed = old.status == "READABLE_STRICT_ARCHIVE" ? HprUnitypackageArchiveReader.Inspect(args[1]) : null;
            var report = HprArchiveSavedReferenceImpact.Analyze(old, proposed,args[2],args.Skip(4).ToArray());
            HprArchiveSavedReferenceImpact.ExportNew(JsonSerializer.Serialize(report,
                new JsonSerializerOptions { IncludeFields = true, WriteIndented = true }),args[3],args[2]);
            Console.WriteLine(report.status + " | selected=" + report.selectedFiles + " scanned=" + report.scannedFiles +
                " affected=" + report.affectedCandidates + " unclassified=" + report.unclassifiedMentions);
            return report.incomplete ? 2 : report.affectedCandidates != 0 ? 1 : 0;
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException)
        {
            Console.Error.WriteLine("Review refused: " + e.GetType().Name);
            return 2;
        }
    }
}
