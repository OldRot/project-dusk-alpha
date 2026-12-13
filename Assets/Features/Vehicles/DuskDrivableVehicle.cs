using DuskFeatures.Player;
using UnityEngine;

namespace DuskFeatures.Vehicles
{
    /// <summary>Lightweight local drivable vehicle used by the authored spawn city.</summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class DuskDrivableVehicle : MonoBehaviour
    {
        public float interactionRange = 4f;
        public float driveSpeed = 11f;
        public float reverseSpeed = 5f;
        public float steeringDegrees = 48f;
        public Transform seat;
        public Transform exitPoint;
        public bool drivable = true;

        private Rigidbody body;
        private Transform driver;
        private DuskFeatures.Player.DuskNextPlayerController controller;
        private CharacterController characterController;
        private Vector3 spawnPosition;
        private Quaternion spawnRotation;

        public bool HasDriver => driver != null;
        public bool CanDrive => drivable && body != null;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.mass = 1250f;
            body.centerOfMass = new Vector3(0f, -.55f, 0f);
            body.angularDamping = 5f;
            body.linearDamping = .35f;
            spawnPosition = transform.position;
            spawnRotation = transform.rotation;
        }

        public bool TryEnter(Transform candidate)
        {
            if (!CanDrive || driver != null || candidate == null) return false;
            if (Vector3.Distance(candidate.position, transform.position) > interactionRange) return false;
            driver = candidate;
            controller = driver.GetComponent<DuskFeatures.Player.DuskNextPlayerController>();
            characterController = driver.GetComponent<CharacterController>();
            if (characterController != null) characterController.enabled = false;
            if (controller != null) controller.enabled = false;
            driver.SetParent(seat != null ? seat : transform, false);
            driver.localPosition = Vector3.zero;
            driver.localRotation = Quaternion.identity;
            body.isKinematic = false;
            return true;
        }

        public void Exit()
        {
            if (driver == null) return;
            Transform exiting = driver;
            if (characterController != null) characterController.enabled = true;
            if (controller != null) controller.enabled = true;
            exiting.SetParent(null, true);
            exiting.position = exitPoint != null ? exitPoint.position : transform.position + transform.right * 2.5f + Vector3.up * .8f;
            exiting.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            driver = null;
            controller = null;
            characterController = null;
        }

        public void ResetVehicle()
        {
            transform.SetPositionAndRotation(spawnPosition, spawnRotation);
            if (body != null) body.linearVelocity = Vector3.zero;
            if (body != null) body.angularVelocity = Vector3.zero;
        }

        private void Update()
        {
            if (driver == null) return;
            if (Input.GetKeyDown(KeyCode.E)) { Exit(); return; }
        }

        private void FixedUpdate()
        {
            if (driver == null || !CanDrive) return;
            float throttle = Input.GetAxisRaw("Vertical");
            float steer = Input.GetAxisRaw("Horizontal");
            DuskFeatures.Player.DuskNextCameraController camera = driver.GetComponentInChildren<DuskFeatures.Player.DuskNextCameraController>();
            if (camera != null)
            {
                Quaternion target = Quaternion.Euler(0f, camera.ViewYaw, 0f);
                transform.rotation = Quaternion.Slerp(transform.rotation, target, .12f);
            }
            float speed = throttle >= 0f ? driveSpeed : reverseSpeed;
            Vector3 forward = transform.forward;
            if (body.linearVelocity.sqrMagnitude > speed * speed) forward = Vector3.zero;
            body.AddForce(forward * (throttle * speed * 2.4f), ForceMode.Acceleration);
            float turn = steer * steeringDegrees * Mathf.Clamp01(body.linearVelocity.magnitude / 5f) * Time.fixedDeltaTime;
            body.MoveRotation(transform.rotation * Quaternion.Euler(0f, turn, 0f));
        }
    }
}


