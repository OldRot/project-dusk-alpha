namespace DuskCore.Runtime
{
    /// <summary>
    /// Lightweight shared state for full-screen presentation overlays.
    /// Gameplay code uses this to pause movement and hotkeys without taking a
    /// dependency on the Presentation assembly.
    /// </summary>
    public static class DuskOverlayState
    {
        public static bool MapOpen { get; private set; }
        public static bool InventoryOpen { get; private set; }

        public static bool AnyGameplayOverlayOpen => MapOpen || InventoryOpen;

        public static void SetMapOpen(bool value) => MapOpen = value;
        public static void SetInventoryOpen(bool value) => InventoryOpen = value;

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset() => ResetState();

        private static void ResetState()
        {
            MapOpen = false;
            InventoryOpen = false;
        }
    }
}
