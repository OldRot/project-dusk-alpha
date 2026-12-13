using UnityEngine;

namespace FPSWeaponPack
{
    /// <summary>Replace this adapter with the project's input system action map.</summary>
    public sealed class WeaponInputSource : MonoBehaviour
    {
        public KeyCode fireKey = KeyCode.Mouse0;
        public KeyCode aimKey = KeyCode.Mouse1;
        public KeyCode reloadKey = KeyCode.R;
        public KeyCode safetyKey = KeyCode.B;

        private void Update()
        {
            var driver = GetComponent<WeaponRigDriver>();
            if (driver == null) return;
            driver.SetTrigger(Input.GetKey(fireKey));
            driver.SetSafety(Input.GetKey(safetyKey));
            if (Input.GetMouseButtonDown(0)) driver.Fire();
            if (Input.GetKeyDown(aimKey)) driver.SetAim(2);
            if (Input.GetMouseButtonDown(1)) driver.SetAim(1);
            if (Input.GetKeyDown(reloadKey)) driver.Reload();
        }
    }
}
