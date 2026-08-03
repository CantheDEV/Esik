using UnityEngine;
using UnityEngine.SceneManagement;

public class PauseMenuController : MonoBehaviour
{
    [Header("Pause Menu")]
    [SerializeField] private GameObject pauseMenuPanel;

    [Header("Scene Indices")]
    [SerializeField] private int mainMenuSceneIndex = 0;

    [Header("Player (Optional - otomatik bulur)")]
    [SerializeField] private MouseLook mouseLook;
    [SerializeField] private PlayerMovement playerMovement;
    [SerializeField] private Animator cameraAnimator;

    [Header("Audio")]
    [SerializeField] private AudioSource buttonAudioSource;
    [SerializeField] private AudioClip buttonClickSound;

    private bool isPaused;
    private bool mouseLookWasEnabled;
    private bool playerMovementWasEnabled;
    private bool cameraAnimatorWasEnabled;
    private Quaternion savedCameraRotation;

    private void Start()
    {
        FindPlayerRefs();
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
            TogglePause();
    }

    private void FindPlayerRefs()
    {
        Camera cam = Camera.main;

        if (mouseLook == null)
        {
            if (cam != null)
                mouseLook = cam.GetComponent<MouseLook>();
            if (mouseLook == null)
                mouseLook = FindFirstObjectByType<MouseLook>();
        }

        if (cameraAnimator == null && cam != null)
        {
            cameraAnimator = cam.GetComponent<Animator>();
        }

        if (playerMovement == null)
        {
            var playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
                playerMovement = playerObj.GetComponent<PlayerMovement>();
            if (playerMovement == null)
                playerMovement = FindFirstObjectByType<PlayerMovement>();
        }
    }

    public void TogglePause()
    {
        if (isPaused)
            ResumeGame();
        else
            PauseGame();
    }

    public void PauseGame()
    {
        isPaused = true;
        Time.timeScale = 0f;
        AudioListener.pause = true;

        // Kamera rotasyonunu kaydet
        Camera cam = Camera.main;
        if (cam != null)
            savedCameraRotation = cam.transform.localRotation;

        // Kamera ve hareket scriptlerini durdur
        if (mouseLook != null)
        {
            mouseLookWasEnabled = mouseLook.enabled;
            mouseLook.enabled = false;
        }

        if (cameraAnimator != null)
        {
            cameraAnimator.keepAnimatorStateOnDisable = true;
            cameraAnimatorWasEnabled = cameraAnimator.enabled;
            cameraAnimator.enabled = false;
        }

        if (playerMovement != null)
        {
            playerMovementWasEnabled = playerMovement.enabled;
            playerMovement.enabled = false;
        }

        if (pauseMenuPanel != null)
            pauseMenuPanel.SetActive(true);

        // Mouse'u göster
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void ResumeGame()
    {
        isPaused = false;
        Time.timeScale = 1f;
        AudioListener.pause = false;

        // Kamera ve hareket scriptlerini geri aç
        if (cameraAnimator != null)
        {
            cameraAnimator.enabled = cameraAnimatorWasEnabled;
        }

        // Kamera rotasyonunu geri yükle (animator'dan sonra, mouseLook'tan önce)
        Camera cam = Camera.main;
        if (cam != null)
            cam.transform.localRotation = savedCameraRotation;

        if (mouseLook != null)
        {
            mouseLook.SyncRotation(savedCameraRotation);
            mouseLook.enabled = mouseLookWasEnabled;
        }

        if (playerMovement != null)
            playerMovement.enabled = playerMovementWasEnabled;

        if (pauseMenuPanel != null)
            pauseMenuPanel.SetActive(false);

        // Mouse'u gizle (FPS oyunu için)
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    // --- Button Events ---

    public void OnResumeButton()
    {
        PlayButtonSound();
        ResumeGame();
    }

    public void OnRestartButton()
    {
        PlayButtonSound();
        Time.timeScale = 1f;
        AudioListener.pause = false;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void OnMainMenuButton()
    {
        PlayButtonSound();
        Time.timeScale = 1f;
        AudioListener.pause = false;
        SceneManager.LoadScene(mainMenuSceneIndex);
    }

    private void PlayButtonSound()
    {
        if (buttonClickSound != null && buttonAudioSource != null)
            buttonAudioSource.PlayOneShot(buttonClickSound);
    }

    private void OnDisable()
    {
        // Script kapanırsa oyunu devam ettir
        Time.timeScale = 1f;
        AudioListener.pause = false;
    }
}
