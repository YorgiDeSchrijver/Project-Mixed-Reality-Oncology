using System.Collections;
using System.Collections.Generic;
using Oncologie.Dialogue;
using Oncologie.UI;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Oncologie.IRL
{
    /// <summary>
    /// "Doe de test zelf" (tweede kans): samen met Luc de stoelgangtest doen, stap voor stap aan tafel.
    ///  1. de omslag openen  2. het dopje met het staafje eraf  3. in het staal prikken
    ///  4. het staafje terug in het buisje, dicht  5. in de antwoordomslag.
    /// Elke stap: een zin van de verteller (met stem), een "kijk"-pijl en een gloeiende ring onder wat je moet aanraken.
    /// VR: grip/trigger op het voorwerp (XRSimpleInteractable). Desktop: klikken. Na 25 s gaat een stap vanzelf verder.
    /// De voorwerpen zijn eenvoudige vormen; vervang ze later door de modellen van Neon (zelfde namen houden).
    /// </summary>
    public class TestKitActivity : MonoBehaviour
    {
        public float stepTimeout = 25f;

        private Transform _kit, _lid, _tube, _cap, _paper, _envelope;
        private Transform _ring;
        private bool _clicked;

        private static readonly Color White = new Color(0.95f, 0.95f, 0.93f);
        private static readonly Color Green = new Color(0.2f, 0.55f, 0.45f);
        private static readonly Color Blue = new Color(0.2f, 0.42f, 0.85f);
        private static readonly Color Paper = new Color(0.93f, 0.9f, 0.82f);

        /// <summary>Speelt de hele activiteit op tafel en wacht tot ze klaar is.</summary>
        public static IEnumerator Play(MonoBehaviour host, Vector3 tablePoint, Vector3 towardPlayer)
        {
            var go = new GameObject("Stoelgangtest");
            var a = go.AddComponent<TestKitActivity>();
            a.Build(tablePoint, towardPlayer);
            yield return host.StartCoroutine(a.Run());
        }

        // ---------------------------------------------------------------- opbouw

        private static Material Mat(Color c)
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit");
            var m = new Material(sh != null ? sh : Shader.Find("Standard"));
            m.color = c;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.25f);
            return m;
        }

        private static Transform Part(string name, PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Color c, bool collider = false)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            if (!collider) Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = Mat(c);
            return go.transform;
        }

        private void Build(Vector3 tablePoint, Vector3 towardPlayer)
        {
            towardPlayer.y = 0f;
            transform.SetPositionAndRotation(tablePoint, Quaternion.LookRotation(towardPlayer.sqrMagnitude > 1e-4f ? -towardPlayer.normalized : Vector3.forward));

            // De omslag met de kit (dicht)
            _kit = Part("Omslag", PrimitiveType.Cube, transform, new Vector3(0f, 0.015f, 0f), new Vector3(0.24f, 0.03f, 0.15f), White, true);
            Part("Omslag_Band", PrimitiveType.Cube, _kit, new Vector3(0f, 0.51f, 0f), new Vector3(1.01f, 0.05f, 0.25f), Green);
            _lid = new GameObject("Deksel_Scharnier").transform;
            _lid.SetParent(transform, false);
            _lid.localPosition = new Vector3(0f, 0.031f, 0.075f);
            Part("Deksel", PrimitiveType.Cube, _lid, new Vector3(0f, 0f, -0.075f), new Vector3(0.24f, 0.004f, 0.15f), White);

            // Inhoud (verschijnt bij openen)
            _paper = Part("Opvangpapier", PrimitiveType.Cube, transform, new Vector3(-0.2f, 0.002f, -0.02f), new Vector3(0.14f, 0.003f, 0.11f), Paper, true);
            Part("Staal", PrimitiveType.Sphere, _paper, new Vector3(0.05f, 0.6f, 0.05f), new Vector3(0.18f, 0.6f, 0.15f), new Color(0.42f, 0.3f, 0.2f));
            _tube = Part("Buisje", PrimitiveType.Cylinder, transform, new Vector3(0.18f, 0.045f, -0.03f), new Vector3(0.018f, 0.045f, 0.018f), White, true);
            Part("Etiket", PrimitiveType.Cylinder, _tube, new Vector3(0f, -0.1f, 0f), new Vector3(1.05f, 0.45f, 1.05f), new Color(0.98f, 0.98f, 0.75f));
            _cap = Part("Dopje", PrimitiveType.Cylinder, transform, new Vector3(0.18f, 0.1f, -0.03f), new Vector3(0.022f, 0.012f, 0.022f), Blue, true);
            Part("Staafje", PrimitiveType.Cylinder, _cap, new Vector3(0f, -2.6f, 0f), new Vector3(0.18f, 2.4f, 0.18f), Blue);
            _envelope = Part("Antwoordomslag", PrimitiveType.Cube, transform, new Vector3(0.02f, 0.003f, 0.14f), new Vector3(0.2f, 0.005f, 0.12f), White, true);
            Part("Omslag_Venster", PrimitiveType.Cube, _envelope, new Vector3(0.15f, 0.6f, 0f), new Vector3(0.4f, 0.2f, 0.3f), new Color(0.82f, 0.88f, 0.92f));
            foreach (var t in new[] { _paper, _tube, _cap, _envelope }) t.gameObject.SetActive(false);

            // Gloeiende ring onder wat je moet aanraken
            var ring = new GameObject("Doelring");
            ring.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Ring(0.085f, 0.1f, 40);
            ring.AddComponent<MeshRenderer>().sharedMaterial = WorldUI.Unlit(new Color(1f, 0.8f, 0.35f), false, true);
            _ring = ring.transform;
            _ring.SetParent(transform, false);
            _ring.gameObject.SetActive(false);
        }

        // ---------------------------------------------------------------- verloop

        private IEnumerator Run()
        {
            yield return Step(_kit, "Test_1", "open de omslag");
            yield return Rotate(_lid, new Vector3(-110f, 0f, 0f), 0.6f);
            foreach (var t in new[] { _paper, _tube, _cap, _envelope }) { t.gameObject.SetActive(true); StartCoroutine(PopIn(t)); }
            yield return new WaitForSeconds(0.6f);

            yield return Step(_cap, "Test_2", "dopje eraf");
            yield return Move(_cap, _cap.localPosition + new Vector3(0f, 0.12f, 0f), 0.5f);

            yield return Step(_paper, "Test_3", "prik in het staal");
            Vector3 above = _paper.localPosition + new Vector3(0.01f, 0.13f, 0f);
            yield return Move(_cap, above, 0.5f);
            for (int i = 0; i < 3; i++)
            {
                yield return Move(_cap, above + new Vector3(0.012f * (i - 1), -0.06f, 0.01f * (i - 1)), 0.18f);
                yield return Move(_cap, above, 0.18f);
            }

            yield return Step(_tube, "Test_4", "terug in het buisje");
            yield return Move(_cap, _tube.localPosition + new Vector3(0f, 0.17f, 0f), 0.4f);
            yield return Move(_cap, _tube.localPosition + new Vector3(0f, 0.055f, 0f), 0.35f);
            Click();

            yield return Step(_envelope, "Test_5", "in de antwoordomslag");
            yield return Move(_cap, _envelope.localPosition + new Vector3(0f, 0.06f, 0f), 0.4f);
            _tube.SetParent(_cap, true);
            yield return Move(_cap, _envelope.localPosition + new Vector3(0f, 0.012f, 0f), 0.3f);
            _cap.gameObject.SetActive(false);
            _envelope.localScale += new Vector3(0f, 0.008f, 0f);
            Oncologie.Timeline.Fx.Burst(_envelope.position + Vector3.up * 0.05f, 40, new Color(1f, 0.85f, 0.45f), 0.6f, 0.012f, -0.02f, 0.05f, 1.2f);

            yield return Say("Test_Klaar");
            LookHint.Hide();
        }

        private IEnumerator Step(Transform target, string sequence, string hint)
        {
            _clicked = false;
            // eerst de VR-interactable, dan ClickableObject (die koppelt zich in Awake aan de interactable)
            if (target.gameObject.GetComponent<XRSimpleInteractable>() == null) target.gameObject.AddComponent<XRSimpleInteractable>();
            var clickable = target.gameObject.GetComponent<ClickableObject>();
            if (clickable == null) clickable = target.gameObject.AddComponent<ClickableObject>();
            clickable.hint = hint;
            clickable.onClicked.RemoveAllListeners();
            clickable.onClicked.AddListener(() => _clicked = true);
            clickable.SetClickable(true);

            _ring.gameObject.SetActive(true);
            _ring.localPosition = new Vector3(target.localPosition.x, 0.004f, target.localPosition.z);
            LookHint.Show(target, 0f, hint);
            if (DialogueManager.Instance != null) DialogueManager.Instance.PlaySequence(sequence);

            float t = 0f;
            while (!_clicked && t < stepTimeout)
            {
                t += Time.deltaTime;
                _ring.localScale = Vector3.one * (1f + 0.12f * Mathf.Sin(Time.time * 5f));
                yield return null;
            }
            clickable.SetClickable(false);
            _ring.gameObject.SetActive(false);
            LookHint.Hide();
            Click();
        }

        private static IEnumerator Say(string sequence)
        {
            var dm = DialogueManager.Instance;
            if (dm == null) yield break;
            bool done = false;
            dm.PlaySequence(sequence, () => done = true);
            float t = 0f;
            while (!done && t < 15f) { t += Time.deltaTime; yield return null; }
        }

        private void Click()
        {
            var src = gameObject.GetComponent<AudioSource>();
            if (src == null) { src = gameObject.AddComponent<AudioSource>(); src.spatialBlend = 1f; src.minDistance = 0.3f; src.maxDistance = 5f; }
            src.PlayOneShot(Oncologie.Timeline.Synth.CreateClip(Oncologie.Timeline.Synth.Sound.Pop), 0.35f);
        }

        private static IEnumerator Move(Transform t, Vector3 to, float duration)
        {
            Vector3 from = t.localPosition;
            float e = 0f;
            while (e < duration) { e += Time.deltaTime; t.localPosition = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, e / duration)); yield return null; }
            t.localPosition = to;
        }

        private static IEnumerator Rotate(Transform t, Vector3 euler, float duration)
        {
            Quaternion from = t.localRotation, to = Quaternion.Euler(euler);
            float e = 0f;
            while (e < duration) { e += Time.deltaTime; t.localRotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0f, 1f, e / duration)); yield return null; }
            t.localRotation = to;
        }

        private static IEnumerator PopIn(Transform t)
        {
            Vector3 s = t.localScale;
            float e = 0f;
            while (e < 0.35f) { e += Time.deltaTime; t.localScale = s * Mathf.SmoothStep(0.2f, 1f, e / 0.35f); yield return null; }
            t.localScale = s;
        }
    }
}
