using System.Collections;
using System.Collections.Generic;
using Oncologie.Core;
using Oncologie.Dialogue;
using UnityEngine;

namespace Oncologie.IRL
{
    /// <summary>
    /// "Uit de darm": de omgekeerde versie van de overgang naar de darm (ColonTransition), zodat duidelijk is dat
    /// je de darm VERLAAT en terug in de echte keuken staat. Zelfde beeldtaal als op de heenweg, maar achterstevoren:
    ///  1. zwart + titelkaart "Terug naar buiten";
    ///  2. je zit nog in het oranje kanaal (de darm van de scan), die krimpt weg tot een kleine scan van Luc;
    ///  3. de keuken komt (gedimd) terug rond die scan, de poliep licht nog even op;
    ///  4. een scanlijn loopt van zijn hoofd naar zijn voeten: de scan wordt weer de echte Luc, het licht gaat aan.
    ///
    /// LOS GEKOPPELD, zodat het makkelijk te vervangen of uit te zetten is:
    ///  - SceneFlow roept RequestNext() aan op het einde van de darm (1 regel);
    ///  - KitchenTimelapse roept PlayIfPending() aan voor de tijdsprong begint (1 regel);
    ///  - Enabled = false (of dit bestand + die 2 regels weghalen) → terug naar de gewone fade.
    /// Alle teksten en tijden staan hieronder bij elkaar.
    /// </summary>
    public class ColonExitTransition : MonoBehaviour
    {
        /// <summary>Hoofdschakelaar. Uit = de oude zwarte fade blijft.</summary>
        public static bool Enabled = true;

        // ---------------- Teksten (verteller) ----------------
        public static string TitleText = "Terug naar buiten";
        public static string TitleSub = "Je verlaat de darm van Luc.";
        public static string LineZoomOut = "Je wordt weer groter. We verlaten de darm van Luc.";
        public static string LineBack = "Weer gewoon de keuken. Vanbuiten zie je niets: Luc voelt zich kerngezond.";
        public static string LinePolyp = "Maar de poliep zit er nog. En ze groeit, stilletjes.";

        // ---------------- Tijden (seconden) ----------------
        public static float TitleHold = 2.4f;
        public static float ZoomOutTime = 7f;
        public static float ScanBackTime = 2.6f;

        private static readonly Color NarratorColor = new Color(1f, 0.82f, 0.35f);
        private static bool _pending;

        /// <summary>Vraag de overgang aan voor de volgende scène (aangeroepen door SceneFlow op het einde van de darm).</summary>
        public static void RequestNext() => _pending = Enabled;

        /// <summary>
        /// Speelt de overgang als ze aangevraagd werd; anders gebeurt er niets (bv. de scène los getest of de tweede kans).
        /// Verwacht een zwart scherm bij de start en laat de keuken volledig verlicht en zichtbaar achter.
        /// </summary>
        public static IEnumerator PlayIfPending(ExperienceFlowManager flow)
        {
            if (!_pending || !Enabled || flow == null || flow.luc == null) { _pending = false; yield break; }
            _pending = false;
            var runner = new GameObject("[ColonExitTransition]").AddComponent<ColonExitTransition>();
            yield return runner.Run(flow);
            Destroy(runner.gameObject);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _pending = false;

        // =====================================================================

        private readonly List<(Light light, float intensity)> _lights = new List<(Light, float)>();
        private readonly List<Renderer> _hidden = new List<Renderer>();
        private Color _ambSky, _ambEq, _ambGround;
        private float _ambIntensity, _reflection, _skyExposure = -1f;
        private Material _sky;

        private IEnumerator Run(ExperienceFlowManager flow)
        {
            var cam = WorldUI.MainCamera();
            if (cam == null) yield break;
            var luc = flow.luc;
            Transform feet = flow.transition != null && flow.transition.lucFeet != null ? flow.transition.lucFeet : luc.transform;
            PlayerRigSelector.SetMovementLocked(true);
            CaptureLighting();
            ApplyDim(0f);

            // De scan van Luc (zelfde als op de heenweg), meteen volledig getekend
            var holo = AnatomyHologram.Create(feet, luc, cam.transform.position);
            holo.SetColonDraw(1f);
            holo.SetLabels(0f, 0f);
            holo.SetBodyAlpha(0f);
            luc.SetVisible(false);
            HideWorld(holo.transform, cam.transform);

            // 1. Titelkaart in het zwart
            yield return ScreenFader.Instance.ShowTitle(TitleText, TitleSub, TitleHold);

            // 2. In het kanaal, dat wegkrimpt
            Quaternion stand = holo.RotationFacing(cam.transform.position);
            PoseZoom(holo, cam.transform, stand, feet.position, 1f);
            StartCoroutine(ScreenFader.Instance.Fade(0f, 1.5f, Color.black));
            if (AudioManager.Instance != null) AudioManager.Instance.PlayWhoosh();
            Coroutine say = StartCoroutine(Say(LineZoomOut, 4.5f));
            float t = 0f;
            bool worldBack = false;
            while (t < ZoomOutTime)
            {
                t += Time.deltaTime;
                float k = 1f - Mathf.Clamp01(t / ZoomOutTime); // 1 = in de darm, 0 = scan op Luc's plek
                PoseZoom(holo, cam.transform, stand, feet.position, k);
                holo.SetBodyAlpha(1f - Mathf.Clamp01(k * 2f));
                if (!worldBack && k < 0.18f)
                {
                    // De scan is weer mensgroot: de (nog donkere) keuken verschijnt eromheen
                    worldBack = true;
                    ShowWorld(luc);
                    StartCoroutine(Dim(0.25f, 2f));
                }
                yield return null;
            }
            if (!worldBack) { ShowWorld(luc); StartCoroutine(Dim(0.25f, 2f)); }
            PoseZoom(holo, cam.transform, stand, feet.position, 0f);
            yield return say;

            // 3. Terug in de keuken, de poliep zit er nog
            VRSubtitleFollower.SetFocus(holo.transform, 1.8f);
            yield return Say(LineBack, 5f);
            holo.SetMarker(true);
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySnareSnip();
            yield return Say(LinePolyp, 4.5f);
            VRSubtitleFollower.ClearFocus();

            // 4. Scanlijn van hoofd naar voeten: de scan wordt weer Luc, het licht gaat aan
            holo.SetMarker(false);
            StartCoroutine(Dim(1f, ScanBackTime + 0.5f));
            float top = feet.position.y + 2f, bottom = feet.position.y - 0.1f;
            bool lucShown = false;
            t = 0f;
            while (t < ScanBackTime)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / ScanBackTime);
                holo.SetScan(Mathf.Lerp(top, bottom, k));
                holo.SetOverallAlpha(1f - Mathf.SmoothStep(0f, 1f, k));
                if (!lucShown && k > 0.4f) { lucShown = true; luc.SetVisible(true); }
                yield return null;
            }
            luc.SetVisible(true);
            Destroy(holo.gameObject);
            yield return new WaitForSeconds(0.6f);
            ApplyDim(1f);
            PlayerRigSelector.SetMovementLocked(false);
        }

