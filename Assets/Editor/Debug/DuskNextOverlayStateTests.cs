using DuskCore.Runtime;
using NUnit.Framework;

namespace DuskEditor.Debug
{
    public sealed class DuskNextOverlayStateTests
    {
        [TearDown]
        public void TearDown() => DuskOverlayState.Reset();

        [Test]
        public void MapAndInventoryState_AreIndependentAndPauseGameplayTogether()
        {
            Assert.That(DuskOverlayState.AnyGameplayOverlayOpen, Is.False);

            DuskOverlayState.SetMapOpen(true);
            Assert.That(DuskOverlayState.MapOpen, Is.True);
            Assert.That(DuskOverlayState.InventoryOpen, Is.False);
            Assert.That(DuskOverlayState.AnyGameplayOverlayOpen, Is.True);

            DuskOverlayState.SetMapOpen(false);
            DuskOverlayState.SetInventoryOpen(true);
            Assert.That(DuskOverlayState.MapOpen, Is.False);
            Assert.That(DuskOverlayState.InventoryOpen, Is.True);
            Assert.That(DuskOverlayState.AnyGameplayOverlayOpen, Is.True);

            DuskOverlayState.SetInventoryOpen(false);
            Assert.That(DuskOverlayState.AnyGameplayOverlayOpen, Is.False);
        }
    }
}
