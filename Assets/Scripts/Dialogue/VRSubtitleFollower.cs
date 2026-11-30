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
        [SerializeField] private float panelHeightBelowEyes = -0.44f;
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

            // Waar het midden van het paneel moet komen
            Vector3 panelTarget = _camTransform.position + forward * distance + Vector3.up * panelHeightBelowEyes;
            // Verschil tussen canvas-pivot en paneelmidden, zodat we het paneel (niet het canvas) plaatsen
            Vector3 offset = Vector3.zero;
            if (panel != null)
            {
                panel.GetWorldCorners(_corners);
                offset = (_corners[0] + _corners[2]) * 0.5f - transform.position;
            }
            Vector3 targetPos = panelTarget - offset;
            transform.position = Vector3.Lerp(transform.position, targetPos, Time.deltaTime * followSpeed);

            Vector3 lookDir = transform.position + offset - _camTransform.position;
            if (lookDir.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(lookDir), Time.deltaTime * followSpeed * 1.5f);
        }
    }
}
