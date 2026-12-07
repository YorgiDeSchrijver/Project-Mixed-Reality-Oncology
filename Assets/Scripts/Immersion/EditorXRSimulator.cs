using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;

/// <summary>
/// Zet de XR Interaction Simulator aan in de editor als er geen headset actief is,
/// zodat je met muis en toetsenbord kan rondkijken en testen.
/// Werkt alleen in de Unity Editor; in een build (of met een headset via Link) gebeurt er niets.
/// Onafhankelijk van de projectbrede instelling "Automatically Instantiate Simulator Prefab".
/// </summary>
public class EditorXRSimulator : MonoBehaviour
{
    [Tooltip("Meestal: Samples/XR Interaction Toolkit/.../XR Interaction Simulator.prefab")]
    public GameObject simulatorPrefab;

#if UNITY_EDITOR
    void Awake()
    {
        if (simulatorPrefab == null || HasHeadset()) return;
        if (GameObject.Find(simulatorPrefab.name) != null) return;   // staat er al (bv. via de projectinstelling)
        var sim = Instantiate(simulatorPrefab);
        sim.name = simulatorPrefab.name;
    }

    // isDeviceActive is in Awake vaak nog false (bv. via Link als de bril nog niet op het hoofd staat).
    // De simulator zou dan de echte headset-tracking overnemen, dus kijk ook of OpenXR geladen is.
    static bool HasHeadset()
    {
        var manager = XRGeneralSettings.Instance != null ? XRGeneralSettings.Instance.Manager : null;
        return XRSettings.isDeviceActive || (manager != null && manager.activeLoader is OpenXRLoaderBase);
    }
#endif
}
