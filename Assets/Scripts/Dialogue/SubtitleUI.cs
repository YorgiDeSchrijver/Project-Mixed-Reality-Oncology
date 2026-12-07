using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Oncologie.Dialogue
{
    /// <summary>
    /// Verzorgt de weergave van ondertitels en dialoog in zowel Desktop als VR mode.
    /// Ondersteunt sprekernamen met aangepaste kleuren, fade-in/out en achtergrondcontrast.
    /// </summary>
    public class SubtitleUI : MonoBehaviour
    {
        public static SubtitleUI Instance { get; private set; }

        [Header("UI Elementen")]
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private Text speakerLabel;
        [SerializeField] private Text dialogueBodyText;
        [SerializeField] private Image backgroundPanel;

        [Header("Animatie")]
        [SerializeField] private float fadeDuration = 0.25f;

        private Coroutine _fadeCoroutine;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
            if (canvasGroup != null) canvasGroup.alpha = 0f;

            EnsurePaperView();
        }

        /// <summary>
        /// Overal dezelfde (papieren) ondertitel als in de keuken: scènes zonder SubtitleView op het canvas
        /// (bv. de darm-scènes) krijgen er automatisch een met de standaardstijl.
        /// </summary>
        private void EnsurePaperView()
        {
            if (GetComponentInParent<Oncologie.UI.SubtitleView>(true) != null) return;
            var canvas = GetComponentInParent<Canvas>(true);
            var host = canvas != null ? canvas.rootCanvas.gameObject : gameObject;

            // Zelfde maat en plaats als het keuken-canvas (IRL_Kitchen), zodat het papiertje er identiek uitziet
            host.transform.localScale = Vector3.one * KitchenCanvasScale;
            var panel = host.transform.Find("Subtitle_Panel") as RectTransform;
            if (panel != null)
            {
                panel.anchorMin = KitchenPanelMin;
                panel.anchorMax = KitchenPanelMax;
            }
            var follower = host.GetComponent<VRSubtitleFollower>();
            if (follower != null) follower.SetPlacement(KitchenDistance, KitchenHeightBelowEyes);

            host.AddComponent<Oncologie.UI.SubtitleView>();
        }

        // Waarden van het Dialogue_Canvas in IRL_Kitchen
        private const float KitchenCanvasScale = 0.0018f;
        private static readonly Vector2 KitchenPanelMin = new Vector2(0.15f, 0.04f);
        private static readonly Vector2 KitchenPanelMax = new Vector2(0.85f, 0.16f);
        private const float KitchenDistance = 1.75f;
        private const float KitchenHeightBelowEyes = -0.66f;

        public void DisplayLine(DialogueLine line)
        {
            if (line == null) return;

            // Papieren stijl (SubtitleView op het canvas)? Die tekent de regel; anders de oorspronkelijke weergave.
            var view = GetComponentInParent<Oncologie.UI.SubtitleView>();
            if (view != null)
            {
                view.Show(line);
                FadeToAlpha(1f);
                return;
            }

            if (speakerLabel != null)
            {
                speakerLabel.text = line.speakerName;
                speakerLabel.color = line.speakerColor;
            }

            if (dialogueBodyText != null)
            {
                dialogueBodyText.text = line.subtitleText;
            }

            FadeToAlpha(1f);
        }

        public void ClearSubtitle()
        {
            FadeToAlpha(0f);
        }

        private void FadeToAlpha(float targetAlpha)
        {
            if (_fadeCoroutine != null) StopCoroutine(_fadeCoroutine);
            _fadeCoroutine = StartCoroutine(FadeRoutine(targetAlpha));
        }

        private IEnumerator FadeRoutine(float targetAlpha)
        {
            if (canvasGroup == null) yield break;

            float startAlpha = canvasGroup.alpha;
            float elapsed = 0f;

            while (elapsed < fadeDuration)
            {
                elapsed += Time.deltaTime;
                canvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, elapsed / fadeDuration);
                yield return null;
            }

            canvasGroup.alpha = targetAlpha;
        }
    }
}
