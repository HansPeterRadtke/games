// PRIVATE QA: first-party report signatures for isolated combined-window API tests.
// These are NEVER shipped and are NOT native Unity source acceptance.
using System.Collections.Generic;
namespace HPR.InputReadiness
{
    public sealed class InputAuditFinding
    { public string severity,rule,asset,detail;public int line; }
    public sealed class InputAuditReport
    {
        public string inputHandling,inputSystemPackage,result;
        public int definiteRisks,uncertainRisks;
        public bool findingsTruncated,scriptScanTruncated;
        public List<InputAuditFinding> findings=new List<InputAuditFinding>();
    }
    public static class HprInputReadinessAudit
    {
        public static InputAuditReport Analyze(string project)=>new InputAuditReport {
            result="NO_OBVIOUS_RISK_DETECTED"};
        public static void Open(){}
    }
}
namespace HPR.AnimatorContract
{
    public sealed class AnimatorContractFinding
    {public string severity,rule,asset,scope,parameter,detail;}
    public sealed class AnimatorContractReport
    {
        public string status;
        public int definiteFindings,controllersChecked,statesChecked;
        public bool incomplete;
        public List<AnimatorContractFinding> findings=new List<AnimatorContractFinding>();
    }
    public static class HprAnimatorContractAudit
    {
        public static AnimatorContractReport ScanProject()=>new AnimatorContractReport {
            status="NO_ISSUES_IN_CHECKED_CONTRACTS"};
        public static void Open(){}
    }
}
namespace HPR.RenderReadiness
{
    public sealed class HprRenderingFinding
    {public string severity,code,assetPath,host,shader,explanation;}
    public sealed class HprRenderReadinessReport
    {
        public string status,pipeline,folder;
        public int definiteFailures,reviews,unverified,materialSubassetsInspected;
        public List<HprRenderingFinding> findings=new List<HprRenderingFinding>();
    }
    public static class HprRenderReadinessScanner
    {
        public static HprRenderReadinessReport Scan(string scope)=>new HprRenderReadinessReport {
            status="CLEAR_WITH_LIMITS",pipeline="BUILT_IN"};
    }
    public static class HprRenderReadinessWindow {public static void Open(){} }
}
