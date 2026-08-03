using UnityEngine;

public class MouseLook : MonoBehaviour
{
    [Header("Mouse Settings")]
    [SerializeField] private float mouseSensivity = 100f;

    [Header("Smoothing")]
    [SerializeField] private float smoothTime = 0.03f;
    [SerializeField] private bool enableSmoothing = true;

    [Header("References")]
    [SerializeField] private Transform playerBody;
    [SerializeField] private PlayerMovement playerMovement;

    [Header("Camera Limits When Sitting")]
    [SerializeField] private float sitPitchMin = -30f;
    [SerializeField] private float sitPitchMax = 30f;
    [SerializeField] private float sitYawLimit = 60f;

    private float pitch;
    private float sitYaw;
    private float bodyYaw;

    // Smoothing variables
    private float smoothedMouseX;
    private float smoothedMouseY;
    private float mouseXVelocity;
    private float mouseYVelocity;        

    private void Awake()
    {
        ResolveRefs();
        SyncYawFromBody();
    }

    private void Start()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void LateUpdate()
    {
        // Pause durumunda hareket etme
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (playerMovement == null || playerBody == null)
        {
            ResolveRefs();
            SyncYawFromBody();
        }

        float rawMouseX = Input.GetAxis("Mouse X") * mouseSensivity * dt;
        float rawMouseY = Input.GetAxis("Mouse Y") * mouseSensivity * dt;

        // ✅ Mouse smoothing (akıcı kamera)
        float mouseX, mouseY;
        if (enableSmoothing && smoothTime > 0f)
        {
            smoothedMouseX = Mathf.SmoothDamp(smoothedMouseX, rawMouseX, ref mouseXVelocity, smoothTime, Mathf.Infinity, dt);
            smoothedMouseY = Mathf.SmoothDamp(smoothedMouseY, rawMouseY, ref mouseYVelocity, smoothTime, Mathf.Infinity, dt);
            mouseX = smoothedMouseX;
            mouseY = smoothedMouseY;
        }
        else
        {
            mouseX = rawMouseX;
            mouseY = rawMouseY;
        }

        pitch -= mouseY;

        bool sitting = (playerMovement != null && playerMovement.IsSitting);

        if (sitting)
        {
            pitch = Mathf.Clamp(pitch, sitPitchMin, sitPitchMax);

            sitYaw += mouseX;
            sitYaw = Mathf.Clamp(sitYaw, -sitYawLimit, sitYawLimit);

            transform.localRotation = Quaternion.Euler(pitch, sitYaw, 0f);
        }
        else
        {
            pitch = Mathf.Clamp(pitch, -90f, 90f);

            transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);

            if (playerBody != null)
            {
                bodyYaw += mouseX;
                playerBody.rotation = Quaternion.Euler(0f, bodyYaw, 0f);
            }

            sitYaw = 0f;
        }
    }

    private void ResolveRefs()
    {
        if (playerMovement == null)
            playerMovement = GetComponentInParent<PlayerMovement>();

        if (playerMovement == null)
        {
            var go = GameObject.FindGameObjectWithTag("Player");
            if (go != null) playerMovement = go.GetComponent<PlayerMovement>();
        }

        if (playerBody == null && playerMovement != null)
            playerBody = playerMovement.transform;

        if (playerBody == null)
        {
            var go = GameObject.FindGameObjectWithTag("Player");
            if (go != null) playerBody = go.transform;
        }
    }

    private void SyncYawFromBody()
    {
        if (playerBody != null)
            bodyYaw = playerBody.eulerAngles.y;
    }

    /// <summary>
    /// Smoothing değerlerini sıfırla (pause/resume için)
    /// </summary>
    public void ResetSmoothing()
    {
        smoothedMouseX = 0f;
        smoothedMouseY = 0f;
        mouseXVelocity = 0f;
        mouseYVelocity = 0f;
    }

    /// <summary>
    /// Dışarıdan (animasyon sonrası vb.) kameranın rotasyonunu senkronize etmek için kullanılır.
    /// Bu sayede animasyon bitince kamera zıplamaz.
    /// </summary>
    public void SyncRotation(Quaternion cameraLocalRotation)
    {
        Vector3 euler = cameraLocalRotation.eulerAngles;

        // Pitch (X ekseni) - -90 ile 90 arasına normalize et
        pitch = euler.x;
        if (pitch > 180f)
            pitch -= 360f;

        // Yaw (Y ekseni) - sitting için
        sitYaw = euler.y;
        if (sitYaw > 180f)
            sitYaw -= 360f;

        // Body yaw'ı da güncelle
        if (playerBody != null)
            bodyYaw = playerBody.eulerAngles.y;

        // Smoothing değerlerini sıfırla
        smoothedMouseX = 0f;
        smoothedMouseY = 0f;
        mouseXVelocity = 0f;
        mouseYVelocity = 0f;
    }

    /// <summary>
    /// Kameranın dikey (pitch) rotasyonunu sıfırlar (düz ileri bakar).
    /// Animasyon sonrası player'ı yeniden kontrol edilebilir yaparken kullanılır.
    /// </summary>
    public void ResetVerticalRotation()
    {
        pitch = 0f;
        sitYaw = 0f;

        // Smoothing değerlerini sıfırla
        ResetSmoothing();

        // Body yaw'ı player'ın mevcut rotasyonundan al
        if (playerBody != null)
            bodyYaw = playerBody.eulerAngles.y;

        // Kamera local rotasyonunu sıfırla
        transform.localRotation = Quaternion.Euler(0f, 0f, 0f);
    }

    /// <summary>
    /// Body yaw değerini player'ın mevcut rotasyonundan senkronize eder.
    /// Player rotasyonu dışarıdan değiştirildiğinde çağırılmalıdır.
    /// </summary>
    public void SyncBodyYaw()
    {
        if (playerBody != null)
            bodyYaw = playerBody.eulerAngles.y;
    }
}
