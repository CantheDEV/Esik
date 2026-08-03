using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Video;

public class SceneEndController : MonoBehaviour
{
    [Header("Timing")]
    [Tooltip("Sahne başladıktan kaç saniye sonra bitiş sekansı başlasın")]
    [SerializeField] private float timeUntilEnd = 60f;

    [Header("Camera Dizzy Effect")]
    [SerializeField] private CameraDizzyEffect cameraEffect;
    [SerializeField] private float effectFadeIn = 0.35f;
    [SerializeField] private float effectFadeOut = 0.35f;
    [Tooltip("Efekt süresi (0 = animasyon süresi kadar)")]
    [SerializeField] private float effectDuration = 0f;

    [Header("Camera Animation")]
    [Tooltip("Kamera Animator'ı (boşsa Main Camera'dan bulur)")]
    [SerializeField] private Animator cameraAnimator;
    [Tooltip("Çalınacak animasyon trigger adı")]
    [SerializeField] private string animationTrigger = "EndAnimation";
    [Tooltip("Animasyon süresi (bu kadar bekleyip sahne değişir)")]
    [SerializeField] private float animationDuration = 3f;

    [Header("Camera Control")]
    [Tooltip("Kapatılacak MouseLook scripti (boşsa otomatik bulur)")]
    [SerializeField] private MouseLook mouseLook;
    [Tooltip("Kapatılacak CinemachineFollowStabilizer (boşsa otomatik bulur)")]
    [SerializeField] private CinemachineFollowStabilizer cinemachineFollow;

    [Header("Player")]
    [Tooltip("Player hareketi (boşsa otomatik bulur)")]
    [SerializeField] private PlayerMovement playerMovement;

    [Header("Scene Transition")]
    [SerializeField] private int nextSceneIndex = 0;

    [Header("End Video")]
    [Tooltip("Sahne yüklenmeden önce oynatılacak video")]
    [SerializeField] private VideoPlayer endVideoPlayer;
    [SerializeField] private VideoClip endVideoClip;
    [Tooltip("Video için kullanılacak RawImage (UI üzerinde göstermek için)")]
    [SerializeField] private GameObject videoCanvas;
    [Tooltip("Video sırasında çalacak ses")]
    [SerializeField] private AudioClip videoAudioClip;
    [Tooltip("Video sesini çalacak AudioSource (boşsa otomatik oluşturulur)")]
    [SerializeField] private AudioSource videoAudioSource;

