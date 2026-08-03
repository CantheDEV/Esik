using System.Collections;
using UnityEngine;

public class SceneStartController : MonoBehaviour
{
    [Header("Camera Animation")]
    [SerializeField] private Animator cameraAnimator;
    [SerializeField] private string startAnimTrigger = "StartAnimation";
    [SerializeField] private float animationDuration = 3f;

    [Header("Player Control")]
    [SerializeField] private PlayerMovement playerMovement;
    [SerializeField] private MouseLook mouseLook;
    [SerializeField] private CinemachineFollowStabilizer cinemachineFollow;

    [Header("Camera Dizzy Effect (Optional)")]
    [SerializeField] private CameraDizzyEffect cameraEffect;
    [SerializeField] private float effectFadeIn = 0.35f;
    [SerializeField] private float effectFadeOut = 0.35f;

    [Header("Audio (Optional)")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip startClip;

    [Header("Settings")]
    [Tooltip("Animasyon başlamadan önce bekleme")]
    [SerializeField] private float startDelay = 0f;
    [Tooltip("Animasyon bittikten sonra oyuncuya kontrol vermeden önce bekleme")]
    [SerializeField] private float endDelay = 0f;

    [Header("Debug")]
    [SerializeField] private bool debugMode = false;

    [Header("Task Sequence")]
    [Tooltip("Bu sahne için başlangıç task ID'si. Sahne 2 için 2 girin.")]
    [SerializeField] private int startingTaskId = 1;

    private void Awake()
    {
        ResolveRefs();

        // Başlangıçta oyuncuyu durdur
        DisablePlayerControl();
    }

    private void Start()
    {
        // Task sırasını bu sahne için ayarla
        TaskTrigger.SetExpectedTaskId(startingTaskId);

        StartCoroutine(StartSequence());
    }

    private IEnumerator StartSequence()
    {
        // Başlangıç gecikmesi
        if (startDelay > 0f)
            yield return new WaitForSeconds(startDelay);

        if (debugMode) Debug.Log("[SceneStartController] Başlangıç animasyonu başlıyor...");

        // Ses çal
        if (audioSource != null && startClip != null)
            audioSource.PlayOneShot(startClip);

        // Camera Dizzy Effect
        if (cameraEffect != null)
        {
            cameraEffect.Play(animationDuration, effectFadeIn, effectFadeOut);
            if (debugMode) Debug.Log("[SceneStartController] CameraDizzyEffect başladı");
        }

        // Kamera animasyonu
        if (cameraAnimator != null)
        {
            cameraAnimator.enabled = true;
            if (!string.IsNullOrEmpty(startAnimTrigger))
            {
                cameraAnimator.SetTrigger(startAnimTrigger);
                if (debugMode) Debug.Log($"[SceneStartController] Animator trigger: {startAnimTrigger}");
            }
        }

        // Animasyon süresini bekle
        yield return new WaitForSeconds(animationDuration);

        // Bitiş gecikmesi
        if (endDelay > 0f)
            yield return new WaitForSeconds(endDelay);

        if (debugMode) Debug.Log("[SceneStartController] Animasyon bitti, oyuncu kontrolü aktif");

        // Oyuncuya kontrol ver
        EnablePlayerControl();
    }

    private void DisablePlayerControl()
    {
        if (playerMovement != null)
        {
            playerMovement.SetMovementInputEnabled(false);
            playerMovement.SetCanMove(false);
        }

        if (mouseLook != null)
            mouseLook.enabled = false;

        if (cinemachineFollow != null)
            cinemachineFollow.enabled = false;

        // Mouse'u gizle
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void EnablePlayerControl()
    {
        // MouseLook'u aç ve rotasyonu senkronize et
        if (mouseLook != null)
        {
            mouseLook.enabled = true;
            mouseLook.ResetSmoothing();

            // Kamera rotasyonunu senkronize et
            if (Camera.main != null)
                mouseLook.SyncRotation(Camera.main.transform.localRotation);
        }

        if (cinemachineFollow != null)
            cinemachineFollow.enabled = true;

        if (playerMovement != null)
        {
            playerMovement.SetCanMove(true);
            playerMovement.SetMovementInputEnabled(true);
        }
    }

    private void ResolveRefs()
    {
        Camera cam = Camera.main;

        if (cameraAnimator == null && cam != null)
        {
            cameraAnimator = cam.GetComponent<Animator>();
            if (cameraAnimator == null)
                cameraAnimator = cam.GetComponentInParent<Animator>();
        }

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
                cinemachineFollow = FindFirstObjectByType<CinemachineFollowStabilizer>();
        }

        if (playerMovement == null)
        {
            var player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
                playerMovement = player.GetComponent<PlayerMovement>();
            if (playerMovement == null)
                playerMovement = FindFirstObjectByType<PlayerMovement>();
        }

        if (debugMode)
        {
            Debug.Log($"[SceneStartController] Refs - Animator: {(cameraAnimator != null ? cameraAnimator.name : "NULL")}, " +
                      $"MouseLook: {(mouseLook != null)}, Player: {(playerMovement != null)}");
        }
    }
}
