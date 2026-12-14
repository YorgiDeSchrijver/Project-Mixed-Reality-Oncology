using UnityEngine;

namespace Oncologie.IRL
{
    /// <summary>Aansteker: zolang je hem vasthoudt brandt het vlammetje; houd het bij een kaarsje om het aan te steken.</summary>
    public class LighterItem : InteractableItem
    {
        public Transform flameTip;
        public GameObject flame;
        public CandleSet candles;
        public Highlighter highlighter;
        [Tooltip("Hoe dicht de vlam bij de lont moet (m). Ruim gekozen voor beginners.")]
        public float igniteRadius = 0.09f;
        [Tooltip("In VR (geen muis-precisie, trillende handen) mag het nog ruimer.")]
        public float vrIgniteRadius = 0.15f;

        protected override void Awake()
        {
            base.Awake();
            // VR: rechtop in je vuist, licht naar voren gekanteld zodat het vlammetje natuurlijk bij de lontjes komt.
            vrHoldOffset = new Vector3(0f, 0.01f, 0.06f);
            vrHoldEuler = new Vector3(32f, 0f, 0f);
            returnHomeWhenReleased = true; // als de kaarsjes branden, gaat de aansteker vanzelf terug op tafel
            if (flame != null) flame.SetActive(false);
        }

        protected override void OnGrab()
        {
            if (flame != null) flame.SetActive(true);
            if (highlighter != null) highlighter.Set(false);
        }

        protected override void OnRelease()
        {
            if (flame != null) flame.SetActive(false);
        }

        public void ShowHint(bool on)
        {
            if (highlighter != null) highlighter.Set(on && !IsHeld);
        }

        private void Update()
        {
            if (!IsHeld || candles == null || flameTip == null) return;
            candles.TryIgnite(flameTip.position, PlayerRigSelector.IsVR ? Mathf.Max(igniteRadius, vrIgniteRadius) : igniteRadius);
        }
    }
}
