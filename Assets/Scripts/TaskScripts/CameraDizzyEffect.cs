using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

public class CameraDizzyEffect : MonoBehaviour
{
    [Header("HDRP Volume (Global veya Local)")]
    [SerializeField] private Volume volume;

    [Header("Motion (Head Dizzy)")]
    [SerializeField] private float rollAmplitude = 3.5f;   // Z eðimi
    [SerializeField] private float rollFrequency = 1.2f;
    [SerializeField] private float yawAmplitude = 1.0f;    // hafif sað-sol
    [SerializeField] private float yawFrequency = 0.7f;

    [Header("Post Process Targets (Dizzy + Bayýlma)")]
    [SerializeField] private float vignetteTarget = 0.55f;
    [SerializeField] private float chromaTarget = 0.25f;
    [SerializeField] private float postExposureTarget = -1.2f; // ortamý karartýr
    [SerializeField] private float distortionTarget = -0.20f;

    [Header("Faint (Bayýlma) - Renk/Kontrast")]
    [SerializeField] private float saturationTarget = -80f; // -100..100
    [SerializeField] private float contrastTarget = -15f;   // -100..100

    [Header("Faint (Bayýlma) - FOV Daraltma")]
    [SerializeField] private Camera targetCamera;           // boþsa mainCamera denenir
    [SerializeField] private float fovTarget = 38f;         // ör: 60'tan 38'e düþür
    [SerializeField] private float fovEasePower = 2.2f;     // bayýlma þiddet eðrisi

    [Header("Faint (Bayýlma) - Ek Karartma (UI Overlay) [Opsiyonel]")]
    [SerializeField] private CanvasGroup blackOverlay;      // tam ekran siyah image üstüne CanvasGroup
    [SerializeField, Range(0f, 1f)] private float blackoutTarget = 0.75f;
    [SerializeField] private float blackoutPulseAmplitude = 0.06f;
    [SerializeField] private float blackoutPulseFrequency = 1.3f;

    private Vignette vignette;
    private ChromaticAberration chroma;
    private ColorAdjustments color;
    private LensDistortion distortion;

    private Coroutine routine;
    private Quaternion defaultLocalRot;

    // defaults
    private float v0, c0, e0, d0, s0, con0;
    private float defaultFov;
    private bool hasFov;

    private void Awake()
    {
        defaultLocalRot = transform.localRotation;

        if (targetCamera == null)
            targetCamera = Camera.main;

        if (targetCamera != null)
        {
            defaultFov = targetCamera.fieldOfView;
            hasFov = true;
        }

        if (volume != null && volume.profile != null)
        {
            volume.profile.TryGet(out vignette);
            volume.profile.TryGet(out chroma);
            volume.profile.TryGet(out color);
            volume.profile.TryGet(out distortion);

            v0 = vignette != null ? vignette.intensity.value : 0f;
            c0 = chroma != null ? chroma.intensity.value : 0f;
            e0 = color != null ? color.postExposure.value : 0f;
            d0 = distortion != null ? distortion.intensity.value : 0f;

            s0 = color != null ? color.saturation.value : 0f;
            con0 = color != null ? color.contrast.value : 0f;
        }

        if (blackOverlay != null)
            blackOverlay.alpha = 0f;
    }

    public void Play(float duration, float fadeIn = 0.35f, float fadeOut = 0.35f)
    {
        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(PlayRoutine(duration, fadeIn, fadeOut));
    }

    public void StopImmediately()
    {
        if (routine != null) StopCoroutine(routine);
        routine = null;

        SetPP(v0, c0, e0, d0, s0, con0);
        transform.localRotation = defaultLocalRot;

        if (hasFov) targetCamera.fieldOfView = defaultFov;
        if (blackOverlay != null) blackOverlay.alpha = 0f;
    }

    private IEnumerator PlayRoutine(float duration, float fadeIn, float fadeOut)
    {
        // Fade In
        float t = 0f;
        while (t < fadeIn)
        {
            float k = (fadeIn <= 0f) ? 1f : t / fadeIn;
            ApplyEffect(k);
            t += Time.deltaTime;
            yield return null;
        }

        // Hold
        float hold = Mathf.Max(0f, duration - fadeIn - fadeOut);
        t = 0f;
        while (t < hold)
        {
            ApplyEffect(1f);
            t += Time.deltaTime;
            yield return null;
        }

        // Fade Out
        t = 0f;
        while (t < fadeOut)
        {
            float k = (fadeOut <= 0f) ? 0f : 1f - (t / fadeOut);
            ApplyEffect(k);
            t += Time.deltaTime;
            yield return null;
        }

        // Reset
        SetPP(v0, c0, e0, d0, s0, con0);
        transform.localRotation = defaultLocalRot;

        if (hasFov) targetCamera.fieldOfView = defaultFov;
        if (blackOverlay != null) blackOverlay.alpha = 0f;

        routine = null;
    }

    private void ApplyEffect(float k)
    {
        // Bayýlma þiddeti: k büyüdükçe daha agresif (ease)
        float faint = Mathf.Pow(Mathf.Clamp01(k), Mathf.Max(0.01f, fovEasePower));

        // PP blend
        float v = Mathf.Lerp(v0, vignetteTarget, faint);
        float c = Mathf.Lerp(c0, chromaTarget, faint);
        float e = Mathf.Lerp(e0, postExposureTarget, faint);
        float d = Mathf.Lerp(d0, distortionTarget, faint);

        float s = Mathf.Lerp(s0, saturationTarget, faint);
        float con = Mathf.Lerp(con0, contrastTarget, faint);

        SetPP(v, c, e, d, s, con);

        // dizzy motion (k ile kýsýlý, faint ile de ölçeklenebilir)
        float roll = Mathf.Sin(Time.time * rollFrequency * Mathf.PI * 2f) * rollAmplitude * k;
        float yaw = Mathf.Sin(Time.time * yawFrequency * Mathf.PI * 2f) * yawAmplitude * k;
        transform.localRotation = defaultLocalRot * Quaternion.Euler(0f, yaw, roll);

        // FOV daraltma (önü “tam görememe”)
        if (hasFov)
            targetCamera.fieldOfView = Mathf.Lerp(defaultFov, fovTarget, faint);

        // UI karartma + nabýz (opsiyonel ama bayýlma hissini çok güçlendirir)
        if (blackOverlay != null)
        {
            float pulse = Mathf.Sin(Time.time * blackoutPulseFrequency * Mathf.PI * 2f) * blackoutPulseAmplitude;
            float a = Mathf.Clamp01(Mathf.Lerp(0f, blackoutTarget, faint) + pulse * faint);
            blackOverlay.alpha = a;
        }
    }

    private void SetPP(float v, float c, float e, float d, float s, float con)
    {
        if (vignette != null) vignette.intensity.value = v;
        if (chroma != null) chroma.intensity.value = c;
        if (color != null)
        {
            color.postExposure.value = e;
            color.saturation.value = s;
            color.contrast.value = con;
        }
        if (distortion != null) distortion.intensity.value = d;
    }
}
