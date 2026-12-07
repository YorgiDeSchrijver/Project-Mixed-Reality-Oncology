using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Abstracte versies van de darmwandeling, bovenop de bestaande scène (pad, poliepen, vragen, mist, vignet).
///  - Rings: de gesloten wand verdwijnt; lichtringen suggereren de buis. Dieper breken ze en hangen ze scheef.
///  - Cells: de wand bestaat uit cellen die rustig ademen. Dieper gaan er steeds meer ongeremd delen.
///  - Dots: de wand is een wolk van stippen die rustig meedrijven. Dieper klonteren ze samen tot gezwellen.
///  - Strands: lange lichtdraden volgen de darm als vezels. Dieper gaan ze slingeren, rafelen en breken.
///  - Morph: begint als geordende cellen, wordt draden en valt aan het einde uiteen in stippen.
///  - Original: de realistische wand, om te vergelijken.
/// Wisselen met B op de rechtercontroller of de T-toets. De ontsporing volgt alleen hoe ver je in de darm zit.
/// Zuinig voor de Quest: instancing, geen textures, alleen wat dichtbij is en geen allocaties per frame.
/// </summary>
public class ColonAbstract : MonoBehaviour
{
    // Nieuwe stijlen alleen achteraan toevoegen: scènes bewaren de stijl als getal.
    public enum Style { Original, Rings, Cells, Dots, Strands, Morph }
    const int StyleCount = 6;

    [Header("Referenties (leeg = automatisch zoeken)")]
    public ColonPathRider rider;

    [Header("Stijl")]
    public Style style = Style.Rings;
    [Tooltip("Wisselen tussen stijlen met B / T toestaan (uit = de scène blijft in deze stijl)")]
    public bool allowSwitching = true;
    [Tooltip("Tot hoever (m langs het pad) ringen en cellen getekend worden")]
    public float viewDistance = 14f;
    [Tooltip("Test: toon overal deze diepte (0 = gezond begin, 1 = einde). Negatief = volg de echte plek in de darm.")]
    [Range(-1f, 1f)] public float previewDepth = -1f;

    [Header("Kleuren")]
    public Color healthy = new Color(1f, 0.55f, 0.6f);
    public Color diseased = new Color(0.5f, 0.02f, 0.03f);
    public Color tumour = new Color(0.3f, 0.02f, 0.1f);

    [Header("Ringen")]
    public float ringSpacing = 0.8f;
    [Tooltip("Dikte van een ring ten opzichte van zijn straal")]
    [Range(0.01f, 0.1f)] public float ringThickness = 0.025f;

    [Header("Cellen")]
    public float cellRowSpacing = 0.55f;
    [Range(6, 18)] public int cellsPerRow = 12;
    [Tooltip("Aandeel cellen dat aan het einde van de darm ontspoort")]
    [Range(0f, 1f)] public float tumourShare = 0.45f;

    [Header("Stippen")]
    [Range(8, 40)] public int dotsPerRow = 24;
    [Tooltip("Straal van een stip (m)")]
    public float dotSize = 0.035f;
    [Tooltip("Aandeel stippen dat aan het einde van de darm samenklontert")]
    [Range(0f, 1f)] public float clumpShare = 0.6f;
    [Range(1, 5)] public int clumpsPerStretch = 3;

    [Header("Draden")]
    [Range(4, 24)] public int strandCount = 12;
    [Tooltip("Dikte van een draad (m)")]
    public float strandWidth = 0.018f;
    [Tooltip("Hoe sterk de draden dieper in de darm om de buis draaien")]
    public float strandTwist = 0.35f;
    [Tooltip("Aandeel stukjes draad dat aan het einde ontbreekt")]
    [Range(0f, 0.8f)] public float strandBreakShare = 0.35f;

    const int BatchSize = 500;
    static readonly int ColorId = Shader.PropertyToID("_Color");

    struct Slice
    {
        public Vector3 center, right, up, forward;
        public float radius, distance;
    }

    class Batch
    {
        public readonly Matrix4x4[] matrices = new Matrix4x4[BatchSize];
        public readonly Vector4[] colors = new Vector4[BatchSize];
        public int count;
    }

