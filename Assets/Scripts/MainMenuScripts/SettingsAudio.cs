using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.UI;

public class SettingsAudio : MonoBehaviour
{
    [Header("Audio Mixer")]
    [SerializeField] private AudioMixer audioMixer;

    [Header("Mixer Parameter Names")]
    [SerializeField] private string musicVolumeParam = "MusicVol";
    [SerializeField] private string sfxVolumeParam = "SFXVol";

    [Header("UI Sliders")]
    [SerializeField] private Slider musicSlider;
    [SerializeField] private Slider sfxSlider;

    private const float MIN_DB = -80f;
    private const string MUSIC_PREF = "MusicVolume";
    private const string SFX_PREF = "SFXVolume";

    private void Start()
    {
        // Kayıtlı ayarları yükle
        float savedMusic = PlayerPrefs.GetFloat(MUSIC_PREF, 0.75f);
        float savedSfx = PlayerPrefs.GetFloat(SFX_PREF, 0.75f);

        // Slider değerlerini ayarla
        if (musicSlider != null)
            musicSlider.value = savedMusic;

        if (sfxSlider != null)
            sfxSlider.value = savedSfx;

        // Mixer'a uygula
        ApplyMusicVolume(savedMusic);
        ApplySfxVolume(savedSfx);

        // Listener'ları bağla
        if (musicSlider != null)
            musicSlider.onValueChanged.AddListener(OnMusicSliderChanged);

        if (sfxSlider != null)
            sfxSlider.onValueChanged.AddListener(OnSfxSliderChanged);
    }

    public void OnMusicSliderChanged(float value)
    {
        ApplyMusicVolume(value);
        PlayerPrefs.SetFloat(MUSIC_PREF, value);
    }

    public void OnSfxSliderChanged(float value)
    {
        ApplySfxVolume(value);
        PlayerPrefs.SetFloat(SFX_PREF, value);
    }

    private void ApplyMusicVolume(float value)
    {
        if (audioMixer == null) return;
        float db = ValueToDecibel(value);
        audioMixer.SetFloat(musicVolumeParam, db);
    }

    private void ApplySfxVolume(float value)
    {
        if (audioMixer == null) return;
        float db = ValueToDecibel(value);
        audioMixer.SetFloat(sfxVolumeParam, db);
    }

    private float ValueToDecibel(float value)
    {
        if (value <= 0.0001f)
            return MIN_DB;
        return Mathf.Log10(value) * 20f;
    }
}
