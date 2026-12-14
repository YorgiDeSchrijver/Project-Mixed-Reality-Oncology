using UnityEngine;

namespace Oncologie.Hospital
{
    /// <summary>
    /// Laat het hoofd van de dokter rustig de speler volgen (VR-hoofd of desktop-camera).
    /// Het dokter-model heeft geen skelet: hoofd en haar hangen onder een eigen nek-pivot, en enkel die draait.
    /// Begrensd zoals een echte nek; staat de speler achter hem, dan kijkt hij weer recht vooruit.
    /// </summary>
    public class DoctorHeadLook : MonoBehaviour
    {
        [Tooltip("Pivot in de nek waaronder hoofd en haar hangen.")]
        public Transform neck;
        [Tooltip("Hoogte van de ogen boven de nek-pivot (m), voor de juiste kijkhoek omhoog/omlaag.")]
        public float eyeHeight = 0.1f;
        public float maxYaw = 65f;
        public float maxPitchUp = 15f;
        public float maxPitchDown = 25f;
        [Tooltip("Hoe snel het hoofd meedraait (hoger = sneller).")]
        public float speed = 3f;

        private Quaternion _rest;
        private Camera _cam;

        private void Awake()
        {
            if (neck != null) _rest = neck.localRotation;
        }

        private void LateUpdate()
        {
            if (neck == null) return;
            if (_cam == null || !_cam.isActiveAndEnabled) _cam = Camera.main;

            Quaternion target = _rest;
            if (_cam != null && neck.parent != null)
            {
                // Richting naar de speler in de ruimte van het lichaam
                var eye = neck.position + neck.parent.up * eyeHeight;
                var dir = neck.parent.InverseTransformDirection(_cam.transform.position - eye);
                float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                if (Mathf.Abs(yaw) <= maxYaw + 40f)
                {
                    float pitch = -Mathf.Atan2(dir.y, new Vector2(dir.x, dir.z).magnitude) * Mathf.Rad2Deg;
                    yaw = Mathf.Clamp(yaw, -maxYaw, maxYaw);
                    pitch = Mathf.Clamp(pitch, -maxPitchUp, maxPitchDown);
                    target = Quaternion.Euler(pitch, yaw, 0f) * _rest;
                }
            }
            neck.localRotation = Quaternion.Slerp(neck.localRotation, target, 1f - Mathf.Exp(-speed * Time.deltaTime));
        }
    }
}
