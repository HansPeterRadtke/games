using UnityEngine;

namespace CrossPlatformGame {
    public sealed class GameCoreAdapter : MonoBehaviour {
        [SerializeField] private Transform playerTransform;
        private void LateUpdate() {
            // Engine-specific presentation only. Authoritative state belongs to the portable core.
            // The production adapter will marshal StateDelta/GameEvent data into Unity transforms.
        }
    }
}
