using Oncologie.IRL;
using UnityEngine;
using UnityEngine.UI;

namespace Oncologie.UI
{
    /// <summary>
    /// "Kijk hier": een papieren kaartje met een pijltje aan de rand van je zicht dat wijst naar iets belangrijks
    /// (de envelop, de klok, een herinnering...). Het verdwijnt vanzelf zodra je ernaar kijkt, en komt terug als je
    /// weer wegkijkt. Eén tegelijk.
    ///
    /// Gebruik: LookHint.Show(doel);  LookHint.Show(doel, 6f) (verdwijnt na 6 s);  LookHint.Hide();
    /// </summary>
    public class LookHint : MonoBehaviour
    {
        private static LookHint _instance;

        [Tooltip("Binnen deze hoek (graden) telt het doel als 'in beeld' en verdwijnt het pijltje.")]
        public float inViewAngle = 24f;
        public float distance = 1.1f;
        public float ringRadius = 0.26f;

        private Transform _target;
        private float _hideAt;
        private CanvasGroup _group;
        private RectTransform _arrow;
        private Text _label;

        public static void Show(Transform target, float seconds = 0f, string label = "kijk")
        {
            var h = Get();
            if (h == null) return;
            h._target = target;
            h._hideAt = seconds > 0f ? Time.time + seconds : float.MaxValue;
            if (h._label != null) h._label.text = label ?? "";
        }

        public static void Hide()
        {
            if (_instance != null) _instance._target = null;
        }

        private static LookHint Get()
        {
            if (_instance != null) return _instance;
            var canvas = WorldUI.CreateCanvas("LookHint", null, new Vector2(240, 300), 0.0005f);
            _instance = canvas.gameObject.AddComponent<LookHint>();
            _instance.Build(canvas);
            return _instance;
        }

        private void Build(Canvas canvas)
        {
            _group = canvas.GetComponent<CanvasGroup>();
            _group.alpha = 0f;
            var style = SubtitleView.Active != null ? SubtitleView.Active.Style : null;
            Color paper = style != null ? style.hintPaper : new Color(1f, 0.93f, 0.58f, 0.97f);
            Color ink = style != null ? style.ink : new Color(0.17f, 0.14f, 0.12f);

            var badge = Img("Kaartje", canvas.transform, PaperSprites.Badge, paper, new Vector2(0.1f, 0.25f), new Vector2(0.9f, 0.92f));
            _arrow = (RectTransform)Img("Pijl", badge.transform, PaperSprites.Chevron, ink, new Vector2(0.18f, 0.18f), new Vector2(0.82f, 0.82f)).transform;
            _label = WorldUI.AddText(canvas.transform, "kijk", 56, new Color(1f, 0.96f, 0.85f), TextAnchor.MiddleCenter, new Vector2(0f, 0f), new Vector2(1f, 0.24f), default, default, FontStyle.Bold);
            var shadow = _label.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
            shadow.effectDistance = new Vector2(2f, -2f);
            WorldUI.MakeOnTop(canvas.transform);
        }

        private static Image Img(string name, Transform parent, Sprite sprite, Color color, Vector2 min, Vector2 max)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = min; rt.anchorMax = max; rt.offsetMin = rt.offsetMax = Vector2.zero;
            var img = go.GetComponent<Image>();
            img.sprite = sprite; img.color = color; img.raycastTarget = false;
            return img;
        }

        private void LateUpdate()
        {
            var cam = WorldUI.MainCamera();
            bool active = _target != null && _target.gameObject.activeInHierarchy && Time.time < _hideAt && cam != null;
            float targetAlpha = 0f;
            if (active)
            {
                Transform c = cam.transform;
                Vector3 to = _target.position - c.position;
                float angle = Vector3.Angle(c.forward, to);
                targetAlpha = angle < inViewAngle ? 0f : 1f;

                Vector3 local = c.InverseTransformDirection(to);
                var dir = new Vector2(local.x, local.y);
                if (local.z < 0f && Mathf.Abs(local.x) < 0.25f * to.magnitude) dir = new Vector2(local.x >= 0f ? 1f : -1f, 0f); // recht achter je: naar opzij wijzen
                if (dir.sqrMagnitude < 1e-6f) dir = Vector2.right;
                dir.Normalize();
                float pulse = 0.02f * Mathf.Sin(Time.time * 5f);
                transform.position = c.position + c.forward * distance + (c.right * dir.x + c.up * dir.y) * (ringRadius + pulse);
                transform.rotation = c.rotation;
                _arrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
            }
            _group.alpha = Mathf.MoveTowards(_group.alpha, targetAlpha, Time.deltaTime * 3f);
        }

        private void OnDestroy() { if (_instance == this) _instance = null; }
    }
}
