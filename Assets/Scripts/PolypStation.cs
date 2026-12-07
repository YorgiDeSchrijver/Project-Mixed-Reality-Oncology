using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Eén station langs de darm met een poliep in één van de 4 stages.
/// Doet vier dingen:
///  1. toont het model alleen als de speler dichtbij is (zuinig op de Quest),
///  2. vuurt events af als je nadert, aankomt en eraan blijft kijken,
///  3. speelt (optioneel) de uitleg af: audio en/of ondertitel,
///  4. omlijnt de poliep waar de speler nu naartoe moet (de eerstvolgende die nog niet bekeken is) met een
///     gloeiende rand, ook zichtbaar door de darmwand heen. De rand klopt sneller en feller terwijl je kijkt
///     en dooft uit zodra het moment start; dan gaat hij over naar de volgende poliep.
/// Wordt meestal automatisch aangemaakt door PolypStations.
/// </summary>
public class PolypStation : MonoBehaviour
{
    public enum PlayInfoOn { Never, Arrive, Inspected }

    [Header("Koppeling")]
    [Range(1, 4)] public int stage = 1;
    public ColonPathRider rider;
    [Tooltip("Punt op de middellijn van de darm bij dit station")]
    public Transform pathAnchor;
    [Tooltip("Het poliepmodel (wordt verborgen als de speler ver weg is)")]
    public Transform modelRoot;

    [Header("Afstanden (meter langs het pad)")]
    [Tooltip("Binnen deze afstand is het model zichtbaar")]
    public float showDistance = 20f;
    public float approachDistance = 8f;
    public float arriveDistance = 3f;
    [Tooltip("Events mogen opnieuw afgaan als de speler weggaat en terugkomt")]
    public bool repeatable = true;

    [Header("Kijken")]
    [Tooltip("De speler moet echt naar de poliep kijken voor de uitleg start")]
    public bool requireGaze = true;
    public float gazeAngle = 25f;
    public float gazeSeconds = 1.5f;

    [Header("Uitleg")]
    public PlayInfoOn playInfoOn = PlayInfoOn.Inspected;
    public AudioSource voice;
    public AudioClip infoClip;
    [TextArea(2, 5)] public string infoText;
    [Tooltip("Krijgt de infoText mee, bv. koppelen aan TMP_Text.SetText")]
    public UnityEvent<string> onInfoText;

    [Header("Omlijning (lokt de blik)")]
    [Tooltip("Gloeiende rand rond de poliep waar de speler naartoe moet, ook door de wand zichtbaar")]
    public bool glow = true;
    public Color glowColor = new Color(1f, 0.78f, 0.4f, 1f);
    [Tooltip("Dikte van de rand per meter afstand (blijft zo op elke afstand even dik)")]
    public float glowThickness = 0.006f;

    [Header("Events")]
    public UnityEvent onApproach;
    public UnityEvent onArrive;
    public UnityEvent onInspected;
    public UnityEvent onLeave;

    float stationDistance;
    bool distanceKnown;
    bool approached, arrived, inspected;
    bool everInspected;          // na de eerste keer bekijken gloeit hij niet meer
    float gazeTimer;
    Vector3 gazeLocal;
    readonly System.Collections.Generic.List<GameObject> outline = new System.Collections.Generic.List<GameObject>();
    Material outlineMaterial;
    float outlineFade;
    static Material outlineMask;   // gedeeld: tekent niets, markeert alleen de vorm
    static readonly System.Collections.Generic.List<PolypStation> all = new System.Collections.Generic.List<PolypStation>();
    static readonly int ColorId = Shader.PropertyToID("_Color");
    static readonly int ThicknessId = Shader.PropertyToID("_Thickness");

    /// <summary>Zolang dit waar is (bv. in de abstracte wereld van het poliep-moment) is er geen omlijning te zien.</summary>
    public static bool HideOutlines;

    void OnEnable() { if (!all.Contains(this)) all.Add(this); }
    void OnDisable() { all.Remove(this); }

    public float StationDistance => stationDistance;

    void Start()
    {
        if (rider == null) rider = FindFirstObjectByType<ColonPathRider>();

        // Kijkpunt = midden van het model (nu berekenen, het model kan later verborgen zijn)
        gazeLocal = Vector3.zero;
        if (modelRoot != null)
        {
            var rs = modelRoot.GetComponentsInChildren<Renderer>();
            if (rs.Length > 0)
            {
                Bounds b = rs[0].bounds;
                for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
                gazeLocal = transform.InverseTransformPoint(b.center);
                if (glow) CreateOutline();
            }
        }
    }

