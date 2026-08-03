using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class DoorInteract : MonoBehaviour
{
    [Header("Door Settings")]
    [Tooltip("Kapı numarası (1, 2, 3...). Kapı 1 → ses Point 2'ye gider")]
    [SerializeField] private int doorNumber = 1;
    [Tooltip("Bu kapı açılabilir mi?")]
    [SerializeField] private bool canOpen = false;

    [Header("Haunted Sound")]
    [SerializeField] private HauntedSoundSource hauntedSoundSource;

    [Header("Audio")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip interactClip;

    [Header("Door Animation")]
    [SerializeField] private Animator doorAnimator;
    [SerializeField] private string openTrigger = "OpenDoor";

    [Header("Interaction")]
    [SerializeField] private float cooldown = 0.25f;

    [Header("Camera Animation (Optional)")]
    [Tooltip("Kapı açılınca kamera animasyonu çalsın mı?")]
    [SerializeField] private bool playCameraAnimation = false;
    [SerializeField] private Animator cameraAnimator;
    [SerializeField] private string cameraAnimTrigger = "EndAnimation";
    [SerializeField] private float cameraAnimDelay = 0f;
    [SerializeField] private float cameraAnimDuration = 3f;

    [Header("Player Control (Camera Anim)")]
    [SerializeField] private PlayerMovement playerMovement;
    [SerializeField] private MouseLook mouseLook;
    [SerializeField] private CinemachineFollowStabilizer cinemachineFollow;

    [Header("Scene Load (Optional)")]
    [SerializeField] private bool loadSceneAfter = false;
    [SerializeField] private int sceneIndex = 0;
    [SerializeField] private float sceneLoadDelay = 0f;

    private float nextTime;
    private bool used;

    public void Interact()
    {
        if (used) return;
        if (Time.time < nextTime) return;
        nextTime = Time.time + cooldown;

        used = true;

        // Etkileşim sesi
        if (audioSource != null && interactClip != null)
            audioSource.PlayOneShot(interactClip);

        // Kapı açılabiliyorsa animasyon çalıştır
        if (canOpen && doorAnimator != null)
            doorAnimator.SetTrigger(openTrigger);

        // Sesi ışınla
        if (hauntedSoundSource != null)
            hauntedSoundSource.TeleportFromDoor(doorNumber);

        // Kamera animasyonu
        if (playCameraAnimation)
            StartCoroutine(CameraAnimSequence());
        // Sadece sahne yükle (kamera anim yoksa)
        else if (loadSceneAfter)
            StartCoroutine(LoadSceneAfterDelay());
    }

    private IEnumerator CameraAnimSequence()
    {
        // Delay
        if (cameraAnimDelay > 0f)
            yield return new WaitForSeconds(cameraAnimDelay);

        // Referansları bul
        ResolveRefs();

        // Player durdur
        if (playerMovement != null)
        {
            playerMovement.SetMovementInputEnabled(false);
            playerMovement.SetCanMove(false);
        }

        // MouseLook kapat
        if (mouseLook != null)
            mouseLook.enabled = false;

        // CinemachineFollow kapat
        if (cinemachineFollow != null)
            cinemachineFollow.enabled = false;

        // Kamera animasyonu
        if (cameraAnimator != null)
        {
            cameraAnimator.enabled = true;
            if (!string.IsNullOrEmpty(cameraAnimTrigger))
                cameraAnimator.SetTrigger(cameraAnimTrigger);
        }

        // Animasyon süresi
        yield return new WaitForSeconds(cameraAnimDuration);

        // Sahne yükle
        if (loadSceneAfter)
        {
            if (sceneLoadDelay > 0f)
                yield return new WaitForSeconds(sceneLoadDelay);
            SceneManager.LoadScene(sceneIndex);
        }
    }

    private IEnumerator LoadSceneAfterDelay()
    {
        if (sceneLoadDelay > 0f)
            yield return new WaitForSeconds(sceneLoadDelay);
        SceneManager.LoadScene(sceneIndex);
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
    }
}
