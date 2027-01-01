using UnrealBuildTool;
using System.Collections.Generic;
public class WorkshopGameEditorTarget : TargetRules
{
    public WorkshopGameEditorTarget(TargetInfo Target) : base(Target)
    {
        Type = TargetType.Editor;
        DefaultBuildSettings = BuildSettingsVersion.V5;
        ExtraModuleNames.Add("WorkshopGame");
    }
}
