using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

/// <summary>
/// AR kamerasını telefonun ARCore'dan gelen konumuna taşır. AR Foundation'ın önerdiği TrackedPoseDriver yeni Input
/// System'i ister; projede yalnızca eski Input Manager açık (dokunma ve IMGUI düğmeleri onunla çalışıyor). Konum burada
/// doğrudan motorun XR cihaz arayüzünden okunur, giriş ayarı değişmez. (Eski ARPoseDriver bileşeni cihazı statik
/// alanda saklıyor: AR kapanıp yeniden açılınca kamera takip etmezdi.)
/// </summary>
[DefaultExecutionOrder(-30000)] // konumu kullanan betiklerden önce
public class ArKamerasi : MonoBehaviour
{
    private readonly List<InputDevice> devices = new List<InputDevice>();
    private InputDevice device;

    void OnEnable() => Application.onBeforeRender += Apply;

    void OnDisable() => Application.onBeforeRender -= Apply;

    void Update() => Apply();

    /// <summary>
    /// Çizimden hemen önce bir kez daha: kamera görüntüsü bu karenin ARSession.Update'inde yenilenir, konum da aynı
    /// görüntününki olmalı. Yoksa model görüntünün bir kare gerisinden gelir, hareket ederken yüzer gibi durur.
    /// </summary>
    private void Apply()
    {
        if (!device.isValid && !FindDevice()) return;
        if (TryGetPose(device, out var position, out var rotation)) transform.SetLocalPositionAndRotation(position, rotation);
    }

    private bool FindDevice()
    {
        InputDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.TrackedDevice, devices);
        foreach (var d in devices)
        {
            if (!TryGetPose(d, out _, out _)) continue;
            device = d;
            return true;
        }
        return false;
    }

    private static bool TryGetPose(InputDevice d, out Vector3 position, out Quaternion rotation)
    {
        rotation = Quaternion.identity;
        return (d.TryGetFeatureValue(CommonUsages.colorCameraPosition, out position)
                && d.TryGetFeatureValue(CommonUsages.colorCameraRotation, out rotation))
               || (d.TryGetFeatureValue(CommonUsages.centerEyePosition, out position)
                   && d.TryGetFeatureValue(CommonUsages.centerEyeRotation, out rotation));
    }
}
