using UnrealBuildTool;
using System.Collections.Generic;
public class WorkshopGameTarget : TargetRules
{
    public WorkshopGameTarget(TargetInfo Target) : base(Target)
    {
        Type = TargetType.Game;
        DefaultBuildSettings = BuildSettingsVersion.V5;
        ExtraModuleNames.Add("WorkshopGame");
    }
}
