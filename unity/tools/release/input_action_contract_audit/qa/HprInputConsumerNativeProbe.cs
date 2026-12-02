// Private native QA runtime component only. Never distribute.
#if UNITY_EDITOR
using System;
using UnityEngine;
using UnityEngine.InputSystem;
#pragma warning disable 0649,0169
public abstract class HprInputConsumerNativeProbeBase : MonoBehaviour
{
    [SerializeField] private InputActionReference inherited;
}
public sealed class HprInputConsumerNativeProbe : HprInputConsumerNativeProbeBase
{
    public InputActionReference assignedValid;
    public InputActionReference assignedBroken;
    public InputActionReference unassigned;
    [NonSerialized] public InputActionReference ignoredNonSerialized;
    public InputActionReference[] ignoredArray;
}
#endif