    [Header("Audio (Optional)")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip endClip;

    [Header("Debug")]
    [SerializeField] private bool debugMode = false;

    private bool hasTriggered;

    private void Awake()
    {
        // Referansları erken bul
        ResolveRefs();
    }

    private void Start()
    {
        StartCoroutine(WaitAndTriggerEnd());
    }

    private IEnumerator WaitAndTriggerEnd()
    {
        if (debugMode) Debug.Log($"[SceneEndController] {timeUntilEnd} saniye bekleniyor...");

        yield return new WaitForSeconds(timeUntilEnd);

        TriggerEnd();
    }

    private void TriggerEnd()
    {
        if (hasTriggered) return;
        hasTriggered = true;

        if (debugMode) Debug.Log("[SceneEndController] End sequence başladı!");

        // Referansları tekrar kontrol et
        ResolveRefs();

        StartCoroutine(EndSequence());
    }

    private IEnumerator EndSequence()
    {
        // Player'ı durdur
        if (playerMovement != null)
        {
            playerMovement.SetMovementInputEnabled(false);
            playerMovement.SetCanMove(false);
            if (debugMode) Debug.Log("[SceneEndController] Player durduruldu");
        }

        // MouseLook kapat
        if (mouseLook != null)
        {
            mouseLook.enabled = false;
            if (debugMode) Debug.Log("[SceneEndController] MouseLook kapatıldı");
        }

        // CinemachineFollow kapat
        if (cinemachineFollow != null)
        {
            cinemachineFollow.enabled = false;
            if (debugMode) Debug.Log("[SceneEndController] CinemachineFollow kapatıldı");
        }

        // Ses çal
        if (audioSource != null && endClip != null)
            audioSource.PlayOneShot(endClip);

        // Camera Dizzy Effect
        if (cameraEffect != null)
        {
            float duration = effectDuration > 0f ? effectDuration : animationDuration;
            cameraEffect.Play(duration, effectFadeIn, effectFadeOut);
            if (debugMode) Debug.Log($"[SceneEndController] CameraDizzyEffect başladı, süre: {duration}s");
        }

        // Kamera animasyonu çal
        if (cameraAnimator != null)
        {
            // Animator'ı aktif et
            cameraAnimator.enabled = true;

            if (!string.IsNullOrEmpty(animationTrigger))
            {
                cameraAnimator.SetTrigger(animationTrigger);
                if (debugMode) Debug.Log($"[SceneEndController] Animator trigger: {animationTrigger}");
            }
        }
        else
        {
            if (debugMode) Debug.LogWarning("[SceneEndController] cameraAnimator bulunamadı!");
        }

        // Animasyon bitene kadar bekle
        yield return new WaitForSeconds(animationDuration);

        // Video oynat
        if (endVideoPlayer != null && endVideoClip != null)
        {
            if (debugMode) Debug.Log("[SceneEndController] Video oynatılıyor...");

            // Tüm AudioSource'ları bul ve sustur
            AudioSource[] allAudioSources = FindObjectsByType<AudioSource>(FindObjectsSortMode.None);
            foreach (AudioSource audio in allAudioSources)
            {
                audio.Stop();
                audio.mute = true;
            }

            // AudioListener'ın sesini kapat (global ses)
            AudioListener.volume = 0f;

            if (debugMode) Debug.Log($"[SceneEndController] {allAudioSources.Length} AudioSource susturuldu");

            // Video canvas'ı aktif et
            if (videoCanvas != null)
                videoCanvas.SetActive(true);

            // Video ayarla ve oynat
            endVideoPlayer.clip = endVideoClip;
            endVideoPlayer.audioOutputMode = VideoAudioOutputMode.None; // Video'nun kendi sesini kapat
            endVideoPlayer.Prepare();

            // Video hazırlanana kadar bekle
            while (!endVideoPlayer.isPrepared)
            {
                yield return null;
            }

            endVideoPlayer.Play();

            // Özel sesi çal
            if (videoAudioClip != null)
            {
                // AudioSource yoksa oluştur
                if (videoAudioSource == null)
                {
                    videoAudioSource = gameObject.AddComponent<AudioSource>();
                }

                // Bu AudioSource'u aç ve sesi çal
                videoAudioSource.mute = false;
                videoAudioSource.volume = 1f;
                videoAudioSource.clip = videoAudioClip;
                videoAudioSource.Play();

                // AudioListener'ı tekrar aç (sadece bu ses için)
                AudioListener.volume = 1f;

                if (debugMode) Debug.Log("[SceneEndController] Video sesi çalıyor");
            }

            // Video bitene kadar bekle
            while (endVideoPlayer.isPlaying)
            {
                yield return null;
            }

            // Özel ses hala çalıyorsa bitene kadar bekle
            if (videoAudioSource != null && videoAudioSource.isPlaying)
            {
                while (videoAudioSource.isPlaying)
                {
                    yield return null;
                }
            }

            if (debugMode) Debug.Log("[SceneEndController] Video bitti");
        }

        if (debugMode) Debug.Log($"[SceneEndController] Sahne yükleniyor: {nextSceneIndex}");

        // Sahne yükle
        SceneManager.LoadScene(nextSceneIndex);
    }

    private void ResolveRefs()
    {
        Camera cam = Camera.main;

        // Camera Animator - öncelikli olarak bul
        if (cameraAnimator == null)
        {
            if (cam != null)
            {
                cameraAnimator = cam.GetComponent<Animator>();
                if (cameraAnimator == null)
                    cameraAnimator = cam.GetComponentInChildren<Animator>();
                if (cameraAnimator == null)
                    cameraAnimator = cam.GetComponentInParent<Animator>();
            }

            if (cameraAnimator == null)
                cameraAnimator = FindFirstObjectByType<Animator>();
        }

        // MouseLook
        if (mouseLook == null)
        {
            if (cam != null)
                mouseLook = cam.GetComponent<MouseLook>();
            if (mouseLook == null)
                mouseLook = FindFirstObjectByType<MouseLook>();
        }

        // CinemachineFollow
        if (cinemachineFollow == null)
        {
            if (cam != null)
            {
                cinemachineFollow = cam.GetComponent<CinemachineFollowStabilizer>();
                if (cinemachineFollow == null)
                    cinemachineFollow = cam.GetComponentInParent<CinemachineFollowStabilizer>();
            }
            if (cinemachineFollow == null)
                cinemachineFollow = FindFirstObjectByType<CinemachineFollowStabilizer>();
        }

        // PlayerMovement
        if (playerMovement == null)
        {
            var playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
                playerMovement = playerObj.GetComponent<PlayerMovement>();
            if (playerMovement == null)
                playerMovement = FindFirstObjectByType<PlayerMovement>();
        }

        if (debugMode)
        {
            Debug.Log($"[SceneEndController] Refs - Animator: {(cameraAnimator != null ? cameraAnimator.name : "NULL")}, " +
                      $"MouseLook: {(mouseLook != null)}, Player: {(playerMovement != null)}");
        }
    }

    // Inspector'dan veya başka scriptlerden manuel tetikle
    public void TriggerEndNow()
    {
        StopAllCoroutines();
        TriggerEnd();
    }
}
