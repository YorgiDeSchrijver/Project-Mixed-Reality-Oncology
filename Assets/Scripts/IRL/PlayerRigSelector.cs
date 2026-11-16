using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR;

namespace Oncologie.IRL
{
    /// <summary>
    /// Kiest automatisch de speler: met een actieve headset de XR Origin, anders de desktop-testspeler
    /// (met realistische ooghoogte). Zo kan je testen zonder bril en werkt dezelfde scène in VR.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public class PlayerRigSelector : MonoBehaviour
    {
        public GameObject desktopPlayer;
        public GameObject xrRig;
        public Transform startPoint;
        [Tooltip("Forceer de desktop-testspeler, ook als er een headset aangesloten is.")]
        public bool forceDesktop;

        public static bool IsVR { get; private set; }
        public static GameObject ActiveRig { get; private set; }

        private static readonly string[] LocomotionTypes = { "MoveProvider", "TurnProvider", "Teleportation", "Climb" };

        private void Awake()
        {
            Apply(!forceDesktop && XRActive());
        }

        /// <summary>
        /// Is er echt een headset die beeld krijgt? (een draaiend XR-display, niet de AR-simulatie)
        /// </summary>
        public static bool XRActive()
        {
            if (XRSettings.isDeviceActive) return true;
            var displays = new List<XRDisplaySubsystem>();
            SubsystemManager.GetSubsystems(displays);
            foreach (var d in displays) if (d.running) return true;
            return false;
        }

        private void Apply(bool vr)
        {
            IsVR = vr && xrRig != null;
            if (xrRig != null) xrRig.SetActive(IsVR);
            if (desktopPlayer != null) desktopPlayer.SetActive(!IsVR);
            ActiveRig = IsVR ? xrRig : desktopPlayer;

            if (startPoint != null && ActiveRig != null)
            {
                var tp = ActiveRig.GetComponent<SampleSceneTestPlayer>();
                if (tp != null) tp.Teleport(startPoint.position, startPoint.rotation);
                else ActiveRig.transform.SetPositionAndRotation(startPoint.position, startPoint.rotation);
            }

            if (ActiveRig != null)
                foreach (var cam in ActiveRig.GetComponentsInChildren<Camera>(true))
                {
                    var data = cam.GetUniversalAdditionalCameraData();
                    if (data != null) data.renderPostProcessing = true;
                }

            if (IsVR)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        private IEnumerator Start()
        {
            // Via Link start OpenXR soms net ná Awake: blijf even controleren en schakel alsnog over naar VR.
            float t = 0f;
            while (!IsVR && !forceDesktop && t < 6f)
            {
                if (XRActive())
                {
                    Debug.Log("[PlayerRigSelector] Headset gedetecteerd na opstart: overschakelen naar XR Origin.");
                    Apply(true);
                    break;
                }
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            if (!IsVR) yield break;

            // De XR Interaction Simulator (auto in de editor) zou de echte controllers overschrijven.
            for (int i = 0; i < 3; i++)
            {
                foreach (var tr in FindObjectsByType<Transform>(FindObjectsInactive.Include))
                    if (tr != null && tr.parent == null && (tr.name.Contains("XR Interaction Simulator") || tr.name.Contains("XR Device Simulator")))
                    {
                        Debug.Log("[PlayerRigSelector] Headset actief: simulator uitgeschakeld (" + tr.name + ")");
                        Destroy(tr.gameObject);
                    }
                yield return null;
            }
        }

        /// <summary>Zet bewegen (lopen/draaien/teleporteren) aan of uit, bv. tijdens de transitie.</summary>
        public static void SetMovementLocked(bool locked)
        {
            if (ActiveRig == null) return;
            var tp = ActiveRig.GetComponent<SampleSceneTestPlayer>();
            if (tp != null) tp.disableMovement = locked;
            foreach (var mb in ActiveRig.GetComponentsInChildren<MonoBehaviour>(true))
            {
                string n = mb.GetType().Name;
                foreach (var t in LocomotionTypes)
                    if (n.Contains(t)) { mb.enabled = !locked; break; }
            }
        }
    }
}