    Slice[] rings, rows;
    Mesh[] ringMeshes;      // heel, met een kleine breuk, grotendeels gebroken
    Mesh cellMesh, dotMesh, strandMesh;
    Material material;
    MaterialPropertyBlock block;
    Batch[] ringBatches;
    Batch cellBatch, dotBatch, strandBatch;
    ColonDisease disease;
    ColonWallMotion wallMotion;
    readonly List<Renderer> wallRenderers = new List<Renderer>();
    InputAction switchAction;
    bool built;
    Style applied = (Style)(-1);

    void Awake()
    {
        switchAction = new InputAction("WisselStijl", InputActionType.Button);
        switchAction.AddBinding("<XRController>{RightHand}/secondaryButton");
        switchAction.AddBinding("<Keyboard>/t");
    }

    void OnEnable() { switchAction.Enable(); }

    void OnDisable()
    {
        switchAction.Disable();
        ShowWall(true);
        applied = (Style)(-1);
    }

    void Update()
    {
        if (rider == null) rider = FindAnyObjectByType<ColonPathRider>();
        if (rider == null || !rider.Ready) return;
        if (!built && !Build()) return;

        if (allowSwitching && switchAction.WasPressedThisFrame()) style = (Style)(((int)style + 1) % StyleCount);
        if (style != applied)
        {
            ShowWall(style == Style.Original);
            applied = style;
        }

        switch (style)
        {
            case Style.Rings: DrawRings(); break;
            case Style.Cells: DrawCells(); break;
            case Style.Dots: DrawDots(); break;
            case Style.Strands: DrawStrands(); break;
            case Style.Morph: DrawCells(); DrawStrands(); DrawDots(); break;
        }
    }

