// PRIVATE native fixture host: filename must match the Unity ScriptableObject class.
using UnityEngine;
public sealed class HprPrivateRiskAssetHost : ScriptableObject
{
    [SerializeReference] public object payload;
}
