using UnityEngine;

/// <summary>
/// Bir noktanın çevresinde dönen kamera. Dokunmayla: tek parmak sürükleme döndürür, iki parmak
/// kıstırma yakınlaştırır. Parça vurgulanınca önce bütün araç kısa bir an görünür, sonra kamera
/// yumuşak bir geçişle parçaya yaklaşır. Dokunma bırakıldıktan birkaç saniye sonra kendiliğinden
/// dönüş yavaşça hızlanarak yeniden başlar.
/// </summary>
[RequireComponent(typeof(Camera))]
public class OrbitCamera : MonoBehaviour
{
    /// <summary>Başlangıç açısı; sahne kurulurken aracın yönünden hesaplanır (sol ön çapraz).</summary>
    public float yaw = 50f;
    public float pitch = 30f;
    public float minDistance = 0.3f;
    public float maxDistance = 12f;

    /// <summary>Küçük parçalara (buji, sensör) çok yaklaşılmasın; çevresi de görünsün.</summary>
    public float minPartFrameDistance = 0.6f;

    [Header("Kendiliğinden dönüş")]
    public float autoRotateDegreesPerSecond = 10f;
    /// <summary>Son dokunmadan bu kadar saniye sonra dönüş yeniden başlar.</summary>
    public float idleSecondsBeforeAutoRotate = 3f;
    /// <summary>Dönüş hızının sıfırdan tam hıza çıkma süresi (ani başlamasın).</summary>
    public float autoRotateRampSeconds = 1.5f;

    [Header("Parçaya geçiş")]
    /// <summary>Geçişten önce bütün aracın görüneceği süre (parçanın araçtaki yeri anlaşılsın).</summary>
    public float partFlyDelay = 0.5f;
    public float partFlySeconds = 1.3f;

    // Işıklar kameraya göre döner: araç hangi açıdan görülürse görülsün ana ışık izleyicinin önünden,
    // mavi kenar ışığı aracın arkasından gelir (dünyada sabit olsaydı arkadan bakınca kenar ışığı ön ışık olurdu).
    [Header("Işıklar")]
    public Light keyLight;
    public Light rimLight;
    /// <summary>Ana ışık: (yukarıdan açı, kamera yönüne göre dönüş). 25° → izleyicinin sol önünden.</summary>
    public Vector2 keyAngles = new Vector2(40f, 25f);
    /// <summary>Kenar ışığı: 205° → aracın sağ arkasından kameraya doğru; alçak açı kenarları yakalar.</summary>
    public Vector2 rimAngles = new Vector2(15f, 205f);

    private Vector3 target;
    private float distance = 5f;
    private Vector3 targetGoal;
    private float distanceGoal = 5f;
    private float lastTouchTime = float.NegativeInfinity;
    private float rotateSpeed;
    private Camera cam;

    private bool flying;
    private float flyStart;
    private float flySeconds = 1f;
    private Vector3 flyFromTarget;
    private float flyFromDistance;

    void Awake()
    {
        cam = GetComponent<Camera>();
    }

    /// <summary>
    /// Kamerayı verilen sınırları ekrana sığacak şekilde konumlar. Bütün araç için doğrudan yerleşir;
    /// parça için kısa bir beklemeden sonra yumuşak geçişle yaklaşır.
    /// </summary>
    public void Frame(Bounds bounds, bool whole)
    {
        if (whole)
        {
            // İlk açılışta geçiş yapma; doğrudan yerleş.
            SetGoal(bounds, true);
            flying = false;
            target = targetGoal;
            distance = distanceGoal;
        }
        else FlyTo(bounds, false, partFlySeconds, partFlyDelay);
    }

    /// <summary>Verilen sınırlara <paramref name="seconds"/> sürede yumuşak geçiş (patlatılmış görünümle birlikte).</summary>
    public void FlyTo(Bounds bounds, bool whole, float seconds, float delay = 0f)
    {
        SetGoal(bounds, whole);
        flying = true;
        flyStart = Time.time + delay;
        flySeconds = seconds;
        flyFromTarget = target;
        flyFromDistance = distance;
    }

    private void SetGoal(Bounds bounds, bool whole)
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
    }

    void LateUpdate()
    {
        HandleTouch();

        float dt = Time.deltaTime;
        bool idle = Time.time - lastTouchTime > idleSecondsBeforeAutoRotate;
        float goalSpeed = idle ? autoRotateDegreesPerSecond : 0f;
        rotateSpeed = Mathf.MoveTowards(rotateSpeed, goalSpeed,
            autoRotateDegreesPerSecond / Mathf.Max(autoRotateRampSeconds, 0.01f) * dt);
        yaw += rotateSpeed * dt;

        if (flying)
        {
            float t = Mathf.Clamp01((Time.time - flyStart) / Mathf.Max(flySeconds, 0.01f));
            float s = t * t * t * (t * (6f * t - 15f) + 10f); // smootherstep: başı ve sonu yumuşak
            target = Vector3.Lerp(flyFromTarget, targetGoal, s);
            // Uzaklık logaritmik ölçekte değişir: 5 m'den 0,6 m'ye yaklaşırken son kısım hızlanmış görünmez.
            distance = Mathf.Exp(Mathf.Lerp(Mathf.Log(flyFromDistance), Mathf.Log(distanceGoal), s));
            if (t >= 1f) flying = false;
        }
        else
        {
            float k = 1f - Mathf.Exp(-8f * dt); // kıstırma ile yakınlaştırmayı yumuşatır
            target = Vector3.Lerp(target, targetGoal, k);
            distance = Mathf.Lerp(distance, distanceGoal, k);
        }
        Apply();
    }

    /// <summary>Geçişi beklemeden hedefe yerleşir (Editor önizlemesi için).</summary>
    public void SnapNow()
    {
        flying = false;
        target = targetGoal;
        distance = distanceGoal;
        Apply();
    }

    private void Apply()
    {
        var rot = Quaternion.Euler(pitch, yaw, 0f);
        transform.position = target + rot * new Vector3(0f, 0f, -distance);
        transform.rotation = rot;
        if (keyLight) keyLight.transform.rotation = Quaternion.Euler(keyAngles.x, yaw + keyAngles.y, 0f);
        if (rimLight) rimLight.transform.rotation = Quaternion.Euler(rimAngles.x, yaw + rimAngles.y, 0f);
    }

    private void HandleTouch()
    {
        if (Input.touchCount == 0) return;
        // Parmak ekrandayken kendiliğinden dönüş hemen durur (sürüklemeyle çekişmesin).
        lastTouchTime = Time.time;
        rotateSpeed = 0f;

        if (Input.touchCount == 1)
        {
            var t = Input.GetTouch(0);
            if (t.phase == TouchPhase.Moved)
            {
                float s = 180f / Screen.width;
                yaw += t.deltaPosition.x * s;
                // Alt sınır 3°: kamera zeminin altına inmesin.
                pitch = Mathf.Clamp(pitch - t.deltaPosition.y * s, 3f, 85f);
            }
        }
        else if (Input.touchCount == 2)
        {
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
