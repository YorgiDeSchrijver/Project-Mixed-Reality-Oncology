using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Oncologie.IRL
{
    /// <summary>
    /// Een voorwerp dat je kan vastpakken: in VR via VRStickyGrab (hand in de buurt of eender welke knop = pakken, blijft plakken; trigger = gebruiken),
    /// op desktop via de testspeler (klik = pakken/loslaten, E of rechtermuis = gebruiken).
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class InteractableItem : MonoBehaviour
    {
        [Tooltip("Naam die de desktop-testspeler toont, bv. 'envelop'.")]
        public string displayName = "voorwerp";
        [Tooltip("Wat 'gebruiken' doet, bv. 'brief lezen'. Leeg = geen gebruik-actie.")]
        public string useVerb = "";
        [Tooltip("Rotatie t.o.v. de camera wanneer de desktopspeler het vasthoudt.")]
        public Vector3 desktopHoldEuler = Vector3.zero;
        [Tooltip("Valt het voorwerp na loslaten (zwaartekracht)?")]
        public bool dropWithPhysics = true;

        [Header("VR: makkelijk vastpakken")]
        [Tooltip("VR: voorwerp springt in je hand als je dichtbij komt of op een knop drukt, en blijft plakken tot het spel het terugneemt.")]
        public bool stickyVRGrab = true;

        /// <summary>VR: positie t.o.v. de hand (controller-grip) terwijl je het vasthoudt. Ingesteld door de subklasse.</summary>
        [System.NonSerialized] public Vector3 vrHoldOffset = new Vector3(0f, 0f, 0.06f);
        /// <summary>VR: rotatie t.o.v. de hand terwijl je het vasthoudt. Ingesteld door de subklasse.</summary>
        [System.NonSerialized] public Vector3 vrHoldEuler = Vector3.zero;
        /// <summary>Na loslaten (zonder fysica) terugzweven naar de oorspronkelijke plek, bv. de aansteker terug op tafel.</summary>
        [System.NonSerialized] public bool returnHomeWhenReleased;

        [SerializeField] private bool interactable = true;

        public UnityEvent onGrabbed = new UnityEvent();
        public UnityEvent onReleased = new UnityEvent();
        public UnityEvent onActivated = new UnityEvent();

        public bool IsHeld { get; private set; }
        public bool Interactable => interactable;
        public Rigidbody Body { get; private set; }

        private XRGrabInteractable _grab;
        private Vector3 _homePos;
        private Quaternion _homeRot;
        private RigidbodyInterpolation _interpolation;
        private Collider[] _solidColliders;

        protected virtual void Awake()
        {
            Body = GetComponent<Rigidbody>();
            _interpolation = Body.interpolation;
            _homePos = transform.position;
            _homeRot = transform.rotation;
            var cols = new System.Collections.Generic.List<Collider>();
            foreach (var c in GetComponentsInChildren<Collider>(true))
                if (c != null && c.enabled && !c.isTrigger) cols.Add(c);
            _solidColliders = cols.ToArray();
            _grab = GetComponent<XRGrabInteractable>();
            if (_grab != null && stickyVRGrab)
            {
                // VRStickyGrab neemt het vastpakken over; de standaard grip-ingedrukt-houden-greep staat uit.
                _grab.enabled = false;
                _grab = null;
            }
            if (_grab != null)
            {
                _grab.selectEntered.AddListener(_ => Grab());
                _grab.selectExited.AddListener(_ => Release());
                _grab.activated.AddListener(_ => Activate());
                _grab.enabled = interactable;
            }
        }

        protected virtual void OnEnable()
        {
            if (!stickyVRGrab) return;
            if (!VRStickyGrab.Items.Contains(this)) VRStickyGrab.Items.Add(this);
            VRStickyGrab.Ensure();
        }

        protected virtual void OnDisable() => VRStickyGrab.Items.Remove(this);

        public void SetInteractable(bool value)
        {
            interactable = value;
            if (!value && IsHeld) ForceRelease();
            if (_grab != null) _grab.enabled = value;
        }

        public void Grab()
        {
            if (!interactable || IsHeld) return;
            StopAllCoroutines();
            IsHeld = true;
            // Terwijl het voorwerp in je hand zit mag zijn vaste collider nooit tegen de CharacterController botsen
            // (anders duwt VRRoomScaleCollision de speler eindeloos naar achteren).
            SetSolidColliders(false);
            OnGrab();
            onGrabbed.Invoke();
        }

        public void Release()
        {
            if (!IsHeld) return;
            IsHeld = false;
            if (Body != null) Body.interpolation = _interpolation;
            OnRelease();
            onReleased.Invoke();
            if (!gameObject.activeInHierarchy) { SetSolidColliders(true); return; }
            if (returnHomeWhenReleased) StartCoroutine(ReturnHome());
            else
            {
                SetSolidColliders(true);
                if (dropWithPhysics) StartCoroutine(EnablePhysicsNextStep());
            }
        }

        private void SetSolidColliders(bool on)
        {
            if (_solidColliders == null) return;
            foreach (var c in _solidColliders) if (c != null) c.enabled = on;
        }

        public void Activate()
        {
            if (!IsHeld) return;
            OnActivate();
            onActivated.Invoke();
        }

        /// <summary>Laat het voorwerp los, ongeacht wie het vasthoudt (VR-hand of testspeler).</summary>
        public void ForceRelease()
        {
            if (_grab != null && _grab.isSelected && _grab.interactionManager != null)
                _grab.interactionManager.CancelInteractableSelection((UnityEngine.XR.Interaction.Toolkit.Interactables.IXRSelectInteractable)_grab);
            bool keepPhysics = dropWithPhysics;
            dropWithPhysics = false;
            Release();
            dropWithPhysics = keepPhysics;
        }

        /// <summary>Zet het voorwerp vast (bv. als een script het verplaatst).</summary>
        public void Freeze()
        {
            StopAllCoroutines();
            if (Body == null) return;
            if (!Body.isKinematic)
            {
                Body.linearVelocity = Vector3.zero;
                Body.angularVelocity = Vector3.zero;
            }
            Body.isKinematic = true;
            Body.useGravity = false;
        }

        private IEnumerator ReturnHome()
        {
            Vector3 p0 = transform.position; Quaternion r0 = transform.rotation;
            float t = 0f, d = 0.6f;
            while (t < d)
            {
                if (IsHeld) yield break;
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, t / d);
                transform.SetPositionAndRotation(Vector3.Lerp(p0, _homePos, k), Quaternion.Slerp(r0, _homeRot, k));
                yield return null;
            }
            transform.SetPositionAndRotation(_homePos, _homeRot);
            SetSolidColliders(true);
        }

        private IEnumerator EnablePhysicsNextStep()
        {
            // XRGrabInteractable zet zijn eigen kinematic-status terug bij loslaten; daarna pas fysica aanzetten.
            yield return new WaitForFixedUpdate();
            if (IsHeld || Body == null) yield break;
            Body.isKinematic = false;
            Body.useGravity = true;
        }

        protected virtual void OnGrab() { }
        protected virtual void OnRelease() { }
        protected virtual void OnActivate() { }
    }
}
