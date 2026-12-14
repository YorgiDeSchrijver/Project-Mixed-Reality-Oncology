using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace Oncologie.IRL
{
    /// <summary>
    /// Eenvoudig, vergevingsgezind vastpakken in VR, gemaakt voor spelers die weinig ervaring hebben met VR.
    ///  - Breng je hand dicht bij een voorwerp: het springt vanzelf in je hand.
    ///  - Of druk op eender welke knop terwijl je hand in de buurt is of naar het voorwerp wijst.
    ///  - Het voorwerp blijft plakken: knoppen loslaten laat het niet vallen. Het spel neemt het terug
    ///    wanneer de taak klaar is (kaarsjes aan, envelop afgegeven).
    ///  - Trigger terwijl je iets vasthoudt = gebruiken (bv. brief lezen).
    /// Leest de controllers rechtstreeks via UnityEngine.XR, dus het werkt met elke XR Origin.
    /// Wordt automatisch aangemaakt door <see cref="InteractableItem"/>.
    /// </summary>
    [DefaultExecutionOrder(-50)] // voorwerpen staan al in de hand vóór hun eigen Update (bv. aansteker → kaarsjes)
    public class VRStickyGrab : MonoBehaviour
    {
        [Tooltip("Zo dicht (m) moet je hand bij het voorwerp komen om het vanzelf vast te pakken.")]
        public float autoGrabRadius = 0.15f;
        [Tooltip("Binnen deze afstand (m) pakt eender welke knop het voorwerp.")]
        public float buttonGrabRadius = 0.45f;
        [Tooltip("Wijzen + knop: maximale afstand (m) en hoek (graden).")]
        public float pointGrabDistance = 3f;
        public float pointGrabAngle = 14f;
        [Tooltip("Hoe lang het voorwerp naar je hand zweeft (s).")]
        public float flyTime = 0.25f;

        private static VRStickyGrab _instance;
        internal static readonly List<InteractableItem> Items = new List<InteractableItem>();

        private class Hand
        {
            public XRNode node;
            public InputDevice device;
            public bool tracked;
            public Vector3 pos;
            public Quaternion rot;
            public bool anyButton, anyButtonPrev, trigger, triggerPrev;
            public InteractableItem held;
            public Vector3 flyFromPos; public Quaternion flyFromRot; public float flyT;

            public bool AnyPressed => anyButton && !anyButtonPrev;
            public bool TriggerPressed => trigger && !triggerPrev;
        }

        private readonly Hand[] _hands =
        {
            new Hand { node = XRNode.LeftHand },
            new Hand { node = XRNode.RightHand },
        };
        private Transform _trackingSpace;

        public static void Ensure()
        {
            if (_instance != null) return;
            var go = new GameObject("[VRStickyGrab]");
            _instance = go.AddComponent<VRStickyGrab>();
        }

        private void OnEnable() => Application.onBeforeRender += OnBeforeRender;
        private void OnDisable() => Application.onBeforeRender -= OnBeforeRender;
        private void OnDestroy() { if (_instance == this) _instance = null; }

        private void Update()
        {
            if (!PlayerRigSelector.IsVR) { DropAll(); return; }
            ResolveTrackingSpace();

            foreach (var h in _hands)
            {
                ReadHand(h);
                if (h.held != null && (!h.held.IsHeld || !h.held.isActiveAndEnabled))
                    h.held = null; // het spel heeft het voorwerp teruggenomen (afgegeven, taak klaar, ...)

                if (h.held == null)
                {
                    if (h.tracked) TryGrab(h);
                }
                else if (h.TriggerPressed && h.flyT >= 1f)
                {
                    h.held.Activate();
                }

                if (h.held != null) Follow(h, Time.deltaTime);
            }
        }

        private void OnBeforeRender()
        {
            // Laatste controllerpositie vlak voor het tekenen: het voorwerp hangt zonder vertraging aan je hand.
            if (!PlayerRigSelector.IsVR) return;
            foreach (var h in _hands)
            {
                if (h.held == null || !h.held.IsHeld) continue;
                ReadPose(h);
                Follow(h, 0f);
            }
        }

        private void TryGrab(Hand h)
        {
            InteractableItem best = null;
            float bestScore = float.MaxValue;
            bool pressed = h.AnyPressed;
            Vector3 fwd = h.rot * Vector3.forward;

            foreach (var item in Items)
            {
                if (item == null || !item.isActiveAndEnabled || !item.Interactable || item.IsHeld) continue;
                if (HeldByOtherHand(item)) continue;

                float dist = DistanceTo(item, h.pos);
                float score;
                if (dist <= autoGrabRadius) score = dist;                       // dichtbij: altijd
                else if (pressed && dist <= buttonGrabRadius) score = 1f + dist; // knop in de buurt
                else if (pressed && dist <= pointGrabDistance)                   // knop + wijzen
                {
                    Vector3 to = item.transform.position - h.pos;
                    float angle = Vector3.Angle(fwd, to);
                    if (angle > pointGrabAngle) continue;
                    score = 10f + angle;
                }
                else continue;

                if (score < bestScore) { bestScore = score; best = item; }
            }

            if (best == null) return;
            h.held = best;
            h.flyFromPos = best.transform.position;
            h.flyFromRot = best.transform.rotation;
            h.flyT = 0f;
            h.anyButtonPrev = h.anyButton; h.triggerPrev = h.trigger; // deze druk telt niet ook als "gebruiken"
            best.Grab();
            if (!best.IsHeld) { h.held = null; return; }
            if (best.Body != null)
            {
                best.Body.interpolation = RigidbodyInterpolation.None;
                best.Body.isKinematic = true;
                best.Body.useGravity = false;
            }
            Buzz(h, 0.45f, 0.08f);
        }

        private void Follow(Hand h, float dt)
        {
            var item = h.held;
            Quaternion targetRot = h.rot * Quaternion.Euler(item.vrHoldEuler);
            Vector3 targetPos = h.pos + h.rot * item.vrHoldOffset;

            if (h.flyT < 1f)
            {
                h.flyT = flyTime <= 0f ? 1f : Mathf.Min(1f, h.flyT + dt / flyTime);
                float k = Mathf.SmoothStep(0f, 1f, h.flyT);
                targetPos = Vector3.Lerp(h.flyFromPos, targetPos, k);
                targetRot = Quaternion.Slerp(h.flyFromRot, targetRot, k);
            }
            item.transform.SetPositionAndRotation(targetPos, targetRot);
        }

        private bool HeldByOtherHand(InteractableItem item)
        {
            foreach (var o in _hands) if (o.held == item) return true;
            return false;
        }

        private static float DistanceTo(InteractableItem item, Vector3 p)
        {
            float best = Vector3.Distance(item.transform.position, p);
            foreach (var c in item.GetComponentsInChildren<Collider>())
            {
                if (!c.enabled || c.isTrigger) continue;
                best = Mathf.Min(best, Vector3.Distance(c.ClosestPoint(p), p));
            }
            return best;
        }

        private void DropAll()
        {
            foreach (var h in _hands) h.held = null;
        }

        // ---------- Input ----------

        private void ResolveTrackingSpace()
        {
            if (_trackingSpace != null && _trackingSpace.gameObject.activeInHierarchy) return;
            _trackingSpace = null;
            var rig = PlayerRigSelector.ActiveRig;
            if (rig == null) return;
            var origin = rig.GetComponentInChildren<Unity.XR.CoreUtils.XROrigin>(true);
            if (origin != null && origin.CameraFloorOffsetObject != null) _trackingSpace = origin.CameraFloorOffsetObject.transform;
            else if (origin != null && origin.Camera != null) _trackingSpace = origin.Camera.transform.parent;
        }

        private void ReadHand(Hand h)
        {
            ReadPose(h);
            h.anyButtonPrev = h.anyButton;
            h.triggerPrev = h.trigger;
            h.anyButton = h.trigger = false;
            if (!h.device.isValid) return;

            h.device.TryGetFeatureValue(CommonUsages.triggerButton, out bool trig);
            h.device.TryGetFeatureValue(CommonUsages.trigger, out float trigAxis);
            h.device.TryGetFeatureValue(CommonUsages.gripButton, out bool grip);
            h.device.TryGetFeatureValue(CommonUsages.grip, out float gripAxis);
            h.device.TryGetFeatureValue(CommonUsages.primaryButton, out bool a);
            h.device.TryGetFeatureValue(CommonUsages.secondaryButton, out bool b);
            h.device.TryGetFeatureValue(CommonUsages.primary2DAxisClick, out bool stick);
            h.device.TryGetFeatureValue(CommonUsages.menuButton, out bool menu);

            h.trigger = trig || trigAxis > 0.6f;
            h.anyButton = h.trigger || grip || gripAxis > 0.6f || a || b || stick || menu;
        }

        private void ReadPose(Hand h)
        {
            if (!h.device.isValid) h.device = InputDevices.GetDeviceAtXRNode(h.node);
            h.tracked = false;
            if (!h.device.isValid || _trackingSpace == null) return;
            if (!h.device.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 lp)) return;
            h.device.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion lr);
            if (h.device.TryGetFeatureValue(CommonUsages.isTracked, out bool isTracked) && !isTracked) return;
            h.pos = _trackingSpace.TransformPoint(lp);
            h.rot = _trackingSpace.rotation * lr;
            h.tracked = true;
        }

        private static void Buzz(Hand h, float amp, float dur)
        {
            if (h.device.isValid && h.device.TryGetHapticCapabilities(out var caps) && caps.supportsImpulse)
                h.device.SendHapticImpulse(0, amp, dur);
        }
    }
}
