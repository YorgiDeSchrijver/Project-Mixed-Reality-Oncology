using System.Collections.Generic;
using System.IO;
using System.Linq;
using Oncologie.IRL;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Luc's hond: het labrador-puppymodel in Assets/dog (één statische mesh, staand, zonder skelet of animaties).
/// We geven hem hier zelf een klein skelet (lijf, borst, nek, kop, staart, vier poten) met zachte gewichten, in een
/// gegenereerde kopie van de mesh (Generated/Hond_Rig.asset). <see cref="DogBehaviour"/> beweegt die botten in code:
/// liggen of staan, kop naar de speler, kwispelen, ademen. Het origineel in Assets/dog blijft onaangeroerd.
/// </summary>
public static class DogRigBuilder
{
    private const string GeneratedDir = "Assets/Models/Kitchen/Generated";
    private const string MeshPath = GeneratedDir + "/Hond_Rig.asset";
    private const string MaterialPath = GeneratedDir + "/Hond_Vacht.mat";
    private const string TexDir = "Assets/dog/textures/";

    // Botposities in de ruimte van de hond (m): kop naar +Z, staart naar -Z, pootjes op y 0.
    private static readonly Vector3 LijfPos = new Vector3(0f, 0.30f, 0f);
    private static readonly Vector3 BorstPos = new Vector3(0f, 0.32f, 0.02f);
    private static readonly Vector3 NekPos = new Vector3(0f, 0.42f, 0.20f);
    private static readonly Vector3 KopPos = new Vector3(0f, 0.50f, 0.31f);
    private static readonly Vector3 StaartPos = new Vector3(0f, 0.36f, -0.21f); // de staart begint laag op het achterwerk en loopt schuin omhoog
    private const float LegPivotY = 0.20f, LegX = 0.06f, FrontLegZ = 0.16f, HindLegZ = -0.24f;

    private enum B { Lijf, Borst, Nek, Kop, Staart, PootLV, PootRV, PootLA, PootRA }

    /// <summary>Het hondenmodel in Assets/dog (de bestandsnaam is Cyrillisch, dus we zoeken op map).</summary>
    public static GameObject SourceModel()
    {
        var guid = AssetDatabase.FindAssets("t:Model", new[] { "Assets/dog" }).FirstOrDefault();
        return guid == null ? null : AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
    }

