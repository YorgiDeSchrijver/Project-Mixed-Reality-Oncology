using Oncologie.IRL;
using UnityEngine;
using UnityEngine.UI;

namespace Oncologie.UI
{
    /// <summary>
    /// Het slotkaartje na het goede einde: de echte feiten over het bevolkingsonderzoek dikkedarmkanker,
    /// in de papieren stijl van de ondertitels. Hangt in de wereld, recht voor de speler.
    /// Pas de tekst aan in de Inspector-velden of hieronder (bron: vlaanderen.be / bevolkingsonderzoek).
    /// </summary>
    public class EndCard : MonoBehaviour
    {
        public string title = "Het bevolkingsonderzoek dikkedarmkanker";
        [TextArea(4, 10)]
        public string body =
            "•  Gratis\n" +
            "•  Voor iedereen van 50 tot 74 jaar\n" +
            "•  Om de twee jaar krijg je een envelop thuis\n" +
            "•  De test doe je zelf, thuis, in een paar minuten\n" +
            "•  De test vindt bloed dat je zelf niet ziet: vaak nog vóór je iets voelt";
        public string footer = "Info: dikkedarmkanker.bevolkingsonderzoek.be  ·  gratis nummer 0800 60 160";
        public string question = "Ligt jouw envelop ook nog ergens?";

        private CanvasGroup _group;

        /// <summary>Toont het kaartje op <paramref name="distance"/> m recht voor de camera, op ooghoogte.</summary>
        public static EndCard Show(Transform camera, float distance = 1.15f)
        {
            var go = new GameObject("Slotkaart");
            var card = go.AddComponent<EndCard>();
            Vector3 fwd = camera.forward; fwd.y = 0f;
            fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;
            // dichtbij (vóór de hanglamp boven de tafel) en iets onder ooghoogte (de hint hangt bovenaan in beeld)
            go.transform.SetPositionAndRotation(camera.position + fwd * distance + Vector3.down * 0.2f, Quaternion.LookRotation(fwd));
            card.Build();
            return card;
        }

        private void Build()
        {
            var style = SubtitleView.Active != null ? SubtitleView.Active.Style : SubtitleStyle.CreateDefault();
            var canvas = WorldUI.CreateCanvas("Kaart", transform, new Vector2(1000, 760), 0.0008f);
            _group = canvas.GetComponent<CanvasGroup>();
            _group.alpha = 0f;

            var paper = WorldUI.AddPanel(canvas.transform, style.paper, Vector2.zero, Vector2.one);
            paper.sprite = PaperSprites.Paper; paper.type = Image.Type.Sliced;
            var tape = WorldUI.AddPanel(canvas.transform, style.TapeFor("Verteller"), new Vector2(0.36f, 0.93f), new Vector2(0.64f, 1.04f));
            tape.sprite = PaperSprites.Tape; tape.type = Image.Type.Sliced;
            tape.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -2f);

            WorldUI.AddText(canvas.transform, title, 52, style.ink, TextAnchor.MiddleCenter, new Vector2(0.06f, 0.76f), new Vector2(0.94f, 0.9f), default, default, FontStyle.Bold);
            WorldUI.AddText(canvas.transform, body, 38, style.ink, TextAnchor.UpperLeft, new Vector2(0.09f, 0.3f), new Vector2(0.94f, 0.74f));
            WorldUI.AddText(canvas.transform, question, 44, new Color(0.62f, 0.2f, 0.15f), TextAnchor.MiddleCenter, new Vector2(0.06f, 0.15f), new Vector2(0.94f, 0.28f), default, default, FontStyle.Bold);
            WorldUI.AddText(canvas.transform, footer, 28, style.ink * 0.85f, TextAnchor.MiddleCenter, new Vector2(0.06f, 0.04f), new Vector2(0.94f, 0.14f));
        }

        private void Update()
        {
            if (_group != null && _group.alpha < 1f) _group.alpha = Mathf.MoveTowards(_group.alpha, 1f, Time.deltaTime * 0.8f);
        }
    }
}
