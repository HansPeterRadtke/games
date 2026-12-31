using System.IO;
using UnrealBuildTool;

public class GameCoreBridge : ModuleRules
{
    public GameCoreBridge(ReadOnlyTargetRules Target) : base(Target)
    {
        PCHUsage = PCHUsageMode.UseExplicitOrSharedPCHs;
        CppStandard = CppStandardVersion.Cpp17;
        PublicDependencyModuleNames.AddRange(new[] { "Core", "CoreUObject", "Engine" });
        // Prefer the canonical source checkout; a staged plugin carries an
        // exact source copy under ThirdParty/GameCore for independent builds.
        var corePath = Path.GetFullPath(Path.Combine(ModuleDirectory, "../../../../../core"));
        if (!File.Exists(Path.Combine(corePath, "game_core.hpp")))
            corePath = Path.GetFullPath(Path.Combine(ModuleDirectory, "../../ThirdParty/GameCore"));
        if (!File.Exists(Path.Combine(corePath, "game_core.hpp")) ||
            !File.Exists(Path.Combine(corePath, "game_core.cpp")) ||
            !File.Exists(Path.Combine(corePath, "coordinate_conventions.hpp")))
            throw new BuildException("GameCoreBridge requires shared core sources. Stage the plugin with scripts/stage_unreal_plugin.py.");
        PublicIncludePaths.Add(corePath);
        PrivateIncludePaths.Add(corePath);
    }
}
