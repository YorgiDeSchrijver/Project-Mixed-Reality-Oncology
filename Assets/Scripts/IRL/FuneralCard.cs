using UnityEngine;
using UnityEngine.UI;

namespace Oncologie.IRL
{
    /// <summary>
    /// Een rouwkaartje naast dat van Marc (zelfde grootte, stand en richting).
    /// Gebruikt in het slechte einde: Luc's kaartje komt naast dat van zijn voetbalvriend te staan.
    /// </summary>
    public static class FuneralCard
    {
        /// <param name="marcCard">Het bestaande rouwkaartje van Marc.</param>
        /// <param name="sideOffset">Afstand opzij (langs de lokale rechterkant van Marc's kaartje).</param>
        public static CanvasGroup Spawn(Transform marcCard, string name, string years, float sideOffset = 0.15f)
        {
            if (marcCard == null) return null;
            var r = marcCard.GetComponentInChildren<Renderer>();
            float h = r != null ? Mathf.Max(0.12f, r.bounds.size.y) : 0.18f;
            float w = h * (2f / 3f);
            const float ppm = 2000f; // pixels per meter

            var canvas = WorldUI.CreateCanvas("Rouwkaart_" + name, null, new Vector2(w * ppm, h * ppm), 1f / ppm);
            canvas.transform.SetPositionAndRotation(
                (r != null ? r.bounds.center : marcCard.position) + marcCard.right * sideOffset,
                marcCard.rotation);
            // iets naar voren, zodat het niet in de muur/stand verdwijnt
            canvas.transform.position -= canvas.transform.forward * 0.004f;

            WorldUI.AddPanel(canvas.transform, new Color(0.95f, 0.93f, 0.88f, 1f), Vector2.zero, Vector2.one);
            WorldUI.AddPanel(canvas.transform, new Color(0.15f, 0.15f, 0.15f, 1f), new Vector2(0.06f, 0.04f), new Vector2(0.94f, 0.96f));
            WorldUI.AddPanel(canvas.transform, new Color(0.95f, 0.93f, 0.88f, 1f), new Vector2(0.075f, 0.055f), new Vector2(0.925f, 0.945f));
            var t1 = WorldUI.AddText(canvas.transform, "In liefdevolle\nherinnering", 18, new Color(0.25f, 0.25f, 0.25f), TextAnchor.MiddleCenter, new Vector2(0f, 0.6f), new Vector2(1f, 0.85f));
            t1.fontStyle = FontStyle.Italic;
            WorldUI.AddText(canvas.transform, name, 44, new Color(0.12f, 0.12f, 0.12f), TextAnchor.MiddleCenter, new Vector2(0f, 0.33f), new Vector2(1f, 0.58f), default, default, FontStyle.Bold);
            WorldUI.AddText(canvas.transform, years, 16, new Color(0.3f, 0.3f, 0.3f), TextAnchor.MiddleCenter, new Vector2(0f, 0.15f), new Vector2(1f, 0.3f));
            var g = canvas.GetComponent<CanvasGroup>();
            g.alpha = 1f;
            return g;
        }

        /// <summary>Een brandende rouwkaars voor het kaartje (kaarsje, vlammetje en een warm lichtje dat flakkert).</summary>
        public static Light AddCandle(CanvasGroup card, Transform marcCard)
        {
            if (card == null) return null;
            var r = marcCard != null ? marcCard.GetComponentInChildren<Renderer>() : null;
            float baseY = r != null ? r.bounds.min.y : card.transform.position.y - 0.09f;
            // vóór het kaartje = tegen de kijkrichting van het canvas in
            Vector3 front = -card.transform.forward;
            Vector3 p = card.transform.position + front * 0.09f - card.transform.right * 0.02f;
            p.y = baseY;

            var candle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.Destroy(candle.GetComponent<Collider>());
            candle.name = "Rouwkaars";
            candle.transform.position = p + Vector3.up * 0.04f;
            candle.transform.localScale = new Vector3(0.045f, 0.04f, 0.045f);
            candle.GetComponent<Renderer>().sharedMaterial = WorldUI.Unlit(new Color(0.93f, 0.9f, 0.82f), false);

            var flame = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.Destroy(flame.GetComponent<Collider>());
            flame.name = "Vlammetje";
            flame.transform.SetParent(candle.transform, true);
            flame.transform.position = p + Vector3.up * 0.1f;
            flame.transform.localScale = new Vector3(0.016f, 0.03f, 0.016f) * 1f;
            flame.transform.localScale = new Vector3(0.016f / 0.045f, 0.03f / 0.04f, 0.016f / 0.045f);
            flame.GetComponent<Renderer>().sharedMaterial = WorldUI.Unlit(new Color(1f, 0.72f, 0.3f), false);
            flame.AddComponent<CandleFlicker>();

            var lightGo = new GameObject("Licht_Rouwkaars");
            lightGo.transform.SetParent(candle.transform, true);
            lightGo.transform.position = p + Vector3.up * 0.14f + front * 0.04f;
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point; l.range = 1.6f; l.color = new Color(1f, 0.7f, 0.4f); l.intensity = 2.2f;
            lightGo.AddComponent<CandleFlicker>();
            return l;
        }
    }

    /// <summary>Laat een vlammetje (schaal) of een lichtje (intensiteit) zacht flakkeren.</summary>
    public class CandleFlicker : MonoBehaviour
    {
        private Vector3 _s0;
        private Light _l;
        private float _seed;

        private void Awake() { _s0 = transform.localScale; _l = GetComponent<Light>(); _seed = Random.value * 10f; }

        private void Update()
        {
            float n = Mathf.PerlinNoise(Time.time * 6f, _seed);
            if (_l != null) { if (_l.intensity > 0.05f) _l.intensity = Mathf.Lerp(1.7f, 2.4f, n); }
            else transform.localScale = new Vector3(_s0.x, _s0.y * Mathf.Lerp(0.85f, 1.15f, n), _s0.z);
        }
    }
}