    // Twee kopieën van elk poliepmodel: één markeert de vorm (onzichtbaar), de andere tekent de rand erbuiten.
    // Niet onder het model gehangen: dat wordt van ver verborgen, de rand moet dan nog zichtbaar zijn.
    void CreateOutline()
    {
        var maskShader = Resources.Load<Shader>("PolypOutlineMask");
        var lineShader = Resources.Load<Shader>("PolypOutline");
        if (maskShader == null || lineShader == null || modelRoot == null) return;
        if (outlineMask == null) outlineMask = new Material(maskShader) { name = "PoliepOmlijningMasker" };
        outlineMaterial = new Material(lineShader) { name = "PoliepOmlijning" };

        foreach (var mf in modelRoot.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null) continue;
            outline.Add(Copy(mf, "PoliepOmlijningMasker", outlineMask));
            outline.Add(Copy(mf, "PoliepOmlijning", outlineMaterial));
        }
    }

    GameObject Copy(MeshFilter source, string name, Material material)
    {
        var go = new GameObject(name);
        go.transform.SetParent(source.transform, false);
        go.transform.SetParent(transform, true);    // zelfde plek in de wereld, maar los van het model
        go.AddComponent<MeshFilter>().sharedMesh = source.sharedMesh;
        var r = go.AddComponent<MeshRenderer>();
        var mats = new Material[source.sharedMesh.subMeshCount];
        for (int i = 0; i < mats.Length; i++) mats[i] = material;
        r.sharedMaterials = mats;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        go.SetActive(false);
        return go;
    }

    // De poliep waar de speler nu naartoe moet: de eerstvolgende langs het pad die nog niet bekeken is
    bool IsNextTarget()
    {
        if (everInspected || !distanceKnown) return false;
        foreach (var s in all)
            if (s != this && !s.everInspected && s.distanceKnown && s.stationDistance < stationDistance) return false;
        return true;
    }

    void UpdateOutline()
    {
        if (outline.Count == 0) return;
        // in de abstracte wereld meteen weg (hij tekent door alles heen); daarna faadt hij weer zacht in
        if (HideOutlines)
        {
            outlineFade = 0f;
            if (outline[0].activeSelf) foreach (var go in outline) go.SetActive(false);
            return;
        }
        // zacht in- en uitfaden; na het bekijken dooft hij uit en gaat hij over naar de volgende poliep
        outlineFade = Mathf.MoveTowards(outlineFade, IsNextTarget() ? 1f : 0f, Time.deltaTime * 1.5f);
        bool on = outlineFade > 0.001f;
        if (outline[0].activeSelf != on) foreach (var go in outline) go.SetActive(on);
        if (!on) return;

        // klopt rustig; terwijl je kijkt sneller, feller en dikker, als teken dat het werkt
        float looking = arrived && gazeSeconds > 0f ? Mathf.Clamp01(gazeTimer / gazeSeconds) : 0f;
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * (2.2f + 5f * looking));
        Color c = glowColor;
        c.a = outlineFade * (0.55f + 0.35f * pulse + 0.3f * looking);
        outlineMaterial.SetColor(ColorId, c);
        outlineMaterial.SetFloat(ThicknessId, glowThickness * (1f + 0.25f * pulse + 0.5f * looking));
    }

    void OnDestroy()
    {
        if (outlineMaterial != null) Destroy(outlineMaterial);
    }

    void Update()
    {
        if (rider == null || !rider.Ready) return;

        if (!distanceKnown)
        {
            Vector3 p = pathAnchor != null ? pathAnchor.position : transform.position;
            stationDistance = rider.ProjectDistance(p);
            distanceKnown = true;
        }

        float delta = Mathf.Abs(rider.Distance - stationDistance);

        if (modelRoot != null)
        {
            bool show = delta <= showDistance;
            if (modelRoot.gameObject.activeSelf != show) modelRoot.gameObject.SetActive(show);
        }
        UpdateOutline();

        if (!approached && delta <= approachDistance) { approached = true; onApproach?.Invoke(); }

        if (!arrived && delta <= arriveDistance)
        {
            arrived = true;
            onArrive?.Invoke();
            if (playInfoOn == PlayInfoOn.Arrive) PlayInfo();
        }

        if (arrived && !inspected)
        {
            if (!requireGaze) Inspect();
            else if (IsLookingAtPolyp())
            {
                gazeTimer += Time.deltaTime;
                if (gazeTimer >= gazeSeconds) Inspect();
            }
            else gazeTimer = Mathf.Max(0f, gazeTimer - Time.deltaTime);
        }

        if (approached && delta > approachDistance + 3f)
        {
            onLeave?.Invoke();
            if (repeatable) { approached = arrived = inspected = false; gazeTimer = 0f; }
            else approached = false; // geen herhaling van approach, wel opnieuw kunnen vertrekken
        }
    }

    bool IsLookingAtPolyp()
    {
        Transform h = rider.head != null ? rider.head.transform : (Camera.main != null ? Camera.main.transform : null);
        if (h == null) return false;
        Vector3 to = transform.TransformPoint(gazeLocal) - h.position;
        return Vector3.Angle(h.forward, to) <= gazeAngle;
    }

    void Inspect()
    {
        inspected = true;
        everInspected = true;
        onInspected?.Invoke();
        if (playInfoOn == PlayInfoOn.Inspected) PlayInfo();
    }

    public void PlayInfo()
    {
        if (voice != null && infoClip != null) { voice.clip = infoClip; voice.Play(); }
        if (!string.IsNullOrEmpty(infoText)) onInfoText?.Invoke(infoText);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        if (pathAnchor != null)
        {
            Gizmos.DrawSphere(pathAnchor.position, 0.12f);
            Gizmos.DrawLine(pathAnchor.position, transform.position);
        }
        Gizmos.color = Color.magenta;
        Gizmos.DrawRay(transform.position, transform.up * 1f);
    }
}