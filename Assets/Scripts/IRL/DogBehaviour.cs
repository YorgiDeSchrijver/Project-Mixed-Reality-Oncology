using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Oncologie.IRL
{
    /// <summary>
    /// Luc's hond in de woonkamer (labrador-puppy uit Assets/dog, geriggd door DogRigBuilder). Geen Animator: alle
    /// beweging is code op een klein skelet (lijf, borst, nek, kop, staart, vier poten), dus het blijft goedkoop.
    ///
    ///  Slapen (ligt, kop op de poten) ──(speler dichtbij)──► Wakker (kop op, kijkt, kwispelt liggend)
    ///     ▲                                                     └──(blijft dichtbij)──► Staan (kijkt je aan, kopje scheef, kwispelt)
    ///     └──────────────(lang niemand in de buurt)─────────────────────────────────────────┘     │ aaien → Aaien (wild kwispelen)
    ///  Moe (slecht einde, zolang <see cref="tiredWhenActive"/> aan staat): ligt op <see cref="tiredSpot"/> bij Luc's lege
    ///  stoel, kop op de poten, staart stil, diepe zuchten. Af en toe tilt hij zijn kop op naar de deur of naar jou, en legt
    ///  hem weer neer. Aaien mag: dan kijkt hij even op en tikt zijn staart twee keer op de grond.
    ///
    /// Aaien: in VR met de hand bij de kop (hover van een nabije interactor, met een tikje haptiek) of grip/trigger;
    /// op desktop door te klikken (ClickableObject op de kop).
    /// </summary>
    public class DogBehaviour : MonoBehaviour
    {
        [Header("Skelet (gezet door DogRigBuilder)")]
        public Transform lijf;
        public Transform borst, nek, kop, staart;
        public Transform[] voorpoten, achterpoten;
        [Tooltip("De oude hond (na de tijdsprong): trager, staart lager.")]
        public bool old;

        [Header("Speler in de buurt")]
        [Tooltip("Horizontale afstand speler–hond waarop de hond wakker wordt (m).")]
        public float wakeDistance = 2.3f;
        [Tooltip("Hoe lang niemand in de buurt moet zijn voor hij weer gaat liggen (s).")]
        public float sleepAgainAfter = 10f;

        [Header("Aaien")]
        [Tooltip("Collider op de kop, met ClickableObject en XRSimpleInteractable.")]
        public ClickableObject petZone;
        [Tooltip("Een VR-hand telt als aaien binnen deze afstand van de kop (m).")]
        public float handReach = 0.35f;
        public float petSeconds = 2.5f;

        [Header("Slecht einde")]
        [Tooltip("Zolang dit object aan staat ligt de hond moe op tiredSpot (Set_Grey).")]
        public GameObject tiredWhenActive;
        public Transform tiredSpot;

        [Header("Liggen")]
        [Tooltip("Hoeveel het lijf zakt als hij ligt (m).")]
        public float lieDrop = 0.146f;

        private enum State { Sleeping, Waking, Standing, Petting, Tired }

        private State _state;
        private float _stateTime, _awayTime, _petCooldown, _time;
        private Vector3 _homePos;
        private Quaternion _homeRot;
        private Transform _cam;
        private bool _ready;

        // Rustpose (zoals gebouwd: staand)
        private Vector3 _lijfPos;
        private Quaternion _nekRot, _kopRot, _staartRot;
        private Quaternion[] _voorRot, _achterRot;

        // Huidige (gedempte) pose
        private float _lie = 1f, _headDown = 1f, _wagAmp, _wagSpeed = 6f, _tailLift, _lookWeight, _tilt;
        private Quaternion _look = Quaternion.identity;
        private float _wagPhase, _breathPhase;

        // Moe: af en toe opkijken
        private float _nextGlance, _glanceUntil;
        private float _thumpUntil;

        private void Awake()
        {
            _homePos = transform.position;
            _homeRot = transform.rotation;
            _ready = lijf != null && nek != null && kop != null && staart != null;
            if (_ready)
            {
                _lijfPos = lijf.localPosition;
                _nekRot = nek.localRotation;
                _kopRot = kop.localRotation;
                _staartRot = staart.localRotation;
                _voorRot = Rest(voorpoten);
                _achterRot = Rest(achterpoten);
            }
            if (petZone != null)
            {
                petZone.hint = "hond aaien";
                petZone.onClicked.AddListener(Pet);
                var simple = petZone.GetComponent<XRSimpleInteractable>();
                if (simple != null) simple.hoverEntered.AddListener(OnHover);
            }
        }

        private static Quaternion[] Rest(Transform[] t)
        {
            var r = new Quaternion[t == null ? 0 : t.Length];
            for (int i = 0; i < r.Length; i++) r[i] = t[i] != null ? t[i].localRotation : Quaternion.identity;
            return r;
        }

        private void OnEnable()
        {
            _state = State.Sleeping;
            _stateTime = 0f;
            _lie = 1f; _headDown = 1f;
            _nextGlance = 4f;
            Evaluate(true);
            if (_ready) Animate(0f);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _time += dt;
            _stateTime += dt;
            _petCooldown -= dt;
            if (!Evaluate(false))
            {
                bool near = PlayerNear();
                _awayTime = near ? 0f : _awayTime + dt;
                switch (_state)
                {
                    case State.Sleeping:
                        if (near) Go(State.Waking);
                        break;
                    case State.Waking:
                        if (!near && _stateTime > 3f) Go(State.Sleeping);
                        else if (near && _stateTime > 1.8f) Go(State.Standing);
                        break;
                    case State.Petting:
                        if (_stateTime >= petSeconds) Go(State.Standing);
                        break;
                    case State.Standing:
                        if (_awayTime >= sleepAgainAfter) Go(State.Sleeping);
                        break;
                }
            }
            if (_ready) Animate(dt);
        }

        // ---------------------------------------------------------------- pose

        private void Animate(float dt)
        {
            float slow = old ? 0.7f : 1f;
            // Doelen per toestand
            float lie, headDown, wagAmp, wagSpeed, tailLift, look, tilt = 0f, breathRate, breathDepth;
            switch (_state)
            {
                case State.Sleeping:
                    lie = 1f; headDown = 1f; wagAmp = 0f; wagSpeed = 4f; tailLift = -62f; look = 0f; breathRate = 0.35f; breathDepth = 1f;
                    break;
                case State.Waking:
                    lie = 1f; headDown = 0f; wagAmp = 18f; wagSpeed = 9f; tailLift = 0f; look = 1f; breathRate = 0.5f; breathDepth = 0.6f;
                    break;
                case State.Petting:
                    lie = 0f; headDown = -0.35f; wagAmp = 38f; wagSpeed = 16f; tailLift = 25f; look = 0.6f; tilt = 14f; breathRate = 0.9f; breathDepth = 0.7f;
                    break;
                case State.Tired:
                    {
                        lie = 1f; tailLift = -72f; breathRate = 0.22f; breathDepth = 1.4f; wagSpeed = 5f;
                        bool glance = _time < _glanceUntil;
                        bool thump = _time < _thumpUntil;
                        headDown = glance || thump ? 0.15f : 1f;
                        look = glance || thump ? 0.8f : 0f;
                        wagAmp = thump ? 14f : 0f;
                        if (!glance && !thump && _time > _nextGlance)
                        {
                            _glanceUntil = _time + 3.2f;
                            _nextGlance = _time + 3.2f + Random.Range(8f, 14f);
                        }
                        break;
                    }
                default: // Standing
                    lie = 0f; headDown = 0f; wagAmp = 22f; wagSpeed = 11f; tailLift = 15f; look = 1f; breathRate = 0.7f; breathDepth = 0.5f;
                    // kopje scheef, af en toe naar de andere kant
                    tilt = Mathf.Sin(_time * 0.37f) > 0.2f ? 11f : (Mathf.Sin(_time * 0.37f) < -0.6f ? -8f : 0f);
                    break;
            }
            wagSpeed *= slow;
            if (old) tailLift -= 10f;

            float k = 1f - Mathf.Exp(-dt * 2.2f * slow);
            float kFast = 1f - Mathf.Exp(-dt * 5f);
            _lie = Mathf.Lerp(_lie, lie, 1f - Mathf.Exp(-dt * 1.6f * slow));
            _headDown = Mathf.Lerp(_headDown, headDown, k);
            _wagAmp = Mathf.Lerp(_wagAmp, wagAmp, kFast);
            _wagSpeed = Mathf.Lerp(_wagSpeed, wagSpeed, kFast);
            _tailLift = Mathf.Lerp(_tailLift, tailLift, k);
            _lookWeight = Mathf.Lerp(_lookWeight, look, k);
            _tilt = Mathf.Lerp(_tilt, tilt, k);

            // Liggen: lijf zakt langs de boog van de poten (1 - cos) zodat de poten tijdens het zakken/opstaan niet door de mand of vloer prikken.
            // Voorpoten rusten naar voren op het kussen, achterpoten vouwen vlak en licht naar binnen langs de flanken.
            float dropFactor = 1f - Mathf.Cos(_lie * Mathf.PI * 0.5f);
            lijf.localPosition = _lijfPos + Vector3.down * (lieDrop * dropFactor);
            for (int i = 0; i < voorpoten.Length; i++)
            {
                if (voorpoten[i] == null) continue;
                float side = voorpoten[i].localPosition.x >= 0f ? 1f : -1f;
                voorpoten[i].localRotation = _voorRot[i] * Quaternion.Euler(-82f * _lie, side * 5f * _lie, 0f);
            }
            for (int i = 0; i < achterpoten.Length; i++)
            {
                if (achterpoten[i] == null) continue;
                float side = achterpoten[i].localPosition.x >= 0f ? 1f : -1f;
                achterpoten[i].localRotation = _achterRot[i] * Quaternion.Euler(-85f * _lie, -side * 12f * _lie, -side * 22f * _lie);
            }

            // Kijken: naar de speler (of in "Moe" bij geen speler: naar de deur, schuin naar links)
            var target = Quaternion.identity;
            var cam = Cam();
            if (cam != null)
            {
                var dir = lijf.InverseTransformDirection(cam.position - kop.position);
                float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                if (Mathf.Abs(yaw) < 110f)
                {
                    float pitch = -Mathf.Atan2(dir.y, new Vector2(dir.x, dir.z).magnitude) * Mathf.Rad2Deg;
                    target = Quaternion.Euler(Mathf.Clamp(pitch, -35f, 20f), Mathf.Clamp(yaw, -60f, 60f), 0f);
                }
                else if (_state == State.Tired) target = Quaternion.Euler(-5f, -40f, 0f);
            }
            _look = Quaternion.Slerp(_look, target, k);
            var lookRot = Quaternion.Slerp(Quaternion.identity, _look, _lookWeight);

            // Kop omlaag of omhoog. Liggend buigt de nek ver door en blijft de kop zelf haast horizontaal: kin op de poten.
            float nekDown = _headDown * (30f + 22f * _lie);
            float kopDown = _headDown * (10f - 34f * _lie);
            nek.localRotation = _nekRot * Quaternion.Slerp(Quaternion.identity, lookRot, 0.55f) * Quaternion.Euler(nekDown, 0f, 0f);
            kop.localRotation = _kopRot * Quaternion.Slerp(Quaternion.identity, lookRot, 0.45f) * Quaternion.Euler(kopDown, 0f, _tilt);

            // Staart
            _wagPhase += dt * _wagSpeed;
            float wag = Mathf.Sin(_wagPhase) * _wagAmp;
            staart.localRotation = _staartRot * Quaternion.Euler(_tailLift, wag, 0f);

            // Ademen (in "Moe" af en toe een diepe zucht)
            _breathPhase += dt * Mathf.PI * 2f * breathRate;
            float breath = (Mathf.Sin(_breathPhase) * 0.5f + 0.5f) * breathDepth;
            if (_state == State.Tired && Mathf.Repeat(_time, 11f) < 2.2f) breath *= 1.8f;
            if (borst != null) borst.localScale = new Vector3(1f + 0.035f * breath, 1f + 0.03f * breath, 1f);
        }

        // ---------------------------------------------------------------- logica

        /// <summary>Moe of niet? Geeft true terug zolang de hond in de "moe"-toestand blijft.</summary>
        private bool Evaluate(bool force)
        {
            bool tired = tiredWhenActive != null && tiredWhenActive.activeInHierarchy;
            if (tired && (_state != State.Tired || force))
            {
                if (tiredSpot != null) transform.SetPositionAndRotation(tiredSpot.position, tiredSpot.rotation);
                Go(State.Tired);
                _lie = 1f; _headDown = 1f;
                _nextGlance = _time + 5f;
            }
            else if (!tired && (_state == State.Tired || force))
            {
                transform.SetPositionAndRotation(_homePos, _homeRot);
                Go(State.Sleeping);
            }
            return tired;
        }

        /// <summary>De speler aait de hond (klik op desktop, grip/trigger of hand in VR).</summary>
        public void Pet()
        {
            if (_petCooldown > 0f) return;
            _petCooldown = 0.5f;
            switch (_state)
            {
                case State.Sleeping: Go(State.Waking); break; // eerst wakker worden
                case State.Waking:
                case State.Standing:
                case State.Petting: Go(State.Petting); break;
                case State.Tired: _thumpUntil = _time + 2.4f; break; // even opkijken, staart tikt
            }
        }

        private void OnHover(HoverEnterEventArgs args)
        {
            var t = args.interactorObject.transform;
            if (t == null || petZone == null) return;
            if (Vector3.Distance(t.position, petZone.transform.position) > handReach) return; // wijzen met een straal is geen aaien
            Pet();
            if (args.interactorObject is XRBaseInputInteractor input) input.SendHapticImpulse(0.3f, 0.12f);
        }

        private void Go(State s)
        {
            _state = s;
            _stateTime = 0f;
        }

        private Transform Cam()
        {
            if (_cam == null)
            {
                var c = WorldUI.MainCamera();
                if (c != null) _cam = c.transform;
            }
            return _cam;
        }

        private bool PlayerNear()
        {
            var cam = Cam();
            if (cam == null) return false;
            Vector3 d = cam.position - transform.position;
            d.y = 0f;
            return d.sqrMagnitude < wakeDistance * wakeDistance;
        }
    }
}