        /// <summary>
        /// Exact de omgekeerde stand van ColonTransition.Zoom: k = 1 → de scan is 70× groot en je zit in de darm,
        /// k = 0 → mensgrote scan op Luc's plek, naar de speler gedraaid.
        /// </summary>
        private static void PoseZoom(AnatomyHologram holo, Transform cam, Quaternion stand, Vector3 feetPos, float k)
        {
            const float startScale = 70f;
            float e = k * k * (3f - 2f * k);
            float s = Mathf.Exp(Mathf.Log(startScale) * Mathf.Pow(k, 1.6f));
            Transform root = holo.transform;

            Vector3 tangentWorld = stand * AnatomyHologram.AimTangentLocal;
            Quaternion align = Quaternion.FromToRotation(tangentWorld, cam.forward) * stand;
            root.rotation = Quaternion.Slerp(stand, align, e);
            root.localScale = Vector3.one * s;

            Vector3 aimEnd = feetPos + stand * AnatomyHologram.AimLocal;
            Vector3 inside = cam.position + cam.forward * 0.05f;
            Vector3 aimWorld = Vector3.Lerp(aimEnd, inside, e);
            root.position = aimWorld - root.rotation * (AnatomyHologram.AimLocal * s);
        }

        // ---------------- Wereld verbergen / tonen ----------------

        private void HideWorld(Transform hologram, Transform camera)
        {
            _hidden.Clear();
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
            {
                if (!r.enabled || r.transform.IsChildOf(hologram) || r.transform.IsChildOf(camera)) continue;
                r.enabled = false;
                _hidden.Add(r);
            }
        }

        private void ShowWorld(LucCharacter luc)
        {
            foreach (var r in _hidden)
                if (r != null && !r.transform.IsChildOf(luc.transform)) r.enabled = true; // Luc komt pas terug na de scanlijn
            _hidden.Clear();
        }

        // ---------------- Licht ----------------

        private void CaptureLighting()
        {
            _lights.Clear();
            foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Exclude)) _lights.Add((l, l.intensity));
            _ambSky = RenderSettings.ambientSkyColor;
            _ambEq = RenderSettings.ambientEquatorColor;
            _ambGround = RenderSettings.ambientGroundColor;
            _ambIntensity = RenderSettings.ambientIntensity;
            _reflection = RenderSettings.reflectionIntensity;
            _sky = RenderSettings.skybox;
            if (_sky != null && _sky.HasProperty("_Exposure")) _skyExposure = _sky.GetFloat("_Exposure");
        }

        private float _dim = 1f;

        private IEnumerator Dim(float to, float duration)
        {
            float from = _dim, t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                ApplyDim(Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / duration)));
                yield return null;
            }
            ApplyDim(to);
        }

        private void ApplyDim(float k)
        {
            _dim = k;
            CandleSet.Dim = k;
            foreach (var (light, intensity) in _lights) if (light != null) light.intensity = intensity * k;
            RenderSettings.ambientSkyColor = _ambSky * k;
            RenderSettings.ambientEquatorColor = _ambEq * k;
            RenderSettings.ambientGroundColor = _ambGround * k;
            RenderSettings.ambientIntensity = _ambIntensity * k;
            RenderSettings.reflectionIntensity = _reflection * k;
            if (_sky != null && _skyExposure >= 0f) _sky.SetFloat("_Exposure", _skyExposure * k);
        }

        private void OnDestroy()
        {
            // Nooit een gedimde keuken of een asset met aangepaste exposure achterlaten (ook niet bij afbreken)
            if (_dim < 1f) ApplyDim(1f);
            foreach (var r in _hidden) if (r != null) r.enabled = true;
            VRSubtitleFollower.ClearFocus();
        }

        private static IEnumerator Say(string text, float seconds)
        {
            if (DialogueManager.Instance != null)
                DialogueManager.Instance.PlaySingleLine(new DialogueLine("Verteller", NarratorColor, text, seconds - 0.4f) { pauseAfter = 0.2f });
            yield return new WaitForSeconds(Mathf.Max(seconds, VoiceLibrary.Length("Verteller", text) + 0.6f));
        }
    }
}
