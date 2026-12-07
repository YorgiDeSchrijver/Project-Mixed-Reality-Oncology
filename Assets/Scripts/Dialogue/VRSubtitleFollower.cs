using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Oncologie.Dialogue
{
    /// <summary>
    /// Zorgt dat de ondertitels in VR en desktop altijd comfortabel net onder ooghoogte voor de speler zweven,
    /// zachtjes meebewegen en naar de camera kijken. Het ondertitelpaneel zelf (niet het midden van het canvas)
    /// wordt gepositioneerd, en wordt bovenop de scène getekend zodat tafel, muren of Luc het nooit doorsnijden.
    /// </summary>
    public class VRSubtitleFollower : MonoBehaviour
    {
        [Header("Afstand & Positie")]
        [SerializeField] private float distance = 1.5f;
        [Tooltip("Hoogte van het midden van het ondertitelpaneel t.o.v. de ogen (negatief = lager).")]
        [SerializeField] private float panelHeightBelowEyes = -0.66f;
        [SerializeField] private float followSpeed = 6.0f;
        [Tooltip("Het paneel dat op de gewenste hoogte moet komen. Leeg = 'Subtitle_Panel' of het eerste Image-kind.")]
        [SerializeField] private RectTransform panel;
        [SerializeField] private bool drawOnTop = true;

        private Transform _camTransform;
        private readonly Vector3[] _corners = new Vector3[4];

        private void Start()
        {
            FindCamera();
            if (panel == null)
            {
                var t = transform.Find("Subtitle_Panel");
                if (t == null) foreach (var img in GetComponentsInChildren<Image>(true)) { t = img.transform; break; }
                panel = t as RectTransform;
            }
            if (drawOnTop) DrawOnTop();
        }

        /// <summary>Elke UI-graphic krijgt een materiaalkopie met ZTest Always: nooit meer half achter de tafel.</summary>
        private void DrawOnTop()
        {
            foreach (var g in GetComponentsInChildren<Graphic>(true))
            {
                var m = new Material(g.materialForRendering);
                m.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always);
                m.renderQueue = (int)RenderQueue.Overlay;
                g.material = m;
            }
        }

        /// <summary>Afstand en hoogte t.o.v. de ogen instellen (bv. om een scène de keuken-plaatsing te geven).</summary>
        public void SetPlacement(float newDistance, float newPanelHeightBelowEyes)
        {
            distance = newDistance;
            panelHeightBelowEyes = newPanelHeightBelowEyes;
        }

        private void FindCamera()
        {
            if (Camera.main != null) _camTransform = Camera.main.transform;
        }

        private void LateUpdate()
        {
            if (_camTransform == null || !_camTransform.gameObject.activeInHierarchy)
            {
                FindCamera();
                if (_camTransform == null) return;
            }

            Vector3 forward = _camTransform.forward;
            forward.y = 0f;
            forward = forward.sqrMagnitude > 0.001f ? forward.normalized : Vector3.forward;

            // Verschil tussen canvas-pivot en paneelmidden, zodat we het paneel (niet het canvas) plaatsen
            Vector3 offset = Vector3.zero;
            float halfHeight = 0.1f;
            if (panel != null)
            {
                panel.GetWorldCorners(_corners);
                offset = (_corners[0] + _corners[2]) * 0.5f - transform.position;
                halfHeight = (_corners[1] - _corners[0]).magnitude * 0.5f;
            }

            // Waar het midden van het paneel moet komen: boven het focusobject (bv. de scan van Luc), anders net onder ooghoogte
            if (!TryFocusTarget(forward, halfHeight, out Vector3 panelTarget))
                panelTarget = _camTransform.position + forward * distance + Vector3.up * panelHeightBelowEyes;
            Vector3 targetPos = panelTarget - offset;
            transform.position = Vector3.Lerp(transform.position, targetPos, Time.deltaTime * followSpeed);

            Vector3 lookDir = transform.position + offset - _camTransform.position;
            if (lookDir.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(lookDir), Time.deltaTime * followSpeed * 1.5f);
        }

        // ---------------- Focus: ondertitels boven iets belangrijks i.p.v. ervoor ----------------

        private static Transform _focus;
        private static float _focusTop;

        /// <summary>
        /// Zet de ondertitels net boven een object (bv. de scan van Luc) zodat ze het nooit bedekken.
        /// </summary>
        /// <param name="target">Voeten/basis van het object.</param>
        /// <param name="topHeight">Hoogte van de bovenkant boven de basis (meter).</param>
        public static void SetFocus(Transform target, float topHeight)
        {
            _focus = target;
            _focusTop = topHeight;
        }

        public static void ClearFocus() => _focus = null;

        [Tooltip("Kijkt de speler verder dan dit (graden) weg van het focusobject, dan volgen de ondertitels gewoon de blik.")]
        [SerializeField] private float focusMaxAngle = 55f;

        private bool TryFocusTarget(Vector3 camForwardFlat, float halfHeight, out Vector3 target)
        {
            target = default;
            if (_focus == null || !_focus.gameObject.activeInHierarchy) return false;
            Vector3 eye = _camTransform.position;
            Vector3 toTop = _focus.position + Vector3.up * _focusTop - eye;
            Vector3 flat = new Vector3(toTop.x, 0f, toTop.z);
            if (flat.sqrMagnitude < 0.04f || Vector3.Angle(flat, camForwardFlat) > focusMaxAngle) return false;

            // Hoek naar de bovenkant van het object + halve paneelhoogte + marge → paneel staat er net boven.
            float elev = Mathf.Atan2(toTop.y, flat.magnitude) + Mathf.Atan2(halfHeight + 0.04f, distance);
            Vector3 dir = flat.normalized * Mathf.Cos(elev) + Vector3.up * Mathf.Sin(elev);
            target = eye + dir * distance;
            return true;
        }
    }
}
