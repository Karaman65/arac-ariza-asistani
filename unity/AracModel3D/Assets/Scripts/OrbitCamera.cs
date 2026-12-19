using UnityEngine;

/// <summary>
/// Bir noktanın çevresinde dönen kamera. Dokunmayla: tek parmak sürükleme döndürür, iki parmak
/// kıstırma yakınlaştırır. Dokunulmadığı sürece yavaşça kendiliğinden döner.
/// </summary>
[RequireComponent(typeof(Camera))]
public class OrbitCamera : MonoBehaviour
{
    public float yaw = -60f;
    public float pitch = 30f;
    public float autoRotateDegreesPerSecond = 12f;
    public float minDistance = 0.3f;
    public float maxDistance = 12f;

    /// <summary>Küçük parçalara (buji, sensör) çok yaklaşılmasın; çevresi de görünsün.</summary>
    public float minPartFrameDistance = 0.6f;

    private Vector3 target;
    private float distance = 5f;
    private Vector3 targetGoal;
    private float distanceGoal = 5f;
    private bool userTouched;
    private Camera cam;

    void Awake()
    {
        cam = GetComponent<Camera>();
    }

    /// <summary>Kamerayı verilen sınırları ekrana sığacak şekilde konumlar (parçaya geçişli).</summary>
    public void Frame(Bounds bounds, bool whole)
    {
        if (cam == null) cam = GetComponent<Camera>();
        float radius = Mathf.Max(bounds.extents.magnitude, 0.01f);
        // Dikey ekranda dar olan yatay görüş açısıdır; ona göre sığdır.
        float vFov = cam.fieldOfView * Mathf.Deg2Rad;
        float hFov = 2f * Mathf.Atan(Mathf.Tan(vFov / 2f) * cam.aspect);
        float fit = radius / Mathf.Sin(Mathf.Min(vFov, hFov) / 2f);
        float d = whole ? fit : Mathf.Max(fit * 2.5f, minPartFrameDistance);

        targetGoal = bounds.center;
        if (whole) maxDistance = Mathf.Max(maxDistance, d * 1.5f);
        distanceGoal = Mathf.Clamp(d, minDistance, maxDistance);
        if (whole)
        {
            // İlk açılışta geçiş yapma; doğrudan yerleş.
            target = targetGoal;
            distance = distanceGoal;
        }
    }

    void LateUpdate()
    {
        HandleTouch();
        if (!userTouched) yaw += autoRotateDegreesPerSecond * Time.deltaTime;

        float k = 1f - Mathf.Exp(-6f * Time.deltaTime);
        target = Vector3.Lerp(target, targetGoal, k);
        distance = Mathf.Lerp(distance, distanceGoal, k);

        var rot = Quaternion.Euler(pitch, yaw, 0f);
        transform.position = target + rot * new Vector3(0f, 0f, -distance);
        transform.rotation = rot;
    }

    private void HandleTouch()
    {
        if (Input.touchCount == 1)
        {
            var t = Input.GetTouch(0);
            if (t.phase == TouchPhase.Moved)
            {
                userTouched = true;
                float s = 180f / Screen.width;
                yaw += t.deltaPosition.x * s;
                pitch = Mathf.Clamp(pitch - t.deltaPosition.y * s, -10f, 85f);
            }
        }
        else if (Input.touchCount == 2)
        {
            userTouched = true;
            var a = Input.GetTouch(0);
            var b = Input.GetTouch(1);
            float prev = ((a.position - a.deltaPosition) - (b.position - b.deltaPosition)).magnitude;
            float now = (a.position - b.position).magnitude;
            if (prev > 1f && now > 1f)
            {
                distanceGoal = Mathf.Clamp(distanceGoal * prev / now, minDistance, maxDistance);
            }
        }
    }
}
