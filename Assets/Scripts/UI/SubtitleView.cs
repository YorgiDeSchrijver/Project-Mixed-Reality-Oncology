using Oncologie.Dialogue;
using Oncologie.IRL;
using UnityEngine;
using UnityEngine.UI;

namespace Oncologie.UI
{
    /// <summary>
    /// De "papieren" ondertitel: een gescheurd papiertje met een gekleurd plakbandje per spreker,
    /// de zin wordt getypt en het papiertje kantelt telkens een beetje anders. Voelt handgemaakt i.p.v. strak.
    ///
    /// Staat op het ondertitel-canvas (Dialogue_Canvas); SubtitleUI geeft zijn regels hierdoor door. Ontbreekt hij
    /// (bv. in de darm-scènes), dan voegt SubtitleUI hem zelf toe met de standaardstijl: overal hetzelfde papiertje.
    /// Alle kleuren/maten staan in een SubtitleStyle-asset.
    /// </summary>
    [DisallowMultipleComponent]
    public class SubtitleView : MonoBehaviour
    {
        /// <summary>De actieve papieren weergave in deze scène (null = oude stijl). Hints volgen deze stijl ook.</summary>
        public static SubtitleView Active { get; private set; }

        [Tooltip("Stijl (kleuren, letters, leestempo). Leeg = standaardstijl.")]
        public SubtitleStyle style;
        [Tooltip("Het paneel waarin de ondertitel staat. Leeg = 'Subtitle_Panel'.")]
        public RectTransform panel;

        public SubtitleStyle Style => style;

        private RectTransform _card, _tapeRt;
        private Image _paper, _tape;
        private Text _speaker, _body;
        private Typewriter _typer;
        private float _tilt, _settle = 1f;

        private void Awake()
        {
            Active = this;
            if (style == null) style = SubtitleStyle.CreateDefault();
            Build();
        }

        private void OnDestroy()
        {
            if (Active == this) Active = null;
        }

        private void Build()
        {
            if (panel == null)
                foreach (var rt in GetComponentsInChildren<RectTransform>(true))
                    if (rt.name == "Subtitle_Panel") { panel = rt; break; }
            if (panel == null) panel = (RectTransform)transform;

            // de oude grafische elementen verbergen (de objecten blijven: SubtitleUI en de follower gebruiken ze)
            foreach (var g in panel.GetComponentsInChildren<Graphic>(true)) g.enabled = false;

            _card = NewRect("Papier", panel);
            Stretch(_card, new Vector2(0.06f, -0.06f), new Vector2(0.94f, 1.02f)); // iets smaller dan het oude paneel: een briefje, geen balk
            _paper = _card.gameObject.AddComponent<Image>();
            _paper.sprite = PaperSprites.Paper;
            _paper.type = Image.Type.Sliced;
            _paper.color = style.paper;
            _paper.raycastTarget = false;

            _body = AddText(_card, new Vector2(0.045f, 0.1f), new Vector2(0.955f, 0.8f), style.bodyMaxSize, FontStyle.Normal, TextAnchor.MiddleLeft);
            _typer = _body.gameObject.AddComponent<Typewriter>();

            _tapeRt = NewRect("Plakband", _card);
            _tapeRt.anchorMin = new Vector2(0.015f, 0.74f);
            _tapeRt.anchorMax = new Vector2(0.24f, 1.1f);
            _tapeRt.offsetMin = _tapeRt.offsetMax = Vector2.zero;
            _tapeRt.localRotation = Quaternion.Euler(0f, 0f, 3f);
            _tape = _tapeRt.gameObject.AddComponent<Image>();
            _tape.sprite = PaperSprites.Tape;
            _tape.type = Image.Type.Sliced;
            _tape.raycastTarget = false;
            _speaker = AddText(_tapeRt, new Vector2(0.08f, 0.08f), new Vector2(0.92f, 0.92f), style.speakerMaxSize, FontStyle.Bold, TextAnchor.MiddleCenter);

            // altijd bovenop tekenen: nooit meer half in de tafel, de muur of Luc
            WorldUI.MakeOnTop(_card);
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static void Stretch(RectTransform rt, Vector2 min, Vector2 max)
        {
            rt.anchorMin = min; rt.anchorMax = max;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        private Text AddText(RectTransform parent, Vector2 min, Vector2 max, int maxSize, FontStyle fs, TextAnchor anchor)
        {
            var rt = NewRect("Tekst", parent);
            Stretch(rt, min, max);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = WorldUI.Font;
            t.color = style.ink;
            t.fontStyle = fs;
            t.alignment = anchor;
            t.supportRichText = true;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 8;
            t.resizeTextMaxSize = maxSize;
            t.fontSize = maxSize;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.raycastTarget = false;
            return t;
        }

        /// <summary>Toont een regel (aangeroepen door SubtitleUI).</summary>
        public void Show(DialogueLine line)
        {
            if (line == null) return;
            bool hasSpeaker = !string.IsNullOrEmpty(line.speakerName);
            _tapeRt.gameObject.SetActive(hasSpeaker);
            if (hasSpeaker)
            {
                _tape.color = style.TapeFor(line.speakerName);
                _speaker.text = line.speakerName.ToUpperInvariant();
            }
            _body.color = style.ink;
            _paper.color = style.paper;
            _typer.Play(line.subtitleText, style.charsPerSecond);
            _tilt = Random.Range(-style.maxTilt, style.maxTilt);
            _settle = 0f;
        }

        private void Update()
        {
            if (_card == null || _settle >= 1f) return;
            _settle = Mathf.Min(1f, _settle + Time.deltaTime * 3.5f);
            float e = 1f - Mathf.Pow(1f - _settle, 3f);
            _card.localScale = Vector3.one * Mathf.Lerp(0.95f, 1f, e);
            _card.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(_tilt * 2.5f, _tilt, e));
        }

        /// <summary>Hoeveel langer regels blijven staan (1 als er geen papieren stijl actief is).</summary>
        public static float ReadingTimeMultiplier => Active != null && Active.style != null ? Active.style.readingTimeMultiplier : 1f;
    }
}
