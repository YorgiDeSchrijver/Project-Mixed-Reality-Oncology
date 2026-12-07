using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Oncologie.IRL
{
    /// <summary>
    /// Luc's hond in de woonkamer, achter het hekje (Props_Woonkamer: Prop_Hond_Jong / Prop_Hond_Oud, zelfde rig).
    /// Speelt de 6 animaties uit de FBX via Hond.controller (gemaakt door "Oncologie → Richt keuken in (extra props)"):
    ///
    ///  Slapen ──(speler komt dichtbij)──► KopOp ──(blijft dichtbij)──► Opstaan ──► Staan_Kwispel
    ///     ▲                                 └──(weer weg)──► Slapen            │  ▲
    ///     └────────────(lang niemand in de buurt)───────────────────────────────┘  │ aaien (hand of klik) → Aai
    ///  Liggen_Moe: zolang <see cref="tiredWhenActive"/> aan staat (slecht einde), op <see cref="tiredSpot"/>, niet aaibaar.
    ///
    /// Aaien: in VR met de hand over het hekje (hover van een nabije interactor, met een tikje haptiek) of grip/trigger;
    /// op desktop door te klikken (ClickableObject op de kop).
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class DogBehaviour : MonoBehaviour
    {
        public const string Slapen = "Slapen", KopOp = "KopOp", Opstaan = "Opstaan", StaanKwispel = "Staan_Kwispel", Aai = "Aai", LiggenMoe = "Liggen_Moe";

        [Header("Speler in de buurt")]
        [Tooltip("Horizontale afstand speler–hond waarop de hond wakker wordt (m).")]
        public float wakeDistance = 2.3f;
        [Tooltip("Hoe lang niemand in de buurt moet zijn voor hij weer gaat slapen (s).")]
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

        private enum State { Sleeping, Waking, Rising, Standing, Petting, Tired }

        private Animator _anim;
        private State _state;
        private float _stateTime, _awayTime, _petCooldown;
        private Vector3 _homePos;
        private Quaternion _homeRot;
        private Transform _cam;

        private void Awake()
        {
            _anim = GetComponent<Animator>();
            _anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            _homePos = transform.position;
            _homeRot = transform.rotation;
            if (petZone != null)
            {
                petZone.hint = "hond aaien";
                petZone.onClicked.AddListener(Pet);
                var simple = petZone.GetComponent<XRSimpleInteractable>();
                if (simple != null) simple.hoverEntered.AddListener(OnHover);
            }
        }

        private void OnEnable()
        {
            _state = State.Sleeping;
            _stateTime = 0f;
            Evaluate(true);
        }

        private void Update()
        {
            _stateTime += Time.deltaTime;
            _petCooldown -= Time.deltaTime;
            if (Evaluate(false)) return;

            bool near = PlayerNear();
            _awayTime = near ? 0f : _awayTime + Time.deltaTime;

            switch (_state)
            {
                case State.Sleeping:
                    if (near) Go(State.Waking, KopOp);
                    break;
                case State.Waking:
                    if (_stateTime >= ClipLength(KopOp)) Go(near ? State.Rising : State.Sleeping, near ? Opstaan : Slapen, 0.4f);
                    break;
                case State.Rising:
                    if (_stateTime >= ClipLength(Opstaan)) Go(State.Standing, StaanKwispel);
                    break;
                case State.Petting:
                    if (_stateTime >= petSeconds) Go(State.Standing, StaanKwispel, 0.4f);
                    break;
                case State.Standing:
                    if (_awayTime >= sleepAgainAfter) Go(State.Sleeping, Slapen, 1.2f);
                    break;
            }
        }

        /// <summary>Moe of niet? Geeft true terug zolang de hond in de "moe"-toestand blijft.</summary>
        private bool Evaluate(bool force)
        {
            bool tired = tiredWhenActive != null && tiredWhenActive.activeInHierarchy;
            if (tired && (_state != State.Tired || force))
            {
                if (tiredSpot != null) transform.SetPositionAndRotation(tiredSpot.position, tiredSpot.rotation);
                Go(State.Tired, LiggenMoe, force ? 0f : 0.6f);
                SetPettable(false);
            }
            else if (!tired && (_state == State.Tired || force))
            {
                transform.SetPositionAndRotation(_homePos, _homeRot);
                Go(State.Sleeping, Slapen, 0f);
                SetPettable(true);
            }
            return tired;
        }

        /// <summary>De speler aait de hond (klik op desktop, grip/trigger of hand in VR).</summary>
        public void Pet()
        {
            if (_petCooldown > 0f) return;
            switch (_state)
            {
                case State.Sleeping: Go(State.Waking, KopOp); break; // eerst wakker worden
                case State.Standing:
                case State.Petting: Go(State.Petting, Aai, 0.3f); _petCooldown = 0.5f; break;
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

        private void Go(State s, string clip, float fade = 0.25f)
        {
            _state = s;
            _stateTime = 0f;
            if (fade <= 0f) _anim.Play(clip, 0, 0f);
            else _anim.CrossFadeInFixedTime(clip, fade);
        }

        private void SetPettable(bool on)
        {
            if (petZone != null) petZone.SetClickable(on);
        }

        private bool PlayerNear()
        {
            if (_cam == null)
            {
                var c = WorldUI.MainCamera();
                if (c == null) return false;
                _cam = c.transform;
            }
            Vector3 d = _cam.position - transform.position;
            d.y = 0f;
            return d.sqrMagnitude < wakeDistance * wakeDistance;
        }

        private float ClipLength(string clip)
        {
            var ctrl = _anim.runtimeAnimatorController;
            if (ctrl != null)
                foreach (var c in ctrl.animationClips)
                    if (c != null && c.name == clip) return c.length;
            return 2f;
        }
    }
}
