using System.Collections;
using UnityEngine;

public class LevelStartController : MonoBehaviour
{
    [Header("Screen Fader (Göz Açma Efekti)")]
    [SerializeField] private ScreenFader screenFader;
    [SerializeField] private CanvasGroup fadeCanvasGroup;
    [SerializeField] private float fadeInDuration = 1.5f;

    [Header("Camera Animation")]
    [SerializeField] private bool playCameraAnimation = true;
    [SerializeField] private Animator cameraAnimator;
    [SerializeField] private string cameraAnimTrigger = "StartAnimation";
    [SerializeField] private float cameraAnimationDuration = 3f;

    [Header("Camera Start Position (Scene 2 için)")]
    [Tooltip("Kamerayı animasyonun ilk frame pozisyonunda başlat")]
    [SerializeField] private bool useCustomCameraStartPosition = false;
    [SerializeField] private Vector3 customCameraStartPosition = new Vector3(0.502f, 0.69f, 0.046f);
    [SerializeField] private Vector3 customCameraStartRotation = Vector3.zero;

    [Header("Player Control")]
    [SerializeField] private PlayerMovement playerMovement;
    [SerializeField] private MouseLook mouseLook;

    [Header("Timing")]
    [Tooltip("Tüm efektler bittikten sonra kontrolü vermeden önce ek bekleme")]
    [SerializeField] private float extraDelayBeforeControl = 0f;

    [Header("Cursor")]
    [SerializeField] private bool lockCursorOnStart = true;

    [Header("Task Sequence")]
    [Tooltip("Bu sahne için başlangıç task ID'si. Sahne 2 için 2 girin.")]
    [SerializeField] private int startingTaskId = 1;

    private void Awake()
    {
        // Referansları en erken buluyoruz
        FindReferences();

        // Ekranı hemen siyah yap (göz kapalı başlasın)
        if (fadeCanvasGroup != null)
        {
            fadeCanvasGroup.alpha = 1f;
            fadeCanvasGroup.blocksRaycasts = false;
        }
    }

    private void Start()
    {
        // Task sırasını bu sahne için ayarla
        TaskTrigger.SetExpectedTaskId(startingTaskId);

        // Başlangıçta kontrolü kapat
        DisablePlayerControl();

        // Kamera animasyonunu hemen başlat (sahne açılır açılmaz)
        if (playCameraAnimation && cameraAnimator != null && !string.IsNullOrEmpty(cameraAnimTrigger))
            cameraAnimator.SetTrigger(cameraAnimTrigger);

        // Göz açma efektini hemen başlat (kamera animasyonuyla birlikte)
        if (screenFader != null)
            screenFader.FadeIn(fadeInDuration);

        // Başlangıç sekansını başlat
        StartCoroutine(StartSequence());
    }

    private void FindReferences()
    {
        // ScreenFader
        if (screenFader == null)
            screenFader = FindFirstObjectByType<ScreenFader>();

        // ScreenFader'ın CanvasGroup'unu bul (kendisinde veya çocuğunda)
        if (fadeCanvasGroup == null && screenFader != null)
        {
            fadeCanvasGroup = screenFader.GetComponent<CanvasGroup>();
            if (fadeCanvasGroup == null)
                fadeCanvasGroup = screenFader.GetComponentInChildren<CanvasGroup>();
        }

        // Camera Animator
        if (cameraAnimator == null)
        {
            Camera cam = Camera.main;
            if (cam != null)
                cameraAnimator = cam.GetComponent<Animator>();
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

        // MouseLook
        if (mouseLook == null)
        {
            Camera cam = Camera.main;
            if (cam != null)
                mouseLook = cam.GetComponent<MouseLook>();
            if (mouseLook == null)
                mouseLook = FindFirstObjectByType<MouseLook>();
        }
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

        // Cursor'u kilitle
        if (lockCursorOnStart)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    private void EnablePlayerControl()
    {
        if (playerMovement != null)
        {
            playerMovement.SetMovementInputEnabled(true);
            playerMovement.SetCanMove(true);
        }

        if (mouseLook != null)
            mouseLook.enabled = true;
    }

    private IEnumerator StartSequence()
    {
        // En uzun süreyi bekle (fade veya animasyon)
        float waitTime = Mathf.Max(fadeInDuration, playCameraAnimation ? cameraAnimationDuration : 0f);
        yield return new WaitForSeconds(waitTime);

        // Ek bekleme
        if (extraDelayBeforeControl > 0f)
            yield return new WaitForSeconds(extraDelayBeforeControl);

        // Kontrolü oyuncuya ver
        EnablePlayerControl();
    }
}
