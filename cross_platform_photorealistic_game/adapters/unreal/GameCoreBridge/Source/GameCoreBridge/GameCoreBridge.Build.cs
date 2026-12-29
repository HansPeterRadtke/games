using System.IO;
using UnrealBuildTool;

public class GameCoreBridge : ModuleRules
{
    public GameCoreBridge(ReadOnlyTargetRules Target) : base(Target)
    {
        PCHUsage = PCHUsageMode.UseExplicitOrSharedPCHs;
        CppStandard = CppStandardVersion.Cpp17;
        PublicDependencyModuleNames.AddRange(new[] { "Core", "CoreUObject", "Engine" });
        var corePath = Path.GetFullPath(Path.Combine(ModuleDirectory, "../../../../../core"));
        PublicIncludePaths.Add(corePath);
        PrivateIncludePaths.Add(corePath);
    }
}
