using UnityEngine;

/// <summary>
/// Bloedrood vignet aan de randen dat sterker wordt naarmate de speler verder in de darm komt.
/// Een vlak vlak voor de camera (werkt in de headset én op desktop). Wordt automatisch toegevoegd door ColonDisease.
/// </summary>
public class ColonVignette : MonoBehaviour
{
    [Header("Referenties (leeg = automatisch zoeken)")]
    public ColonPathRider rider;

    [Header("Kleur")]
    public Color color = new Color(0.38f, 0.01f, 0.02f);

    [Header("Verloop (0 = begin van de darm, 1 = einde)")]
    [Tooltip("Vanaf dit punt van de darm verschijnt de rand")]
    [Range(0f, 0.9f)] public float startAt = 0.02f;
    [Tooltip("Begin van de rand als hij net verschijnt (groter = verder naar buiten)")]
    public float radiusAtStart = 0.9f;
    [Tooltip("Begin van de rand aan het einde (kleiner = smaller zicht)")]
    public float radiusAtEnd = 0.3f;
    [Tooltip("Breedte van de overgang naar de volle kleur")]
    public float softness = 0.45f;
    [Tooltip("Hoe snel de rand meeverandert (per seconde). Laag = rustig, beter voor VR-comfort.")]
    public float smoothSpeed = 0.15f;

    static readonly int ColorId = Shader.PropertyToID("_Color");
    static readonly int InnerId = Shader.PropertyToID("_Inner");
    static readonly int SoftnessId = Shader.PropertyToID("_Softness");
    static readonly int OpacityId = Shader.PropertyToID("_Opacity");

    const float Distance = 0.1f;

    Material material;
    GameObject quad;
    float amount;

    void Start()
    {
        if (rider == null) rider = FindAnyObjectByType<ColonPathRider>();
        Camera cam = rider != null && rider.head != null ? rider.head : Camera.main;
        Shader shader = Resources.Load<Shader>("ColonVignette");
        if (cam == null || shader == null)
        {
            Debug.LogError("ColonVignette: geen camera of shader 'ColonVignette' gevonden.");
            enabled = false;
            return;
        }

        material = new Material(shader);
        quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "ColonVignetteQuad";
        Destroy(quad.GetComponent<Collider>());
        quad.transform.SetParent(cam.transform, false);
        quad.transform.localPosition = new Vector3(0f, 0f, Mathf.Max(Distance, cam.nearClipPlane * 2f));
        // ruim genoeg voor het brede beeldveld van een headset
        quad.transform.localScale = Vector3.one * quad.transform.localPosition.z * 8f;

        var r = quad.GetComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        quad.SetActive(false);
    }

    void Update()
    {
        if (quad == null) return;

        float progress = rider != null && rider.Ready ? rider.Progress01 : 0f;
        float target = Mathf.InverseLerp(startAt, 1f, progress);
        amount = Mathf.MoveTowards(amount, target, smoothSpeed * Time.deltaTime);

        bool visible = amount > 0.001f;
        if (quad.activeSelf != visible) quad.SetActive(visible);
        if (!visible) return;

        material.SetColor(ColorId, color);
        material.SetFloat(InnerId, Mathf.Lerp(radiusAtStart, radiusAtEnd, amount));
        material.SetFloat(SoftnessId, softness);
        material.SetFloat(OpacityId, Mathf.Clamp01(amount * 4f));   // zacht infaden
    }

    void OnDisable()
    {
        if (quad != null) quad.SetActive(false);
    }

    void OnDestroy()
    {
        if (quad != null) Destroy(quad);
        if (material != null) Destroy(material);
    }
}