    // Hoe sterk een stijl op deze diepte meedoet. Alleen Morph mengt: cellen -> draden -> stippen.
    float Weight(Style part, float d)
    {
        if (style != Style.Morph) return 1f;
        float toStrands = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.45f, d));
        float toDots = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 0.8f, d));
        switch (part)
        {
            case Style.Cells: return 1f - toStrands;
            case Style.Strands: return toStrands * (1f - toDots);
            case Style.Dots: return toDots;
            default: return 0f;
        }
    }

    // ---------- opbouw ----------
    bool Build()
    {
        Shader shader = Resources.Load<Shader>("ColonAbstract");
        if (shader == null)
        {
            Debug.LogError("ColonAbstract: shader 'ColonAbstract' niet gevonden in Resources.");
            enabled = false;
            return false;
        }
        material = new Material(shader) { enableInstancing = true };
        block = new MaterialPropertyBlock();
        disease = FindAnyObjectByType<ColonDisease>();
        wallMotion = FindAnyObjectByType<ColonWallMotion>();

        if (wallMotion != null) wallRenderers.AddRange(wallMotion.GetComponentsInChildren<Renderer>(true));
        AddWall("Colon_EndFunnel_Start");
        AddWall("Colon_EndFunnel_End");

        var points = WallPoints();
        rings = BuildSlices(ringSpacing, points);
        rows = BuildSlices(cellRowSpacing, points);

        ringMeshes = new[] { Torus(1f), Torus(0.8f), Torus(0.5f) };
        ringBatches = new[] { new Batch(), new Batch(), new Batch() };
        cellMesh = Icosphere(1);
        cellBatch = new Batch();
        dotMesh = Icosphere(0);      // 20 driehoeken: stippen zijn klein en talrijk
        dotBatch = new Batch();
        strandMesh = Prism();
        strandBatch = new Batch();
        built = true;
        return true;
    }

    void AddWall(string objectName)
    {
        var go = GameObject.Find(objectName);
        if (go != null) wallRenderers.AddRange(go.GetComponentsInChildren<Renderer>(true));
    }

    List<Vector3> WallPoints()
    {
        var points = new List<Vector3>();
        foreach (var r in wallRenderers)
        {
            var filter = r.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null || !filter.sharedMesh.isReadable) continue;
            var vertices = filter.sharedMesh.vertices;
            for (int i = 0; i < vertices.Length; i += 2) points.Add(filter.transform.TransformPoint(vertices[i]));
        }
        return points;
    }

    // Doorsnedes op vaste afstanden langs de middellijn, met de straal van de echte wand op die plek
    Slice[] BuildSlices(float spacing, List<Vector3> wall)
    {
        var result = new List<Slice>();
        int i = 1;
        float radius = 1.4f;
        for (float d = 0f; d <= rider.TotalLength; d += Mathf.Max(0.2f, spacing))
        {
            while (i < rider.SampleCount - 1 && rider.SampleDistance(i) < d) i++;
            Vector3 a = rider.SamplePoint(i - 1), b = rider.SamplePoint(i);
            float k = Mathf.InverseLerp(rider.SampleDistance(i - 1), rider.SampleDistance(i), d);

            var s = new Slice { center = Vector3.Lerp(a, b, k), forward = (b - a).normalized, distance = d };
            s.right = Vector3.Cross(Mathf.Abs(s.forward.y) > 0.99f ? Vector3.forward : Vector3.up, s.forward).normalized;
            s.up = Vector3.Cross(s.forward, s.right);

            float sum = 0f;
            int n = 0;
            foreach (var p in wall)
            {
                Vector3 off = p - s.center;
                float along = Vector3.Dot(off, s.forward);
                if (along > 0.25f || along < -0.25f) continue;
                float radial = (off - s.forward * along).magnitude;
                if (radial > 3f) continue;   // een ander stuk van de darm
                sum += radial;
                n++;
            }
            if (n > 0) radius = sum / n;
            s.radius = Mathf.Max(radius, rider.tubeRadius + 0.25f);   // nooit door het hoofd van de speler
            result.Add(s);
        }
        return result.ToArray();
    }

    void ShowWall(bool visible)
    {
        foreach (var r in wallRenderers) if (r != null) r.enabled = visible;
        if (wallMotion != null) wallMotion.enabled = visible;
    }

    // ---------- tekenen ----------
    float Depth(float distance) => previewDepth >= 0f
        ? previewDepth
        : Mathf.SmoothStep(0f, 1f, distance / Mathf.Max(0.01f, rider.TotalLength));

    static float Hash(int a, int b)
    {
        float v = Mathf.Sin(a * 12.9898f + b * 78.233f) * 43758.5453f;
        return v - Mathf.Floor(v);
    }

    void DrawRings()
    {
        float t = Time.time;
        float beat = disease != null ? disease.PulseValue : 0f;

        for (int i = 0; i < rings.Length; i++)
        {
            Slice s = rings[i];
            if (Mathf.Abs(s.distance - rider.Distance) > viewDistance) continue;
            float d = Depth(s.distance);
            float h1 = Hash(i, 1), h2 = Hash(i, 2), h3 = Hash(i, 3);

            // dieper: scheef, uit het midden, onrustig en vaker gebroken
            Quaternion rotation = Quaternion.LookRotation(s.forward, s.up)
                * Quaternion.Euler((h1 - 0.5f) * 40f * d, (h2 - 0.5f) * 40f * d, h3 * 360f + t * (h1 - 0.5f) * 30f * d);
            Vector3 position = s.center + (s.right * (h2 - 0.5f) + s.up * (h3 - 0.5f)) * 0.35f * d;
            float breathe = 1f + 0.025f * Mathf.Sin(t * 1.3f - s.distance * 1.4f) + 0.05f * beat * d;
            int kind = h1 < d * 0.8f ? (h2 < d * 0.5f ? 2 : 1) : 0;

            Color color = Color.Lerp(healthy, diseased, d);
            color *= 0.85f + 0.15f * Mathf.Sin(t * 2f - s.distance * 2f) + 0.4f * beat;
            Add(ringBatches[kind], ringMeshes[kind], Matrix4x4.TRS(position, rotation, Vector3.one * s.radius * breathe), color);
        }

        for (int k = 0; k < ringBatches.Length; k++) Flush(ringBatches[k], ringMeshes[k]);
    }

    void DrawCells()
    {
        float t = Time.time;
        float beat = disease != null ? disease.PulseValue : 0f;

        for (int i = 0; i < rows.Length; i++)
        {
            Slice s = rows[i];
            if (Mathf.Abs(s.distance - rider.Distance) > viewDistance) continue;
            float d = Depth(s.distance);
            float w = Weight(Style.Cells, d);
            if (w <= 0.01f) continue;
            float size = Mathf.PI * s.radius / cellsPerRow * 1.15f * w;   // cellen overlappen net niet te veel

            for (int c = 0; c < cellsPerRow; c++)
            {
                float angle = (c + (i & 1) * 0.5f) / cellsPerRow * Mathf.PI * 2f;
                Vector3 outward = s.right * Mathf.Cos(angle) + s.up * Mathf.Sin(angle);
                float h1 = Hash(i, c), h2 = Hash(c + 31, i + 7);
                float breathe = 1f + 0.08f * Mathf.Sin(t * (0.8f + h2) + h1 * 6.28f);

                bool sick = h1 < d * tumourShare;
                float radius = size * breathe * (sick ? 1.2f + h2 * 0.8f * d + 0.15f * beat : 1f);
                float inward = sick ? h2 * 0.25f * s.radius * d : 0f;
                Vector3 position = s.center + outward * (s.radius - inward);

                Color color = sick ? Color.Lerp(diseased, tumour, h2) : Color.Lerp(healthy, diseased, d * 0.7f);
                color *= 0.9f + 0.2f * h2;
                Add(cellBatch, cellMesh, Matrix4x4.TRS(position, Quaternion.identity, Vector3.one * radius), color);

                if (!sick) continue;
                // een dochtercel die zich afsplitst: groeit, laat los en begint opnieuw
                float split = Mathf.Repeat(t * 0.15f + h2, 1f);
                Vector3 side = Vector3.Cross(outward, s.forward);
                Vector3 child = position + (side * (h2 - 0.5f) * 2f - outward * 0.6f + s.forward * (h1 - 0.2f)).normalized * radius * (0.4f + split);
                Add(cellBatch, cellMesh, Matrix4x4.TRS(child, Quaternion.identity, Vector3.one * radius * (0.3f + 0.45f * split)), color * 1.25f);
            }
        }

        Flush(cellBatch, cellMesh);
    }

    void DrawDots()
    {
        float t = Time.time;
        float beat = disease != null ? disease.PulseValue : 0f;
        const int Stretch = 6;   // zoveel rijen delen dezelfde klonten, zodat die een paar meter lang zijn

        for (int i = 0; i < rows.Length; i++)
        {
            Slice s = rows[i];
            if (Mathf.Abs(s.distance - rider.Distance) > viewDistance) continue;
            float d = Depth(s.distance);
            float w = Weight(Style.Dots, d);
            if (w <= 0.01f) continue;

            for (int c = 0; c < dotsPerRow; c++)
            {
                float h1 = Hash(i, c + 101), h2 = Hash(c + 57, i + 13), h3 = Hash(i + 3, c + 29);

                // gezond: gelijkmatig verspreid en traag meedrijvend rond de buis
                float angle = (c + h1) / dotsPerRow * 360f + t * 3f * (h2 - 0.5f);
                float along = (h3 - 0.5f) * cellRowSpacing;
                float radius = s.radius * (1f - 0.06f * h2);

                bool clump = h1 < d * clumpShare;
                if (clump)
                {
                    // trek naar een van de klonten in dit stuk darm, dieper sterker en onrustiger
                    int k = Mathf.FloorToInt(h2 * clumpsPerStretch);
                    float target = Hash(i / Stretch, k + 71) * 360f;
                    angle = Mathf.LerpAngle(angle, target, 0.5f + 0.45f * d);
                    radius *= 1f - 0.3f * d * h3;
                    along += Mathf.Sin(t * 3f + h1 * 20f) * 0.04f * d;
                }

                float rad = angle * Mathf.Deg2Rad;
                Vector3 outward = s.right * Mathf.Cos(rad) + s.up * Mathf.Sin(rad);
                Vector3 position = s.center + s.forward * along + outward * radius;

                float size = dotSize * w * (clump ? 1.4f + d + 0.3f * beat : 1f);
                Color color = clump ? Color.Lerp(diseased, tumour, h3) * (1f + 0.4f * beat)
                                    : Color.Lerp(healthy, diseased, d * 0.6f) * (0.85f + 0.3f * h3);
                Add(dotBatch, dotMesh, Matrix4x4.TRS(position, Quaternion.identity, Vector3.one * size), color);
            }
        }

        Flush(dotBatch, dotMesh);
    }

    void DrawStrands()
    {
        float t = Time.time;
        float beat = disease != null ? disease.PulseValue : 0f;

        for (int i = 0; i < rows.Length - 1; i++)
        {
            Slice a = rows[i], b = rows[i + 1];
            if (Mathf.Abs(a.distance - rider.Distance) > viewDistance) continue;
            float da = Depth(a.distance), db = Depth(b.distance);
            float w = Weight(Style.Strands, da);
            if (w <= 0.01f) continue;

            for (int k = 0; k < strandCount; k++)
            {
                if (Hash(i, k + 200) < da * strandBreakShare) continue;   // gebroken stukje

                Vector3 p0 = StrandPoint(a, k, da, t);
                Vector3 p1 = StrandPoint(b, k, db, t);
                Vector3 segment = p1 - p0;
                float length = segment.magnitude;
                if (length < 0.001f) continue;

                float width = strandWidth * w * (1f + 0.8f * da * Hash(k, i + 9));
                // een lichtpuls die door de vezels naar voren stroomt, dieper sneller en onregelmatiger
                float flow = 0.5f + 0.5f * Mathf.Sin(a.distance * 1.5f - t * (2f + 2f * da) + k * 0.7f);
                Color color = Color.Lerp(healthy, diseased, da) * (0.55f + 0.6f * flow + 0.4f * beat * da);

                Quaternion rotation = Quaternion.LookRotation(segment, a.up);
                // iets langer dan het stuk zelf, zodat de naden tussen stukjes dicht blijven
                Add(strandBatch, strandMesh, Matrix4x4.TRS((p0 + p1) * 0.5f, rotation, new Vector3(width, width, length * 1.05f)), color);
            }
        }

        Flush(strandBatch, strandMesh);
    }

    // Een punt op draad k in deze doorsnede. Perlin-ruis langs de afstand houdt de draad vloeiend.
    Vector3 StrandPoint(Slice s, int k, float d, float t)
    {
        float angle = k / (float)strandCount * Mathf.PI * 2f + strandTwist * s.distance * d
                    + (Mathf.PerlinNoise(k * 7.3f, s.distance * 0.35f + t * 0.15f) - 0.5f) * 1.2f * d;
        float sag = Mathf.PerlinNoise(k * 3.1f + 50f, s.distance * 0.5f + t * 0.25f);
        float radius = s.radius * (0.95f - 0.3f * d * sag);
        return s.center + (s.right * Mathf.Cos(angle) + s.up * Mathf.Sin(angle)) * radius;
    }

    void Add(Batch batch, Mesh mesh, Matrix4x4 matrix, Color color)
    {
        batch.matrices[batch.count] = matrix;
        batch.colors[batch.count] = color.linear;
        if (++batch.count == BatchSize) Flush(batch, mesh);
    }

    void Flush(Batch batch, Mesh mesh)
    {
        if (batch.count == 0) return;
        block.SetVectorArray(ColorId, batch.colors);
        Graphics.DrawMeshInstanced(mesh, 0, material, batch.matrices, batch.count, block,
            UnityEngine.Rendering.ShadowCastingMode.Off, false);
        batch.count = 0;
    }

    // ---------- vormen (eenmalig, geen assets) ----------
    Mesh Torus(float arc)
    {
        const int segments = 40, sides = 6;
        int steps = Mathf.RoundToInt(segments * arc);
        var vertices = new Vector3[(steps + 1) * sides];
        var normals = new Vector3[vertices.Length];
        var triangles = new int[steps * sides * 6];

        for (int i = 0; i <= steps; i++)
        {
            float u = i / (float)segments * Mathf.PI * 2f;
            var radial = new Vector3(Mathf.Cos(u), Mathf.Sin(u), 0f);
            for (int j = 0; j < sides; j++)
            {
                float v = j / (float)sides * Mathf.PI * 2f;
                Vector3 n = radial * Mathf.Cos(v) + Vector3.forward * Mathf.Sin(v);
                vertices[i * sides + j] = radial + n * ringThickness;
                normals[i * sides + j] = n;
            }
        }

        int t = 0;
        for (int i = 0; i < steps; i++)
            for (int j = 0; j < sides; j++)
            {
                int a = i * sides + j, b = i * sides + (j + 1) % sides;
                int c = a + sides, d = b + sides;
                triangles[t++] = a; triangles[t++] = c; triangles[t++] = b;
                triangles[t++] = b; triangles[t++] = c; triangles[t++] = d;
            }

        return new Mesh { name = "ColonRing", vertices = vertices, normals = normals, triangles = triangles };
    }

    // Zeshoekige staaf langs z van -0.5 tot 0.5, straal 1, zonder kapjes (12 driehoeken)
    static Mesh Prism()
    {
        const int sides = 6;
        var vertices = new Vector3[sides * 2];
        var normals = new Vector3[sides * 2];
        var triangles = new int[sides * 6];
        for (int j = 0; j < sides; j++)
        {
            float v = j / (float)sides * Mathf.PI * 2f;
            var n = new Vector3(Mathf.Cos(v), Mathf.Sin(v), 0f);
            vertices[j] = n + Vector3.back * 0.5f;
            vertices[j + sides] = n + Vector3.forward * 0.5f;
            normals[j] = normals[j + sides] = n;

            int a = j, b = (j + 1) % sides, c = a + sides, d = b + sides;
            triangles[j * 6] = a; triangles[j * 6 + 1] = b; triangles[j * 6 + 2] = c;
            triangles[j * 6 + 3] = b; triangles[j * 6 + 4] = d; triangles[j * 6 + 5] = c;
        }
        return new Mesh { name = "ColonStrand", vertices = vertices, normals = normals, triangles = triangles };
    }

    // Bol met straal 1: icosaëder (20 driehoeken), per onderverdeling 4x zoveel (1 = 80)
    static Mesh Icosphere(int subdivisions)
    {
        float p = (1f + Mathf.Sqrt(5f)) * 0.5f;
        var vertices = new List<Vector3>
        {
            new Vector3(-1, p, 0), new Vector3(1, p, 0), new Vector3(-1, -p, 0), new Vector3(1, -p, 0),
            new Vector3(0, -1, p), new Vector3(0, 1, p), new Vector3(0, -1, -p), new Vector3(0, 1, -p),
            new Vector3(p, 0, -1), new Vector3(p, 0, 1), new Vector3(-p, 0, -1), new Vector3(-p, 0, 1)
        };
        for (int i = 0; i < vertices.Count; i++) vertices[i] = vertices[i].normalized;

        int[] faces =
        {
            0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
            3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1
        };

        var triangles = new List<int>(faces);
        for (int s = 0; s < subdivisions; s++)
        {
            var next = new List<int>(triangles.Count * 4);
            for (int f = 0; f < triangles.Count; f += 3)
            {
                int a = triangles[f], b = triangles[f + 1], c = triangles[f + 2];
                int ab = Middle(vertices, a, b), bc = Middle(vertices, b, c), ca = Middle(vertices, c, a);
                next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
            }
            triangles = next;
        }

        var mesh = new Mesh { name = "ColonCell" };
        mesh.SetVertices(vertices);
        mesh.SetNormals(vertices);
        mesh.SetTriangles(triangles, 0);
        return mesh;
    }

    static int Middle(List<Vector3> vertices, int a, int b)
    {
        vertices.Add(((vertices[a] + vertices[b]) * 0.5f).normalized);
        return vertices.Count - 1;
    }

    void OnDestroy()
    {
        switchAction?.Dispose();
        if (material != null) Destroy(material);
        if (cellMesh != null) Destroy(cellMesh);
        if (dotMesh != null) Destroy(dotMesh);
        if (strandMesh != null) Destroy(strandMesh);
        if (ringMeshes != null) foreach (var m in ringMeshes) if (m != null) Destroy(m);
    }
}
