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

        [Header("VR-lengte")]
        [Tooltip("Streefooghoogte (m) bij Device-tracking of zittend spelen (gelijk aan desktop 1.62 m).")]
        public float targetEyeHeight = 1.62f;
        [Tooltip("Onder deze gemeten ooghoogte (bv. zittend aan een bureau) tillen we Camera Offset eenmalig op naar targetEyeHeight.")]
        public float minStandingEyeHeight = 1.42f;
        [Tooltip("Boven deze gemeten ooghoogte (bv. fout gekalibreerde vloer) brengen we de speler terug naar normale lengte.")]
        public float maxStandingEyeHeight = 1.98f;

        public static bool IsVR { get; private set; }
        public static GameObject ActiveRig { get; private set; }

        private Coroutine _heightRoutine;

        private static readonly string[] LocomotionTypes = { "MoveProvider", "TurnProvider", "Teleportation", "Climb" };

        private static bool IsGrabMove(string typeName) => typeName.Contains("GrabMove");

        private static void DisableGrabMove(GameObject rig)
        {
            if (rig == null) return;
            foreach (var mb in rig.GetComponentsInChildren<MonoBehaviour>(true))
                if (mb != null && IsGrabMove(mb.GetType().Name)) mb.enabled = false;
        }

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
                // GrabMoveProvider (uit de XRI Starter Assets) trekt de hele speler weg zodra je grip indrukt
                // zonder XRI-selectie (bv. bij VRStickyGrab). Altijd uitzetten: lopen gebeurt via joystick/room-scale/teleport.
                DisableGrabMove(xrRig);
                ConfigureVRHeight(xrRig);
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        private void ConfigureVRHeight(GameObject rig)
        {
            if (rig == null) return;
            var origin = rig.GetComponentInChildren<Unity.XR.CoreUtils.XROrigin>(true);
            if (origin == null) return;

            if (origin.CameraFloorOffsetObject != null)
                origin.CameraFloorOffsetObject.transform.localScale = Vector3.one;
            origin.CameraYOffset = targetEyeHeight;
            origin.RequestedTrackingOriginMode = Unity.XR.CoreUtils.XROrigin.TrackingOriginMode.Floor;

            if (_heightRoutine != null) StopCoroutine(_heightRoutine);
            _heightRoutine = StartCoroutine(CalibrateVRHeight(origin));
        }

        /// <summary>
        /// Wacht kort tot XROrigin en de headset-pose gestabiliseerd zijn, en corrigeert eenmalig als de speler
        /// veel te laag (zittend / Device-fallback) of veel te hoog (verkeerd gekalibreerde vloer) staat.
        /// Een staande speler binnen [minStandingEyeHeight..maxStandingEyeHeight] houdt exact zijn echte 1:1 lengte.
        /// </summary>
        private IEnumerator CalibrateVRHeight(Unity.XR.CoreUtils.XROrigin origin)
        {
            // Eerst XROrigin.Start() en de eerste paar tracking-frames laten draaien
            yield return new WaitForSecondsRealtime(0.45f);
            if (origin == null || origin.Camera == null || origin.CameraFloorOffsetObject == null) yield break;

            // Wacht nog even als de HMD-pose nog exact op 0 staat (bij opstart via Link)
            float waited = 0f;
            while (waited < 1.5f && origin.Camera.transform.localPosition.sqrMagnitude < 1e-6f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            if (origin == null || origin.Camera == null || origin.CameraFloorOffsetObject == null) yield break;

            ApplyHeightBounds(origin);

            // Als de tracking-modus kort daarna nog wisselt (bv. Device → Floor via Quest Link), nog één keer hercontroleren
            var modeBefore = origin.CurrentTrackingOriginMode;
            float watch = 0f;
            while (watch < 3f)
            {
                watch += Time.unscaledDeltaTime;
                if (origin == null || origin.Camera == null || origin.CameraFloorOffsetObject == null) yield break;
                if (origin.CurrentTrackingOriginMode != modeBefore)
                {
                    modeBefore = origin.CurrentTrackingOriginMode;
                    yield return null; // laat XROrigin eerst zijn eigen offset zetten
                    ApplyHeightBounds(origin);
                    break;
                }
                yield return null;
            }
        }

        private void ApplyHeightBounds(Unity.XR.CoreUtils.XROrigin origin)
        {
            var offsetT = origin.CameraFloorOffsetObject.transform;
            offsetT.localScale = Vector3.one;
            float eyeY = origin.transform.InverseTransformPoint(origin.Camera.transform.position).y;
            float adjust = 0f;
            if (eyeY > 0.2f && eyeY < minStandingEyeHeight)
                adjust = Mathf.Clamp(targetEyeHeight - eyeY, 0f, 0.75f);
            else if (eyeY > maxStandingEyeHeight)
                adjust = Mathf.Clamp(1.75f - eyeY, -1.0f, 0f);

            if (Mathf.Abs(adjust) > 0.01f)
            {
                var lp = offsetT.localPosition;
                lp.y += adjust;
                offsetT.localPosition = lp;
            }
            Debug.Log($"[PlayerRigSelector] VR-ooghoogte: {eyeY:F2} m -> {eyeY + adjust:F2} m (mode={origin.CurrentTrackingOriginMode}, offsetY={offsetT.localPosition.y:F2} m)");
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
                if (mb == null) continue;
                string n = mb.GetType().Name;
                if (IsGrabMove(n)) { mb.enabled = false; continue; }
                foreach (var t in LocomotionTypes)
                    if (n.Contains(t)) { mb.enabled = !locked; break; }
            }
        }
    }
}
