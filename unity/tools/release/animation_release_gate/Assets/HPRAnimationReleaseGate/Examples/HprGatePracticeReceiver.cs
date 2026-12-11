// Original HPR teaching component. Private evaluation; not a runtime test.
using UnityEngine;
namespace HPR.AnimationReleaseGate.Examples
{
    public sealed class HprGatePracticeReceiver : MonoBehaviour
    {
        public int PulseCount { get; private set; }
        public void OnPracticePulse() { PulseCount++; }
    }
}
