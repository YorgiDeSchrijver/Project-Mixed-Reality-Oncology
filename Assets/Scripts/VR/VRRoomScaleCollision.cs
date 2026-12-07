using UnityEngine;
using Unity.XR.CoreUtils;

namespace Oncologie.VR
{
    /// <summary>
    /// Zorgt voor robuuste fysieke VR botsingen en voorkomt dat de speler door muren wandelt
    /// of zweeft in de darm.
    /// 1. Synchroniseert de CharacterController capsule continu met de HMD (hoofd/camera) positie en lengte.
    /// 2. Room-scale fysiek wandelen: als de speler fysiek een stap zet in zijn kamer, beweegt de capsule
    ///    via CharacterController.Move(). Als een muur de doorgang blokkeert, wordt de XR Origin
    ///    teruggeduwd zodat de camera niet door de muur dringt.
    /// 3. Grondklemming: zorgt dat de speler stevig op de darmvloer/keukenvloer blijft staan en niet zweeft.
    /// </summary>
    [RequireComponent(typeof(XROrigin))]
    [RequireComponent(typeof(CharacterController))]
    public class VRRoomScaleCollision : MonoBehaviour
    {
        [Header("Capsule Grenzen")]
        [Tooltip("Minimale hoogte van de capsule (bijv. bukken).")]
        [SerializeField] private float minHeight = 0.8f;
        [Tooltip("Maximale hoogte van de capsule (bijv. lange speler).")]
        [SerializeField] private float maxHeight = 2.2f;

        [Header("Fysica & Grondklemming")]
        [Tooltip("Extra neerwaartse klemkracht op de vloer zodat de speler in gebogen darmbuizen niet zweeft.")]
        [SerializeField] private float groundStickForce = -4.0f;
        [Tooltip("Layers die gelden als vaste muren en vloeren.")]
        [SerializeField] private LayerMask collisionLayers = ~0;

        private XROrigin _xrOrigin;
        private CharacterController _characterController;
        private Camera _xrCamera;
        /// <summary>Hoofdpositie in de ruimte van de origin: verandert alleen door fysiek bewegen, niet door joystick/teleport/draaien.</summary>
        private Vector3 _lastCamInOrigin;
        private bool _isInitialized = false;

        private void Awake()
        {
            _xrOrigin = GetComponent<XROrigin>();
            _characterController = GetComponent<CharacterController>();
        }

        private void Start()
        {
            Initialize();
        }

        private void OnEnable()
        {
            Initialize();
        }

        private void Initialize()
        {
            if (_xrOrigin == null) _xrOrigin = GetComponent<XROrigin>();
            if (_characterController == null) _characterController = GetComponent<CharacterController>();

            if (_xrOrigin != null && _xrOrigin.Camera != null)
            {
                _xrCamera = _xrOrigin.Camera;
                _lastCamInOrigin = CamInOrigin();
                _isInitialized = true;
                UpdateCapsuleDimensions();
            }
        }

        private void Update()
        {
            if (!_isInitialized || _xrCamera == null)
            {
                Initialize();
                if (!_isInitialized) return;
            }

            // 1. Fysieke room-scale verplaatsing afhandelen met botsingsdetectie
            //    (eerst: de capsule staat dan nog op de hoofdpositie van vorig frame)
            ProcessRoomScaleMovement();

            // 2. Synchroniseer capsulehoogte en middelpunt met het hoofd
            UpdateCapsuleDimensions();

            // 3. Grondklemming toepassen als de speler niet al via gravity valt
            ApplyGroundStick();
        }

        private Vector3 CamInOrigin() => transform.InverseTransformPoint(_xrCamera.transform.position);

        private void UpdateCapsuleDimensions()
        {
            if (_xrOrigin == null || _characterController == null || _xrCamera == null) return;

            // Hoofdpositie t.o.v. de origin (de vloer), zowel bij "Floor" als bij "Device" tracking
            Vector3 head = CamInOrigin();
            float cameraHeight = Mathf.Clamp(head.y, minHeight, maxHeight);
            _characterController.height = cameraHeight;

            // Capsule center onder het hoofd, met Y op halve hoogte
            _characterController.center = new Vector3(head.x, (cameraHeight * 0.5f) + _characterController.skinWidth, head.z);
        }

        private void ProcessRoomScaleMovement()
        {
            if (_characterController == null || !_characterController.enabled) return;

            // Alleen FYSIEK bewegen telt. Joystick-locomotie verplaatst de origin zelf al via dezelfde
            // CharacterController; meten in wereldruimte zou die beweging een tweede keer uitvoeren (dubbele snelheid).
            Vector3 camNow = CamInOrigin();
            Vector3 localDelta = camNow - _lastCamInOrigin;
            localDelta.y = 0f;

            // Sprong van meer dan 1.5 meter in 1 frame: herkalibratie van de tracking, geen echte stap
            if (localDelta.sqrMagnitude > 2.25f) { _lastCamInOrigin = camNow; return; }

            // Kleine bewegingen eerst optellen: de CharacterController negeert verplaatsingen onder minMoveDistance,
            // en dan zou trage hoofdbeweging (leunen) elk frame teruggeduwd worden.
            float minStep = Mathf.Max(0.002f, _characterController.minMoveDistance * 2f);
            if (localDelta.sqrMagnitude >= minStep * minStep)
            {
                _lastCamInOrigin = camNow;

                // Capsule nog op de oude hoofdpositie zetten en van daaruit de stap proberen
                Vector3 oldHead = camNow - localDelta;
                _characterController.center = new Vector3(oldHead.x, _characterController.center.y, oldHead.z);

                Vector3 worldDelta = transform.TransformVector(localDelta);
                Vector3 originPosBefore = transform.position;
                _characterController.Move(worldDelta);
                Vector3 actualMoved = transform.position - originPosBefore;

                // Move() was enkel een test. Het hoofd is fysiek al worldDelta verschoven, dus de origin hoort netto
                // (actualMoved - worldDelta) te verschuiven: vrij lopen = origin blijft staan,
                // tegen een muur = het hoofd stopt aan de muur (of glijdt erlangs).
                transform.position = originPosBefore + (actualMoved - worldDelta);
                Physics.SyncTransforms(); // anders overschrijft de CharacterController deze verschuiving bij de volgende Move
            }
        }

        private void ApplyGroundStick()
        {
            if (_characterController == null || !_characterController.enabled) return;

            // Als we op de grond staan (of net iets erboven in de gebogen darmbuis),
            // druk een kleine zachte klemkracht omlaag zodat we niet gaan zweven bij het lopen.
            if (_characterController.isGrounded)
            {
                _characterController.Move(new Vector3(0f, groundStickForce * Time.deltaTime, 0f));
            }
        }
    }
}
