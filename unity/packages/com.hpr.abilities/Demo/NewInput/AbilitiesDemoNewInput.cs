#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER && HPR_ABILITIES_HAS_INPUT_SYSTEM
using UnityEngine;
using UnityEngine.InputSystem;

namespace HPR
{
    // Optional demo-only bridge; no dependency or reflection in the gameplay runtime.
    internal static class AbilitiesDemoNewInput
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            AbilitiesDemoController.RegisterNewInputBackend(WasPressed);
        }

        private static bool WasPressed(KeyCode key)
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return false;
            switch (key)
            {
                case KeyCode.Alpha1: return keyboard.digit1Key.wasPressedThisFrame;
                case KeyCode.Alpha2: return keyboard.digit2Key.wasPressedThisFrame;
                case KeyCode.R: return keyboard.rKey.wasPressedThisFrame;
                default: return false;
            }
        }
    }
}
#endif
