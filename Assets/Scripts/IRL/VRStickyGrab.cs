using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace Oncologie.IRL
{
    /// <summary>
    /// Eenvoudig, vergevingsgezind vastpakken in VR, gemaakt voor spelers die weinig ervaring hebben met VR.
    ///  - Breng je hand dicht bij een voorwerp: het springt vanzelf in je hand.
    ///  - Of druk op grip/trigger/A/B terwijl je hand in de buurt is of naar het voorwerp wijst.
    ///  - Het voorwerp blijft plakken: knoppen loslaten laat het niet vallen. Het spel neemt het terug
    ///    wanneer de taak klaar is (kaarsjes aan, envelop afgegeven).
    ///  - Trigger terwijl je iets vasthoudt = gebruiken (bv. brief lezen).
    /// Volgt de werkelijke controller-transforms van de XR Origin (zodat het voorwerp exact aan de zichtbare
    /// hand hangt, zonder jitter t.o.v. locomotie of CharacterController).
    /// Wordt automatisch aangemaakt door <see cref="InteractableItem"/>.
    /// </summary>
    [DefaultExecutionOrder(20)] // ná locomotie en VRRoomScaleCollision zodat het voorwerp niet 1 frame achterloopt
    public class VRStickyGrab : MonoBehaviour
    {
        [Tooltip("Zo dicht (m) moet je hand bij het voorwerp komen om het vanzelf vast te pakken.")]
        public float autoGrabRadius = 0.14f;
        [Tooltip("Binnen deze afstand (m) pakt grip/trigger/A/B het voorwerp.")]
        public float buttonGrabRadius = 0.42f;
        [Tooltip("Wijzen + knop: maximale afstand (m) en hoek (graden).")]
        public float pointGrabDistance = 1.8f;
        public float pointGrabAngle = 14f;
        [Tooltip("Hoe lang het voorwerp naar je hand zweeft (s).")]
        public float flyTime = 0.22f;

        private static VRStickyGrab _instance;
        internal static readonly List<InteractableItem> Items = new List<InteractableItem>();

        private class Hand
        {
            public XRNode node;
            public string controllerName;
            public Transform controllerTransform;
            public InputDevice device;
            public bool tracked;
            public Vector3 pos;
            public Quaternion rot;
            public bool grabButton, grabButtonPrev, trigger, triggerPrev;
            public InteractableItem held;
            public Vector3 flyFromPos;
            public Quaternion flyFromRot;
            public float flyT;
            public float cooldown;

            public bool GrabPressed => grabButton && !grabButtonPrev;
            public bool TriggerPressed => trigger && !triggerPrev;
        }

        private readonly Hand[] _hands =
        {
            new Hand { node = XRNode.LeftHand, controllerName = "Left Controller" },
            new Hand { node = XRNode.RightHand, controllerName = "Right Controller" },
        };
        private Transform _trackingSpace;
        private GameObject _resolvedRig;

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
            ResolveRig();

            float dt = Time.deltaTime;
            foreach (var h in _hands)
            {
                if (h.cooldown > 0f) h.cooldown -= dt;
                ReadHand(h);
                if (h.held != null && (!h.held.IsHeld || !h.held.isActiveAndEnabled))
                {
                    h.held = null; // het spel heeft het voorwerp teruggenomen (afgegeven, taak klaar, ...)
                    h.cooldown = 0.4f;
                }

                if (h.held == null)
                {
                    if (h.tracked && h.cooldown <= 0f) TryGrab(h);
                }
                else if (h.TriggerPressed && h.flyT >= 1f)
                {
                    h.held.Activate();
                }

                if (h.held != null) Follow(h, dt);
            }
        }

        private void LateUpdate()
        {
            if (!PlayerRigSelector.IsVR) return;
            foreach (var h in _hands)
            {
                if (h.held == null || !h.held.IsHeld) continue;
                ReadPose(h);
                Follow(h, 0f);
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
            bool pressed = h.GrabPressed;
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
            h.grabButtonPrev = h.grabButton;
            h.triggerPrev = h.trigger; // deze druk telt niet ook als "gebruiken"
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
                if (dt > 0f) h.flyT = flyTime <= 0f ? 1f : Mathf.Min(1f, h.flyT + dt / flyTime);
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

        // ---------- Rig & Input ----------

        private void ResolveRig()
        {
            var rig = PlayerRigSelector.ActiveRig;
            if (rig == _resolvedRig && _resolvedRig != null && _resolvedRig.activeInHierarchy) return;
            _resolvedRig = rig;
            _trackingSpace = null;
            foreach (var h in _hands) h.controllerTransform = null;
            if (rig == null) return;

            var origin = rig.GetComponentInChildren<Unity.XR.CoreUtils.XROrigin>(true);
            if (origin != null && origin.CameraFloorOffsetObject != null) _trackingSpace = origin.CameraFloorOffsetObject.transform;
            else if (origin != null && origin.Camera != null) _trackingSpace = origin.Camera.transform.parent;

            // Zoek de echte controller-transforms (aangedreven door TrackedPoseDriver) zodat het voorwerp exact op de hand zit
            foreach (var t in rig.GetComponentsInChildren<Transform>(true))
            {
                foreach (var h in _hands)
                    if (h.controllerTransform == null && t.name == h.controllerName) h.controllerTransform = t;
            }
        }

        private void ReadHand(Hand h)
        {
            ReadPose(h);
            h.grabButtonPrev = h.grabButton;
            h.triggerPrev = h.trigger;
            h.grabButton = h.trigger = false;
            if (!h.device.isValid) return;

            h.device.TryGetFeatureValue(CommonUsages.triggerButton, out bool trig);
            h.device.TryGetFeatureValue(CommonUsages.trigger, out float trigAxis);
            h.device.TryGetFeatureValue(CommonUsages.gripButton, out bool grip);
            h.device.TryGetFeatureValue(CommonUsages.grip, out float gripAxis);
            h.device.TryGetFeatureValue(CommonUsages.primaryButton, out bool a);
            h.device.TryGetFeatureValue(CommonUsages.secondaryButton, out bool b);

            h.trigger = trig || trigAxis > 0.6f;
            h.grabButton = h.trigger || grip || gripAxis > 0.6f || a || b;
        }

        private void ReadPose(Hand h)
        {
            if (!h.device.isValid) h.device = InputDevices.GetDeviceAtXRNode(h.node);
            h.tracked = false;

            // Alleen tracken als het XR-device echt actief en getrackt is (geen spook-grab op een uitgeschakelde controller)
            if (!h.device.isValid) return;
            if (h.device.TryGetFeatureValue(CommonUsages.isTracked, out bool tracked) && !tracked) return;

            // Voorkeur: de werkelijke XR-controller transform in de scène (exact synchroon met de zichtbare controller)
            if (h.controllerTransform != null && h.controllerTransform.gameObject.activeInHierarchy)
            {
                h.pos = h.controllerTransform.position;
                h.rot = h.controllerTransform.rotation;
                h.tracked = true;
                return;
            }

            if (_trackingSpace == null) return;
            if (!h.device.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 lp)) return;
            h.device.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion lr);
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
