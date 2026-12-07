#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Media;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tijdelijk hulpscript: neemt de darmwandeling op als mp4 (Recordings/darmwandeling.mp4).
/// Start via het menu Tools > Neem darmwandeling op. Past de scène niet aan; de map _VideoCapture mag nadien weg.
/// </summary>
public class ColonVideoRecorder : MonoBehaviour
{
    const string ScenePath = "Assets/Scenes/Colon_tests/Colon_Immersive_Walk.unity";
    const string Flag = "ColonVideoRecorder.Record";
    const int Width = 1280, Height = 720, Fps = 30;
    const float TravelSeconds = 35f;   // rijtijd zonder de stops
    const float StopSeconds = 3.5f;    // stilstaan bij elke poliep

    [MenuItem("Tools/Neem darmwandeling op")]
    static void Begin()
    {
        if (EditorApplication.isPlaying) { Debug.LogError("Stop eerst Play Mode."); return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene(ScenePath);
        SessionState.SetBool(Flag, true);
        EditorApplication.isPlaying = true;
    }

    // Na alle Awake's, vóór de Start's: zo starten verhaal en muisbesturing niet.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Hook()
    {
        if (!SessionState.GetBool(Flag, false)) return;
        SessionState.SetBool(Flag, false);

        foreach (var mb in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include))
        {
            string n = mb.GetType().Name;
            if (n == "ColonStory" || n == "EditorXRSimulator" || n.Contains("TrackedPoseDriver") || n.Contains("XRDeviceSimulator") || n.Contains("InteractionSimulator"))
                mb.enabled = false;
        }
        new GameObject("ColonVideoRecorder").AddComponent<ColonVideoRecorder>();
    }

    IEnumerator Start()
    {
        Time.captureFramerate = Fps;   // vaste tijdstap: vloeiende video, ook als de pc trager rendert
        Application.runInBackground = true;
        for (int i = 0; i < 10; i++) yield return null;

        var rider = FindAnyObjectByType<ColonPathRider>();
        var cam = rider != null && rider.head != null ? rider.head : Camera.main;
        if (rider == null || cam == null || !rider.Ready)
        {
            Debug.LogError("ColonVideoRecorder: geen ColonPathRider, camera of pad gevonden.");
            Finish();
            yield break;
        }
        rider.inputEnabled = false;
        rider.allowKeyboard = false;

        var stations = new List<PolypStation>(FindObjectsByType<PolypStation>(FindObjectsInactive.Include));
        stations.Sort((a, b) => a.StationDistance.CompareTo(b.StationDistance));

        var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
        var resolved = new RenderTexture(Width, Height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var frame = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
        cam.stereoTargetEye = StereoTargetEyeMask.None;
        cam.targetTexture = rt;
        cam.fieldOfView = 75f;

        string dir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Recordings");
        Directory.CreateDirectory(dir);
        string file = Path.Combine(dir, "darmwandeling.mp4");
        var video = new VideoTrackAttributes
        {
            frameRate = new MediaRational(Fps),
            width = Width,
            height = Height,
            includeAlpha = false,
            bitRateMode = VideoBitrateMode.Medium
        };

        float speed = rider.TotalLength / TravelSeconds;
        float distance = 0f, stopLeft = 0f;
        int next = 0, frames = 0;
        Quaternion look = Quaternion.identity;
        bool first = true;

        using (var encoder = new MediaEncoder(file, video))
        {
            while (distance < rider.TotalLength - 0.3f && frames < Fps * 120)
            {
                if (stopLeft > 0f) stopLeft -= Time.deltaTime;
                else distance = Mathf.Min(rider.TotalLength, distance + speed * Time.deltaTime);

                // 1,8 m vóór de poliep stilstaan, zodat hij goed in beeld is
                if (next < stations.Count && distance >= stations[next].StationDistance - 1.8f)
                {
                    stopLeft = StopSeconds;
                    next++;
                }

                rider.JumpTo(distance);

                // vooruit kijken, en bij een poliep het hoofd er naartoe draaien
                Vector3 eye = cam.transform.position;
                Vector3 ahead = PointAt(rider, distance + 2.5f) - eye;
                Vector3 dirLook = ahead.sqrMagnitude > 0.01f ? ahead.normalized : cam.transform.forward;
                foreach (var st in stations)
                {
                    float delta = st.StationDistance - distance;
                    if (delta < -0.5f || delta > 4f) continue;
                    Vector3 to = (Center(st) - eye).normalized;
                    dirLook = Vector3.Slerp(dirLook, to, 0.8f * Mathf.InverseLerp(4f, 2f, delta));
                }
                Quaternion target = Quaternion.LookRotation(dirLook, Vector3.up);
                look = first ? target : Quaternion.Slerp(look, target, 1f - Mathf.Exp(-3f * Time.deltaTime));
                first = false;
                cam.transform.rotation = look;

                yield return null;   // dit beeld wordt gerenderd; na de yield staat het in rt

                Graphics.Blit(rt, resolved);
                var previous = RenderTexture.active;
                RenderTexture.active = resolved;
                frame.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                frame.Apply();
                RenderTexture.active = previous;
                encoder.AddFrame(frame);
                frames++;

                if (EditorUtility.DisplayCancelableProgressBar("Darmwandeling opnemen",
                        $"{frames / (float)Fps:F0} s opgenomen", distance / rider.TotalLength)) break;
            }
        }

        cam.targetTexture = null;
        rt.Release();
        resolved.Release();
        Debug.Log($"ColonVideoRecorder: klaar, {frames} beelden in {file}");
        Finish();
    }

    static Vector3 Center(PolypStation st)
    {
        var root = st.modelRoot != null ? st.modelRoot : st.transform;
        var renderers = root.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return root.position;
        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
        return b.center;
    }

    static Vector3 PointAt(ColonPathRider rider, float distance)
    {
        for (int i = 1; i < rider.SampleCount; i++)
            if (rider.SampleDistance(i) >= distance) return rider.SamplePoint(i);
        return rider.SamplePoint(rider.SampleCount - 1);
    }

    static void Finish()
    {
        Time.captureFramerate = 0;
        EditorUtility.ClearProgressBar();
        EditorApplication.isPlaying = false;
    }
}
#endif
