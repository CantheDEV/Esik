using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class TaskTrigger : MonoBehaviour
{
    [SerializeField] private int triggerId = 1;
    [SerializeField] private TaskNpcDirector director;

    [Header("Player")]
    [SerializeField] private PlayerMovement playerMovement; // boşsa Player'dan bulur

    [Header("Phase 1: WASD Lock")]
    [SerializeField] private float lockDuration = 2f;

    [Header("Phase 2: Slow Walk (Run Off)")]
    [SerializeField] private float slowWalkSpeed = 3f;
    [SerializeField] private float slowDuration = 3f;
    [SerializeField] private bool disableRun = true;

    [Header("After")]
    [SerializeField] private bool restoreDefaultsAtEnd = true;

    [Header("Camera Effect (HDRP Only)")]
    [SerializeField] private CameraDizzyEffect cameraEffect;
    [SerializeField] private float effectFadeIn = 0.35f;
    [SerializeField] private float effectFadeOut = 0.35f;

    [Header("Sequence (Global Order)")]
    [SerializeField] private bool enforceSequence = true;     // sıra kuralı
    [SerializeField] private bool advanceSequenceOnFinish = true;
    [Tooltip("-1 => otomatik (triggerId + 1)")]
    [SerializeField] private int nextTaskIdAfterFinish = -1;

    [Header("Scene Load (Optional)")]
    [SerializeField] private bool loadSceneAfterThisTask = false;
    [SerializeField] private int sceneBuildIndex = 0;
    [Tooltip("Task bitince bu kadar saniye bekle, sonra sahneyi yükle.")]
    [SerializeField] private float sceneLoadDelay = 0f;

    [Header("Camera Animation (End Sequence)")]
    [Tooltip("CameraEffect başladığında kamera animasyonu çalsın mı")]
    [SerializeField] private bool playCameraAnimation = false;
    [Tooltip("CameraEffect başladıktan kaç saniye sonra animasyon başlasın")]
    [SerializeField] private float cameraAnimationDelay = 3f;
    [Tooltip("Kamera Animator (boşsa otomatik bulur)")]
    [SerializeField] private Animator cameraAnimator;
    [Tooltip("Animator trigger adı")]
    [SerializeField] private string cameraAnimTrigger = "EndAnimation";
    [Tooltip("Animasyon süresi (bu kadar bekler sonra sahne yükler)")]
    [SerializeField] private float cameraAnimationDuration = 3f;
    [Tooltip("MouseLook scripti (boşsa otomatik bulur)")]
    [SerializeField] private MouseLook mouseLook;
    [Tooltip("CinemachineFollowStabilizer (boşsa otomatik bulur)")]
    [SerializeField] private CinemachineFollowStabilizer cinemachineFollow;

    [Header("Camera Animation: After Finish")]
    [Tooltip("Kamera animasyonu bittikten sonra player kontrolünü geri aç")]
    [SerializeField] private bool restorePlayerControlAfterCameraAnim = false;
    [Tooltip("Player kontrolü geri açılmadan önce ek bekleme süresi")]
    [SerializeField] private float restoreControlDelay = 0f;

    [Header("Player Rotation After Camera Anim")]
    [Tooltip("Kontrol geri açıldığında player rotasyonunu ayarla")]
    [SerializeField] private bool setPlayerRotationAfterAnim = false;
    [Tooltip("Rotasyon modunu seç")]
    [SerializeField] private RotationMode rotationMode = RotationMode.ManualEuler;
    [Tooltip("Manuel Euler açıları (Y = yatay dönüş)")]
    [SerializeField] private Vector3 targetRotationEuler = Vector3.zero;
    [Tooltip("Hedef Transform (LookAtTarget modunda kullanılır)")]
    [SerializeField] private Transform lookAtTarget;
    [Tooltip("Sadece Y ekseninde dönsün (yatay)")]
    [SerializeField] private bool onlyYAxisRotation = true;

    public enum RotationMode
    {
        ManualEuler,    // Elle Vector3 gir
        LookAtTarget,   // Bir Transform'a bak
        CopyFromTransform // Başka bir Transform'un rotasyonunu kopyala
    }

    [Tooltip("CopyFromTransform modunda rotasyonu kopyalayacağı Transform")]
    [SerializeField] private Transform rotationSourceTransform;

    [Header("Audio (Optional)")]
    [Tooltip("Boşsa bu GameObject'ten AudioSource arar.")]
    [SerializeField] private AudioSource taskAudioSource;

    [Header("Audio: On Start")]
    [SerializeField] private AudioClip onStartClip;
    [SerializeField] private float onStartDelay = 0f;
    [SerializeField] private bool waitOnStartClip = false;

    [Header("Audio: After Lock (WASD unlock anı)")]
    [SerializeField] private AudioClip afterLockClip;
    [SerializeField] private float afterLockDelay = 0f;
    [SerializeField] private bool waitAfterLockClip = false;

    [Header("Audio: On Finish (Slow bitince)")]
    [SerializeField] private AudioClip onFinishClip;
    [SerializeField] private float onFinishDelay = 0f;
    [SerializeField] private bool waitOnFinishClip = false;

    [Header("Audio: External Source Control (Optional)")]
    [Tooltip("Task başlayınca dışarıdaki AudioSource(ları) kapatmak istiyorsan aç.")]
    [SerializeField] private bool disableExternalAudioOnStart = false;

    [Tooltip("Task başlayınca kapatılacak AudioSource(lar). Örn: Ambient/Music.")]
    [SerializeField] private AudioSource[] externalAudioSourcesToDisable;

    [Tooltip("True: AudioSource.enabled=false (tam kapat). False: sadece mute (sessize al).")]
    [SerializeField] private bool disableByDisablingComponent = true;

    [Tooltip("Task bitince dış AudioSource'ları eski haline döndür.")]
    [SerializeField] private bool restoreExternalAudioOnFinish = true;

    private bool[] _extPrevEnabled;
    private bool[] _extPrevMute;
    private float[] _extPrevVolume;

    private Coroutine routine;
    private bool hasTriggered;

    // Player içeride mi? (Task 1 bittiğinde Task 2 içindeysek otomatik başlatmak için)
    private bool playerInside;
    private Collider cachedPlayerCollider;

    // GLOBAL sıra durumu (tüm TaskTrigger'lar için ortak)
    private static int s_expectedTaskId = 1;
    private static bool s_anyTaskRunning = false;

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;

        playerInside = true;
        cachedPlayerCollider = other;

        // Anında uygunsa başlat
        TryStartTask(other);
    }

    private void OnTriggerStay(Collider other)
    {
        if (!playerInside) return;
        if (hasTriggered) return;
        if (!other.CompareTag("Player")) return;

        // Task 1 bittiğinde Task 2 içindeysek, sıra Task 2'ye gelince burada otomatik başlayacak
        TryStartTask(other);
    }

    private void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag("Player")) return;

        playerInside = false;
        if (cachedPlayerCollider == other)
            cachedPlayerCollider = null;
    }

    private void TryStartTask(Collider playerCol)
    {
        if (hasTriggered) return;

        // SIRA KURALI: beklenen task değilse ya da başka task çalışıyorsa tetikleme
        if (enforceSequence)
        {
            if (s_anyTaskRunning) return;
            if (triggerId != s_expectedTaskId) return;
        }

        hasTriggered = true;

        // Trigger'ı kapat (bir daha asla tetiklenmesin)
        var col = GetComponent<Collider>();
        if (col != null) col.enabled = false;

        if (enforceSequence)
            s_anyTaskRunning = true;

        if (director != null)
            director.RunStepsForTaskIndex(triggerId);

        var pm = playerMovement;
        if (pm == null)
        {
            pm = playerCol.GetComponent<PlayerMovement>();
            if (pm == null) pm = playerCol.GetComponentInParent<PlayerMovement>();
        }

        if (pm == null)
        {
            // player movement yoksa bile sırayı boşa kilitlemeyelim
            FinishSequenceIfNeeded();
            return;
        }

        if (routine != null) StopCoroutine(routine);

        // Olası önceki durumları temizle
        pm.SetMovementInputEnabled(true);
        pm.RestoreDefaultMovement();

        // Task başlarken dış AudioSource(ları) kapat
        DisableExternalAudioSourcesIfNeeded();

        // KAMERA EFEKTİ: lock + slow toplamı kadar
        float totalDuration = Mathf.Max(0f, lockDuration) + Mathf.Max(0f, slowDuration);
        if (cameraEffect != null)
            cameraEffect.Play(totalDuration, effectFadeIn, effectFadeOut);

        // Kamera animasyonu - cameraEffect ile aynı anda başlar (delay sonra tetiklenir)
        if (playCameraAnimation)
            StartCoroutine(CameraAnimationSequence(pm));

        routine = StartCoroutine(LockThenSlow(pm));
    }

    private IEnumerator LockThenSlow(PlayerMovement pm)
    {
        // AudioSource fallback
        var src = taskAudioSource != null ? taskAudioSource : GetComponent<AudioSource>();

        // (Opsiyonel) Start sesi
        yield return PlayClipIfAny(src, onStartClip, onStartDelay, waitOnStartClip);

        // Phase 1: WASD kapalı
        pm.SetMovementInputEnabled(false);

        float a = Mathf.Max(0f, lockDuration);
        if (a > 0f) yield return new WaitForSeconds(a);
        else yield return null;

        // (Opsiyonel) Lock sonrası ses
        yield return PlayClipIfAny(src, afterLockClip, afterLockDelay, waitAfterLockClip);

        // Phase 2: WASD aç, ama yavaş + koşma kapalı
        pm.SetMovementInputEnabled(true);
        pm.ApplySpeedLimit(slowWalkSpeed, disableRun);

        float b = Mathf.Max(0f, slowDuration);
        if (b > 0f) yield return new WaitForSeconds(b);
        else yield return null;

        if (restoreDefaultsAtEnd)
            pm.RestoreDefaultMovement();

        // (Opsiyonel) Finish sesi (sahne yüklemeden önce)
        yield return PlayClipIfAny(src, onFinishClip, onFinishDelay, waitOnFinishClip);

        // Task bitti => dış AudioSource'ları geri aç (istersen)
        RestoreExternalAudioSourcesIfNeeded();

        routine = null;

        // Task bitti => sıra ilerlet
        FinishSequenceIfNeeded();

        // İstenirse sahne yükle (efekt bitince direkt)
        if (loadSceneAfterThisTask)
        {
            float d = Mathf.Max(0f, sceneLoadDelay);
            if (d > 0f) yield return new WaitForSeconds(d);
            SceneManager.LoadScene(sceneBuildIndex);
        }
    }

    private IEnumerator CameraAnimationSequence(PlayerMovement pm)
    {
        // Belirlenen süre bekle
        if (cameraAnimationDelay > 0f)
            yield return new WaitForSeconds(cameraAnimationDelay);

        // Referansları bul
        ResolveCameraRefs();

        // Player'ı durdur
        if (pm != null)
        {
            pm.SetMovementInputEnabled(false);
            pm.SetCanMove(false);
        }

        // MouseLook kapat
        if (mouseLook != null)
            mouseLook.enabled = false;

        // CinemachineFollow kapat
        if (cinemachineFollow != null)
            cinemachineFollow.enabled = false;

        // Kamera animasyonu çal
        if (cameraAnimator != null && !string.IsNullOrEmpty(cameraAnimTrigger))
        {
            // Animator'ı etkinleştir (kapalı olabilir)
            cameraAnimator.enabled = true;

            // Trigger'ı resetle ve tekrar set et (önceki state'ten kalmış olabilir)
            cameraAnimator.ResetTrigger(cameraAnimTrigger);
            cameraAnimator.SetTrigger(cameraAnimTrigger);
        }

        // Animasyon bitene kadar bekle
        if (cameraAnimationDuration > 0f)
            yield return new WaitForSeconds(cameraAnimationDuration);

        // Animasyon bitti - player kontrolünü geri aç (isteğe bağlı)
        if (restorePlayerControlAfterCameraAnim)
        {
            // Ek bekleme süresi
            if (restoreControlDelay > 0f)
                yield return new WaitForSeconds(restoreControlDelay);

            // Player rotasyonunu ayarla
            if (setPlayerRotationAfterAnim && pm != null)
            {
                ApplyPlayerRotation(pm.transform);
            }

            // Player hareketi geri aç
            if (pm != null)
            {
                pm.SetCanMove(true);
                pm.SetMovementInputEnabled(true);
                pm.RestoreDefaultMovement();
            }

            // MouseLook geri aç
            if (mouseLook != null)
                mouseLook.enabled = true;

            // CinemachineFollow geri aç
            if (cinemachineFollow != null)
                cinemachineFollow.enabled = true;

            // Kamera Animator'ı kapat (idle pozisyonuna dönmesi için)
            if (cameraAnimator != null)
                cameraAnimator.enabled = false;
        }
    }

    private void ApplyPlayerRotation(Transform playerTransform)
    {
        if (playerTransform == null) return;

        Quaternion targetRot = Quaternion.identity;

        switch (rotationMode)
        {
            case RotationMode.ManualEuler:
                targetRot = Quaternion.Euler(targetRotationEuler);
                break;

            case RotationMode.LookAtTarget:
                if (lookAtTarget != null)
                {
                    Vector3 direction = lookAtTarget.position - playerTransform.position;
                    if (onlyYAxisRotation)
                        direction.y = 0f;
                    if (direction.sqrMagnitude > 0.001f)
                        targetRot = Quaternion.LookRotation(direction.normalized);
                }
                break;

            case RotationMode.CopyFromTransform:
                if (rotationSourceTransform != null)
                    targetRot = rotationSourceTransform.rotation;
                break;
        }

        // Sadece Y ekseni isteniyorsa
        if (onlyYAxisRotation && rotationMode != RotationMode.LookAtTarget)
        {
            Vector3 euler = targetRot.eulerAngles;
            euler.x = playerTransform.eulerAngles.x;
            euler.z = playerTransform.eulerAngles.z;
            targetRot = Quaternion.Euler(euler);
        }

        playerTransform.rotation = targetRot;

        // MouseLook'un rotasyonunu sıfırla ve body yaw'ı senkronize et
        if (mouseLook != null)
        {
            mouseLook.ResetVerticalRotation();
            mouseLook.SyncBodyYaw();
        }
    }

    private void ResolveCameraRefs()
    {
        Camera cam = Camera.main;

        if (mouseLook == null && cam != null)
        {
            mouseLook = cam.GetComponent<MouseLook>();
            if (mouseLook == null)
                mouseLook = FindFirstObjectByType<MouseLook>();
        }

        if (cinemachineFollow == null && cam != null)
        {
            cinemachineFollow = cam.GetComponent<CinemachineFollowStabilizer>();
            if (cinemachineFollow == null)
                cinemachineFollow = cam.GetComponentInParent<CinemachineFollowStabilizer>();
            if (cinemachineFollow == null)
                cinemachineFollow = FindFirstObjectByType<CinemachineFollowStabilizer>();
        }

        if (cameraAnimator == null && cam != null)
            cameraAnimator = cam.GetComponent<Animator>();
    }

    private static IEnumerator PlayClipIfAny(AudioSource src, AudioClip clip, float delay, bool waitForFinish)
    {
        if (clip == null) yield break;
        if (delay > 0f) yield return new WaitForSeconds(delay);

        if (src == null) yield break;

        // OneShot: mevcut çalan sesi kesmeden bindirir (SFX için ideal)
        src.PlayOneShot(clip);

        if (waitForFinish)
            yield return new WaitForSeconds(clip.length);
    }

    private void DisableExternalAudioSourcesIfNeeded()
    {
        if (!disableExternalAudioOnStart) return;
        if (externalAudioSourcesToDisable == null || externalAudioSourcesToDisable.Length == 0) return;

        int n = externalAudioSourcesToDisable.Length;
        _extPrevEnabled = new bool[n];
        _extPrevMute = new bool[n];
        _extPrevVolume = new float[n];

        for (int i = 0; i < n; i++)
        {
            var s = externalAudioSourcesToDisable[i];
            if (s == null) continue;

            _extPrevEnabled[i] = s.enabled;
            _extPrevMute[i] = s.mute;
            _extPrevVolume[i] = s.volume;

            // çalıyorsa kes
            s.Stop();

            if (disableByDisablingComponent)
                s.enabled = false;
            else
                s.mute = true;
        }
    }

    private void RestoreExternalAudioSourcesIfNeeded()
    {
        if (!restoreExternalAudioOnFinish) return;
        if (externalAudioSourcesToDisable == null || externalAudioSourcesToDisable.Length == 0) return;
        if (_extPrevEnabled == null || _extPrevMute == null || _extPrevVolume == null) return;

        int n = Mathf.Min(externalAudioSourcesToDisable.Length, _extPrevEnabled.Length);

        for (int i = 0; i < n; i++)
        {
            var s = externalAudioSourcesToDisable[i];
            if (s == null) continue;

            if (disableByDisablingComponent)
                s.enabled = _extPrevEnabled[i];

            s.mute = _extPrevMute[i];
            s.volume = _extPrevVolume[i];
        }
    }

    private void FinishSequenceIfNeeded()
    {
        if (!enforceSequence) return;

        s_anyTaskRunning = false;

        if (!advanceSequenceOnFinish) return;

        int nextId = (nextTaskIdAfterFinish > 0) ? nextTaskIdAfterFinish : (triggerId + 1);
        s_expectedTaskId = nextId;
    }

    // İstersen başka yerden set etmek için:
    public static void SetExpectedTaskId(int id)
    {
        s_expectedTaskId = Mathf.Max(1, id);
        s_anyTaskRunning = false;
    }

    private void OnDisable()
    {
        // Obje kapatılır/yok edilirse ve restore açık ise sesleri geri al
        RestoreExternalAudioSourcesIfNeeded();

        // Sequence kilitlenmesin
        if (enforceSequence)
            s_anyTaskRunning = false;
    }
}
