using UnityEngine;
using UnityEngine.UI;

namespace Oncologie.UI
{
    /// <summary>
    /// "Typt" de tekst van een Text-component letter per letter. De rest van de zin staat er al (onzichtbaar),
    /// zodat de opmaak en lettergrootte niet verspringen terwijl de zin verschijnt.
    /// </summary>
    [RequireComponent(typeof(Text))]
    public class Typewriter : MonoBehaviour
    {
        private Text _text;
        private string _full;
        private float _shown;
        private float _cps;

        public bool Done => _full == null || _shown >= _full.Length;

        private void Awake() { _text = GetComponent<Text>(); }

        public void Play(string text, float charsPerSecond)
        {
            if (_text == null) _text = GetComponent<Text>();
            _full = text ?? "";
            _cps = charsPerSecond;
            _shown = charsPerSecond <= 0f ? _full.Length : 0f;
            Render();
        }

        public void Finish() { if (_full != null) { _shown = _full.Length; Render(); } }

        private void Update()
        {
            if (_full == null || _shown >= _full.Length) return;
            _shown += Time.deltaTime * _cps;
            Render();
        }

        private void Render()
        {
            int n = Mathf.Clamp(Mathf.FloorToInt(_shown), 0, _full.Length);
            _text.text = n >= _full.Length ? _full : _full.Substring(0, n) + "<color=#00000000>" + _full.Substring(n) + "</color>";
        }
    }
}
