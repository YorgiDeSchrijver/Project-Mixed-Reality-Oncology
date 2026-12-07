using UnityEngine;
using UnityEngine.UI;

namespace Oncologie.IRL
{
    /// <summary>
    /// Kleine, groene "wat moet ik doen?"-hint onderaan het zicht. Los van de ondertitels,
    /// zodat dialogen en bedieningsuitleg elkaar niet wegduwen. Werkt in VR (world-space aan de camera).
    /// </summary>
    public class HintDisplay : MonoBehaviour
    {
        private static HintDisplay _instance;
        private Canvas _canvas;
        private CanvasGroup _group;
        private Text _text;
        private float _target;
        private static bool _suppressed;
        // Positie t.o.v. de camera. Papieren stijl: bovenaan in beeld, zodat het midden (waar het verhaal gebeurt)
        // en de ondertitels onderaan vrij blijven.
        private Vector3 _localPos = new Vector3(0, -0.22f, 1.3f);
        private float _pitch = 12f;

        /// <summary>Tijdelijk verbergen (bv. terwijl de brief open is) zonder de tekst te verliezen.</summary>
        public static void Suppress(bool on) => _suppressed = on;

        public static void Show(string text)
        {
            var h = Get();
            if (h == null) return;
            h._text.text = text;
            h._target = 1f;
        }

        public static void Hide()
        {
            if (_instance != null) _instance._target = 0f;
        }

        private static HintDisplay Get()
        {
            if (_instance != null)
            {
                // Speler gewisseld (desktop → VR)? Hint meeverhuizen naar de actieve camera.
                var active = WorldUI.MainCamera();
                if (active != null && _instance.transform.parent != active.transform && !(_instance._paper && PlayerRigSelector.IsVR))
                {
                    _instance.transform.SetParent(active.transform, false);
                    _instance.transform.localPosition = _instance._localPos;
                    _instance.transform.localRotation = Quaternion.Euler(_instance._pitch, 0, 0);
                }
                return _instance;
            }
            var cam = WorldUI.MainCamera();
            if (cam == null) return null;
            var canvas = WorldUI.CreateCanvas("HintDisplay", cam.transform, new Vector2(1100, 120), 0.001f);
            canvas.transform.localPosition = new Vector3(0, -0.22f, 1.3f);
            canvas.transform.localRotation = Quaternion.Euler(12f, 0, 0);
            _instance = canvas.gameObject.AddComponent<HintDisplay>();
            _instance._canvas = canvas;
            _instance._group = canvas.GetComponent<CanvasGroup>();
            _instance._group.alpha = 0;
            var paper = Oncologie.UI.SubtitleView.Active;
            if (paper != null)
            {
                // Papieren stijl: een geeltje met een stukje plakband, donkere inkt
                var st = paper.Style;
                _instance._paper = true;
                // Groter briefje en grotere letters: de oude (36 px in een strook van 120 px) was op een monitor
                // amper leesbaar. Recht naar het oog gericht, zodat de tekst niet schuin/samengedrukt oogt.
                ((RectTransform)canvas.transform).sizeDelta = new Vector2(1000, 190);
                var note = WorldUI.AddPanel(canvas.transform, st.hintPaper, new Vector2(0.02f, -0.06f), new Vector2(0.98f, 1.06f));
                note.sprite = Oncologie.UI.PaperSprites.Paper; note.type = Image.Type.Sliced;
                note.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -0.6f);
                var tape = WorldUI.AddPanel(note.transform, st.hintTape, new Vector2(0.44f, 0.88f), new Vector2(0.56f, 1.12f));
                tape.sprite = Oncologie.UI.PaperSprites.Tape; tape.type = Image.Type.Sliced;
                _instance._text = WorldUI.AddText(canvas.transform, "", HintMaxFont, st.ink, TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, new Vector2(46, 14), new Vector2(-46, -18), FontStyle.Bold);
                _instance._text.resizeTextForBestFit = true;
                _instance._text.resizeTextMinSize = 28;
                _instance._text.resizeTextMaxSize = HintMaxFont;
                _instance._text.verticalOverflow = VerticalWrapMode.Truncate;
                _instance._text.lineSpacing = 0.95f;
                WorldUI.MakeOnTop(canvas.transform);
                _instance._localPos = new Vector3(0f, 0.2f, 1.3f);
                _instance._pitch = -Mathf.Atan2(0.2f, 1.3f) * Mathf.Rad2Deg; // kijkt precies naar het oog
                canvas.transform.localPosition = _instance._localPos;
                canvas.transform.localRotation = Quaternion.Euler(_instance._pitch, 0f, 0f);
                return _instance;
            }
            else
            {
                WorldUI.AddPanel(canvas.transform, new Color(0.02f, 0.08f, 0.04f, 0.72f), Vector2.zero, Vector2.one);
                _instance._text = WorldUI.AddText(canvas.transform, "", 38, new Color(0.6f, 1f, 0.65f), TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, new Vector2(24, 8), new Vector2(-24, -8));
            }
            WorldUI.MakeOverlay(canvas);
            return _instance;
        }

        private void Update()
        {
            _group.alpha = Mathf.MoveTowards(_group.alpha, _suppressed ? 0f : _target, Time.deltaTime * 3f);
        }

        /// <summary>Grootste lettergrootte van de papieren hint (krimpt automatisch bij lange zinnen).</summary>
        private const int HintMaxFont = 50;
        private bool _paper;

        /// <summary>
        /// VR (alleen papieren stijl): niet aan je hoofd vastgeplakt (dat voelt benauwd en maakt misselijk), maar rustig
        /// meezweven, net boven ooghoogte in je kijkrichting. Op desktop blijft hij gewoon vast in beeld.
        /// </summary>
        private void LateUpdate()
        {
            if (!_paper || !PlayerRigSelector.IsVR) return;
            var cam = WorldUI.MainCamera();
            if (cam == null) return;
            Transform c = cam.transform;
            bool snap = transform.parent != null;
            if (snap) transform.SetParent(null, true);
            Vector3 fwd = c.forward; fwd.y = 0f;
            fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;
            Vector3 target = c.position + fwd * 1.4f + Vector3.up * 0.16f;
            transform.position = snap ? target : Vector3.Lerp(transform.position, target, Time.deltaTime * 3f);
            transform.rotation = Quaternion.LookRotation(transform.position - c.position);
        }

        private void OnDestroy()
        {
            if (_instance == this) { _instance = null; _suppressed = false; }
        }
    }
}