    /// <summary>Bouwt een hond met skelet onder 'parent'. Null als het model ontbreekt.</summary>
    public static DogBehaviour Create(string name, Transform parent, Vector3 pos, float yaw, bool old)
    {
        var mesh = RiggedMesh();
        if (mesh == null) { Debug.LogWarning("[DogRigBuilder] Geen hondenmodel gevonden in Assets/dog."); return null; }

        var root = new GameObject(name).transform;
        root.SetParent(parent, false);

        // Botten (zonder rotatie, gewoon op hun plek)
        var bones = new Transform[9];
        Transform Bone(B b, Transform par, Vector3 at)
        {
            var t = new GameObject(BoneName(b)).transform;
            t.SetParent(par, false);
            t.localPosition = at - (par == root ? Vector3.zero : RootPos(par, root));
            bones[(int)b] = t;
            return t;
        }
        var lijf = Bone(B.Lijf, root, LijfPos);
        Bone(B.Borst, lijf, BorstPos);
        var nek = Bone(B.Nek, lijf, NekPos);
        var kop = Bone(B.Kop, nek, KopPos);
        Bone(B.Staart, lijf, StaartPos);
        Bone(B.PootLV, lijf, new Vector3(-LegX, LegPivotY, FrontLegZ));
        Bone(B.PootRV, lijf, new Vector3(LegX, LegPivotY, FrontLegZ));
        Bone(B.PootLA, lijf, new Vector3(-LegX, LegPivotY, HindLegZ));
        Bone(B.PootRA, lijf, new Vector3(LegX, LegPivotY, HindLegZ));

        var meshGo = new GameObject("Hond_Mesh");
        meshGo.transform.SetParent(root, false);
        var smr = meshGo.AddComponent<SkinnedMeshRenderer>();
        smr.sharedMesh = mesh;
        smr.bones = bones;
        smr.rootBone = lijf;
        smr.sharedMaterial = FurMaterial();
        smr.updateWhenOffscreen = false;
        smr.localBounds = new Bounds(new Vector3(0f, 0.05f, 0f), new Vector3(0.6f, 0.9f, 1.4f)); // ruim, ook liggend

        root.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));

        // Aai-zone op de kop: klikbaar (desktop), grijp/hover (VR). Beweegt mee met de kop.
        var zone = new GameObject("Aai_Zone");
        zone.transform.SetParent(kop, false);
        zone.transform.localPosition = new Vector3(0f, 0.03f, 0.06f);
        zone.AddComponent<SphereCollider>().radius = 0.15f;
        var rb = zone.AddComponent<Rigidbody>();
        rb.isKinematic = true; rb.useGravity = false;
        zone.AddComponent<XRSimpleInteractable>();
        var click = zone.AddComponent<ClickableObject>();
        click.hint = "hond aaien";

        var b = root.gameObject.AddComponent<DogBehaviour>();
        b.lijf = lijf; b.borst = bones[(int)B.Borst]; b.nek = nek; b.kop = kop; b.staart = bones[(int)B.Staart];
        b.voorpoten = new[] { bones[(int)B.PootLV], bones[(int)B.PootRV] };
        b.achterpoten = new[] { bones[(int)B.PootLA], bones[(int)B.PootRA] };
        b.petZone = click;
        b.old = old;
        return b;
    }

    private static Vector3 RootPos(Transform t, Transform root)
    {
        var p = Vector3.zero;
        for (var x = t; x != null && x != root; x = x.parent) p += x.localPosition;
        return p;
    }

    private static string BoneName(B b)
    {
        switch (b)
        {
            case B.PootLV: return "Poot_LinksVoor";
            case B.PootRV: return "Poot_RechtsVoor";
            case B.PootLA: return "Poot_LinksAchter";
            case B.PootRA: return "Poot_RechtsAchter";
            default: return b.ToString();
        }
    }

    private static Vector3 BonePos(B b)
    {
        switch (b)
        {
            case B.Lijf: return LijfPos;
            case B.Borst: return BorstPos;
            case B.Nek: return NekPos;
            case B.Kop: return KopPos;
            case B.Staart: return StaartPos;
            case B.PootLV: return new Vector3(-LegX, LegPivotY, FrontLegZ);
            case B.PootRV: return new Vector3(LegX, LegPivotY, FrontLegZ);
            case B.PootLA: return new Vector3(-LegX, LegPivotY, HindLegZ);
            default: return new Vector3(LegX, LegPivotY, HindLegZ);
        }
    }

    /// <summary>Zachte overgang: 0 bij a, 1 bij b (ook als a &gt; b).</summary>
    private static float S(float a, float b, float x) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((x - a) / (b - a)));

    /// <summary>De mesh rechtop met de kop naar +Z, met botgewichten en bindposes. Eén keer gemaakt, daarna hergebruikt.</summary>
    private static Mesh RiggedMesh()
    {
        var src = SourceModel();
        if (src == null) return null;
        var mf = src.GetComponentInChildren<MeshFilter>();
        if (mf == null) return null;

        var mesh = Object.Instantiate(mf.sharedMesh);
        mesh.name = "Hond_Rig";
        // Model: kop naar +X. Draai zodat de kop naar +Z wijst (onze conventie voor "voorkant").
        // (de eigen transform van de asset, -90 rond X uit Blender plus een verschuiving, zet hem rechtop met de pootjes op y 0)
        var bake = Matrix4x4.Rotate(Quaternion.Euler(0f, -90f, 0f)) *
                   Matrix4x4.TRS(mf.transform.position, mf.transform.rotation, mf.transform.lossyScale);
        var v = mesh.vertices; var n = mesh.normals; var t = mesh.tangents;
        for (int i = 0; i < v.Length; i++)
        {
            v[i] = bake.MultiplyPoint3x4(v[i]);
            if (n.Length == v.Length) n[i] = bake.MultiplyVector(n[i]).normalized;
            if (t.Length == v.Length) { var tv = bake.MultiplyVector(t[i]).normalized; t[i] = new Vector4(tv.x, tv.y, tv.z, t[i].w); }
        }
        mesh.vertices = v;
        if (n.Length == v.Length) mesh.normals = n;
        if (t.Length == v.Length) mesh.tangents = t;

        // Gewichten per gebied, met zachte randen zodat er niets scheurt
        var counts = new byte[v.Length];
        var weights = new List<BoneWeight1>(v.Length * 3);
        var w = new float[9];
        for (int i = 0; i < v.Length; i++)
        {
            var p = v[i];
            System.Array.Clear(w, 0, w.Length);
            float upper = S(0.24f, 0.32f, p.y);
            float neck = S(0.15f, 0.24f, p.z) * upper;
            float head = S(0.27f, 0.33f, p.z) * upper;
            float leg = S(0.22f, 0.14f, p.y) * (1f - neck);
            float front = S(0.02f, 0.08f, p.z), hind = S(-0.10f, -0.16f, p.z);
            float tail = S(-0.18f, -0.22f, p.z) * S(0.32f, 0.37f, p.y);
            float chest = S(-0.16f, -0.06f, p.z) * S(0.18f, 0.08f, p.z) * S(0.17f, 0.24f, p.y) * S(0.46f, 0.38f, p.y);

            w[(int)B.Kop] = head;
            w[(int)B.Nek] = neck - head;
            bool right = p.x > 0f;
            w[(int)(right ? B.PootRV : B.PootLV)] = leg * front;
            w[(int)(right ? B.PootRA : B.PootLA)] = leg * hind;
            w[(int)B.Staart] = tail;
            float rest = Mathf.Max(0f, 1f - w.Sum());
            w[(int)B.Borst] = rest * chest * 0.9f;
            w[(int)B.Lijf] = Mathf.Max(0f, 1f - w.Sum());

            var list = Enumerable.Range(0, 9).Where(k => w[k] > 0.001f).OrderByDescending(k => w[k]).Take(4).ToList();
            float sum = list.Sum(k => w[k]);
            foreach (var k in list) weights.Add(new BoneWeight1 { boneIndex = k, weight = w[k] / sum });
            counts[i] = (byte)list.Count;
        }
        var na = new Unity.Collections.NativeArray<byte>(counts, Unity.Collections.Allocator.Temp);
        var wa = new Unity.Collections.NativeArray<BoneWeight1>(weights.ToArray(), Unity.Collections.Allocator.Temp);
        mesh.SetBoneWeights(na, wa);
        na.Dispose(); wa.Dispose();
        mesh.bindposes = Enumerable.Range(0, 9).Select(k => Matrix4x4.Translate(-BonePos((B)k))).ToArray();
        mesh.RecalculateBounds();

        Directory.CreateDirectory(GeneratedDir);
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
        if (existing != null) { EditorUtility.CopySerialized(mesh, existing); Object.DestroyImmediate(mesh); return existing; }
        AssetDatabase.CreateAsset(mesh, MeshPath);
        return mesh;
    }

    /// <summary>Vacht: kleurtextuur en een normal map uit de hoogtekaart, beide op 1024 voor de Quest.</summary>
    private static Material FurMaterial()
    {
        var colorPath = TexDir + "AM83_037_color_01.jpg";
        var bumpPath = TexDir + "AM83_037_bump_01.jpg";
        if (AssetImporter.GetAtPath(colorPath) is TextureImporter ci && ci.maxTextureSize != 1024)
        {
            ci.maxTextureSize = 1024; ci.SaveAndReimport();
        }
        if (AssetImporter.GetAtPath(bumpPath) is TextureImporter bi &&
            (bi.textureType != TextureImporterType.NormalMap || !bi.convertToNormalmap || bi.maxTextureSize != 1024))
        {
            bi.textureType = TextureImporterType.NormalMap;
            bi.convertToNormalmap = true;
            bi.heightmapScale = 0.08f;
            bi.maxTextureSize = 1024;
            bi.SaveAndReimport();
        }

        var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, MaterialPath);
        }
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(colorPath));
        var bump = AssetDatabase.LoadAssetAtPath<Texture2D>(bumpPath);
        if (bump != null)
        {
            mat.SetTexture("_BumpMap", bump);
            mat.SetFloat("_BumpScale", 0.6f);
            mat.EnableKeyword("_NORMALMAP");
        }
        mat.SetFloat("_Smoothness", 0.22f);
        mat.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(mat);
        return mat;
    }
}
