using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenuController : MonoBehaviour
{
    public enum MenuKey
    {
        None,
        Settings,
        Credits,
        HowToPlay
    }

    [Header("Play")]
    [SerializeField] private int playSceneIndex = 1;

    [Header("Menu Groups (A��lacak/Kapanacak Objeler)")]
    [SerializeField] private List<GameObject> settingsObjects = new List<GameObject>();
    [SerializeField] private List<GameObject> creditsObjects = new List<GameObject>();
    [SerializeField] private List<GameObject> howToPlayObjects = new List<GameObject>();

    [Header("Startup")]
    [SerializeField] private bool closeAllOnStart = true;

    [Header("Button Sound")]
    [SerializeField] private AudioSource buttonAudioSource;
    [SerializeField] private AudioClip buttonClickSound;

    private MenuKey currentOpen = MenuKey.None;

    private void Start()
    {
        // Mouse cursor'ı aktif et (oyundan dönünce kilitli kalmasın)
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (closeAllOnStart)
            CloseAllGroups();
        else
            currentOpen = DetectOpenGroup();
    }

    // --- UI Button Events ---

    public void OnPlay()
    {
        PlayButtonSound();
        SceneManager.LoadScene(playSceneIndex);
    }

    public void OnSettings()
    {
        PlayButtonSound();
        ShowOrToggle(MenuKey.Settings);
    }

    public void OnCredits()
    {
        PlayButtonSound();
        ShowOrToggle(MenuKey.Credits);
    }

    public void OnHowToPlay()
    {
        PlayButtonSound();
        ShowOrToggle(MenuKey.HowToPlay);
    }

    public void OnCloseAllPanels()
    {
        PlayButtonSound();
        CloseAllGroups();
    }

    public void OnQuit()
    {
        PlayButtonSound();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // --- Core Logic ---

    private void ShowOrToggle(MenuKey key)
    {
        bool isOpenNow = IsGroupOpen(key);

        // Ayn� butona tekrar bas�ld�ysa ve a��k durumdaysa -> kapat
        if (currentOpen == key && isOpenNow)
        {
            CloseAllGroups();
            return;
        }

        // De�ilse sadece bunu a�, di�erlerini kapat
        ShowOnly(key);
    }

    private void ShowOnly(MenuKey key)
    {
        SetGroupActive(settingsObjects, false);
        SetGroupActive(creditsObjects, false);
        SetGroupActive(howToPlayObjects, false);

        switch (key)
        {
            case MenuKey.Settings:
                SetGroupActive(settingsObjects, true);
                break;
            case MenuKey.Credits:
                SetGroupActive(creditsObjects, true);
                break;
            case MenuKey.HowToPlay:
                SetGroupActive(howToPlayObjects, true);
                break;
        }

        currentOpen = key;
    }

    private void CloseAllGroups()
    {
        SetGroupActive(settingsObjects, false);
        SetGroupActive(creditsObjects, false);
        SetGroupActive(howToPlayObjects, false);

        currentOpen = MenuKey.None;
    }

    // --- Helpers ---

    private void PlayButtonSound()
    {
        if (buttonClickSound != null && buttonAudioSource != null)
            buttonAudioSource.PlayOneShot(buttonClickSound);
    }

    private bool IsGroupOpen(MenuKey key)
    {
        switch (key)
        {
            case MenuKey.Settings: return AnyActive(settingsObjects);
            case MenuKey.Credits: return AnyActive(creditsObjects);
            case MenuKey.HowToPlay: return AnyActive(howToPlayObjects);
            default: return false;
        }
    }

    private bool AnyActive(List<GameObject> group)
    {
        if (group == null) return false;

        for (int i = 0; i < group.Count; i++)
        {
            var go = group[i];
            if (go != null && go.activeSelf) return true;
        }
        return false;
    }

    private void SetGroupActive(List<GameObject> group, bool active)
    {
        if (group == null) return;

        for (int i = 0; i < group.Count; i++)
        {
            var go = group[i];
            if (go != null) go.SetActive(active);
        }
    }

    // E�er closeAllOnStart = false ise ba�lang��ta hangisi a��k bulsun diye
    private MenuKey DetectOpenGroup()
    {
        if (AnyActive(settingsObjects)) return MenuKey.Settings;
        if (AnyActive(creditsObjects)) return MenuKey.Credits;
        if (AnyActive(howToPlayObjects)) return MenuKey.HowToPlay;
        return MenuKey.None;
    }

    public void SetPlaySceneIndex(int index)
    {
        playSceneIndex = index;
    }
}
