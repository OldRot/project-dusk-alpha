using Debug = UnityEngine.Debug;
using System.Reflection;
using DuskFeatures.Player;
using DuskFeatures.Combat;
using NUnit.Framework;
using UnityEngine;

namespace DuskEditor.Debug
{
    public sealed class DuskNextRuntimeTests
    {
        [Test]
        public void Camera_IsFirstPersonOnlyAndMovementUsesViewDirection()
        {
            var player = new GameObject("Runtime camera test");
            try
            {
                var camera = CreateCamera(player);
                Assert.That(camera.PerspectiveLabel, Is.EqualTo("1. ŞAHIS"));
                Assert.That(camera.transform.Find("Camera").localPosition, Is.EqualTo(new Vector3(0f, 1.65f, 0f)));

                camera.SetViewAngles(90f, 0f);
                Quaternion movementReference = Quaternion.Euler(0f, camera.ViewYaw, 0f);
                Assert.That((movementReference * Vector3.forward - Vector3.right).magnitude, Is.LessThan(.001f));
            }
            finally
            {
                Object.DestroyImmediate(player);
            }
        }

        [Test]
        public void Look_AppliesFrameIndependentSensitivityAndClampsPitch()
        {
            float degreesPerPixel = 2.4f * .1f;
            Assert.That(DuskLookMath.ApplyYawDelta(359f, 10f, degreesPerPixel), Is.EqualTo(1.4f).Within(.001f));
            Assert.That(DuskLookMath.ApplyPitchDelta(10f, 1000f, degreesPerPixel, -68f, 72f), Is.EqualTo(-68f));
            Assert.That(DuskLookMath.ApplyPitchDelta(10f, -1000f, degreesPerPixel, -68f, 72f), Is.EqualTo(72f));
        }

        [Test]
        public void ViewAngles_NormalizeYawClampPitchAndUpdateCameraImmediately()
        {
            var player = new GameObject("Runtime view-angle test");
            try
            {
                var camera = CreateCamera(player);
                camera.SetViewAngles(725f, 100f);
                Assert.That(camera.ViewYaw, Is.EqualTo(5f).Within(.001f));
                Assert.That(camera.ViewPitch, Is.EqualTo(72f).Within(.001f));
                camera.SetViewAngles(-5f, -100f);
                Assert.That(camera.ViewYaw, Is.EqualTo(355f).Within(.001f));
                Assert.That(camera.ViewPitch, Is.EqualTo(-68f).Within(.001f));
                Assert.That(camera.transform.Find("Camera").rotation.eulerAngles.x, Is.EqualTo(292f).Within(.01f));
            }
            finally
            {
                Object.DestroyImmediate(player);
            }
        }

        [Test]
        public void Flashlight_DefaultsOffTogglesAndFollowsCamera()
        {
            var player = new GameObject("Runtime flashlight test");
            try
            {
                DuskFeatures.Player.DuskNextCameraController camera = CreateCamera(player);
                DuskFlashlight flashlight = player.GetComponent<DuskFeatures.Player.DuskNextPlayerController>().Flashlight;
                Assert.That(flashlight, Is.Not.Null);
                Assert.That(flashlight.Beam, Is.Not.Null);
                Assert.That(flashlight.Beam.type, Is.EqualTo(LightType.Spot));
                Assert.That(flashlight.Beam.range, Is.GreaterThanOrEqualTo(30f));
                Assert.That(flashlight.IsOn, Is.False);
                Assert.That(flashlight.Beam.enabled, Is.False);

                flashlight.Toggle();
                Assert.That(flashlight.IsOn, Is.True);
                Assert.That(flashlight.Beam.enabled, Is.True);
                Renderer bodyRenderer = flashlight.Rig.Find("Flashlight Body").GetComponent<Renderer>();
                Assert.That(bodyRenderer.enabled, Is.True, "Perspective changes must not hide the flashlight model.");
                camera.SetViewAngles(125f, 18f);
                flashlight.AlignWithView();
                Assert.That(Quaternion.Angle(flashlight.Rig.rotation, player.transform.Find("Camera").rotation), Is.LessThan(.001f));

                camera.SetViewAngles(210f, -8f);
                flashlight.AlignWithView();
                Assert.That(Quaternion.Angle(flashlight.Rig.rotation, player.transform.Find("Camera").rotation), Is.LessThan(.001f));
                flashlight.Toggle();
                Assert.That(flashlight.IsOn, Is.False);
                Assert.That(flashlight.Beam.enabled, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(player);
            }
        }

        [Test]
        public void PlayerController_ConfiguresCollisionAndOwnsOfflineControl()
        {
            var player = new GameObject("Runtime controller test");
            try
            {
                var collision = player.AddComponent<CharacterController>();
                collision.height = 1.8f;
                CreateCamera(player);
                var controller = player.GetComponent<DuskFeatures.Player.DuskNextPlayerController>();
                Assert.That(controller.LocalControl, Is.True);
                Assert.That(collision.radius, Is.GreaterThanOrEqualTo(.25f));
                Assert.That(collision.center.y, Is.EqualTo(.9f).Within(.001f));
                Assert.That(collision.slopeLimit, Is.EqualTo(52f));
                Assert.That(collision.stepOffset, Is.EqualTo(.32f).Within(.001f));
                Assert.That(collision.skinWidth, Is.EqualTo(.03f).Within(.001f));
            }
            finally
            {
                Object.DestroyImmediate(player);
            }
        }

        private static DuskFeatures.Player.DuskNextCameraController CreateCamera(GameObject player)
        {
            if (player.GetComponent<CharacterController>() == null) player.AddComponent<CharacterController>();
            var controller = player.GetComponent<DuskFeatures.Player.DuskNextPlayerController>();
            if (controller == null) controller = player.AddComponent<DuskFeatures.Player.DuskNextPlayerController>();
            var camera = player.GetComponent<DuskFeatures.Player.DuskNextCameraController>();
            if (camera == null) camera = player.AddComponent<DuskFeatures.Player.DuskNextCameraController>();
            InvokeAwake(controller);
            InvokeAwake(camera);
            return camera;
        }

        private static void InvokeAwake(Component component)
        {
            component.GetType().GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)
                ?.Invoke(component, null);
        }
    }
}



