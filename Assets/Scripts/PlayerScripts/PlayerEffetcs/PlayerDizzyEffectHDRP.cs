using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

public class PlayerDizzyEffectHDRP : MonoBehaviour
{
    [Header("HDRP Volume (Global / Local)")]
    [SerializeField] private Volume volume;

    [Header("Timings")]
    [SerializeField] private float fadeIn = 0.15f;
    [SerializeField] private float hold = 0.45f;
    [SerializeField] private float fadeOut = 0.25f;

    [Header("Post Process Targets")]
    [SerializeField] private float vignetteIntensityTarget = 0.45f;
    [SerializeField] private float bloomIntensityTarget = 1.2f;
    [SerializeField] private float postExposureTarget = -1.0f;

    [Tooltip("0-1 arası. Baş dönmesi hissini ciddi artırır.")]
    [SerializeField] private float chromaIntensityTarget = 0.25f;

    [Tooltip("Negatif değer genelde 'içe çekme' hissi verir. (-0.2 .. -0.4) iyi olur.")]
    [SerializeField] private float lensDistortionTarget = -0.25f;

    [Header("Optional: Panini Projection (HDRP)")]
    [SerializeField] private bool usePanini = true;

    [Tooltip("0-1 arası. Distortion gücü.")]
    [Range(0f, 1f)]
    [SerializeField] private float paniniDistanceTarget = 0.35f;

    [Tooltip("0-1 arası. 1 = kenara kadar crop, ama yüksek distance'ta merkezde hassasiyet kaybı olabilir.")]
    [Range(0f, 1f)]
    [SerializeField] private float paniniCropToFitTarget = 1.0f;

    [Header("Optional: Motion Blur (HDRP)")]
    [SerializeField] private bool useMotionBlur = false;
    [SerializeField] private float motionBlurIntensityTarget = 0.35f;

    [Header("Optional: Exposure Limits")]
    [SerializeField] private bool alsoChangeExposureLimits = true;
    [SerializeField] private float exposureLimitMinTarget = -3.0f;
    [SerializeField] private float exposureLimitMaxTarget = 1.0f;

    private Vignette vignette;
    private Bloom bloom;
    private ColorAdjustments color;
    private ChromaticAberration chroma;
    private LensDistortion distortion;
    private MotionBlur motionBlur;
    private Exposure exposure;
    private PaniniProjection panini;

    private bool originalsCached;
    private Coroutine routine;

    private bool vignetteOv, bloomOv, colorOv, chromaOv, distOv, motionOv;
    private bool exposureMinOv, exposureMaxOv;

    private bool paniniDistOv, paniniCropOv;

    private float vignetteOrig, bloomOrig, postExposureOrig;
    private float chromaOrig, distOrig, motionOrig;
    private float exposureMinOrig, exposureMaxOrig;

    private float paniniDistOrig, paniniCropOrig;

    private void Awake()
    {
        CacheVolumeComponents();
    }

    private void OnValidate()
    {
        if (volume != null) CacheVolumeComponents();
    }

    private void OnDisable()
    {
        StopAndReset();
    }

    private void CacheVolumeComponents()
    {
        originalsCached = false;

        if (volume == null) return;

        var profile = volume.profile;
        if (profile == null) return;

        profile.TryGet(out vignette);
        profile.TryGet(out bloom);
        profile.TryGet(out color);
        profile.TryGet(out chroma);
        profile.TryGet(out distortion);
        profile.TryGet(out motionBlur);
        profile.TryGet(out exposure);
        profile.TryGet(out panini);

        // Cache originals once
        if (vignette != null) { vignetteOv = vignette.intensity.overrideState; vignetteOrig = vignette.intensity.value; }
        if (bloom != null) { bloomOv = bloom.intensity.overrideState; bloomOrig = bloom.intensity.value; }
        if (color != null) { colorOv = color.postExposure.overrideState; postExposureOrig = color.postExposure.value; }
        if (chroma != null) { chromaOv = chroma.intensity.overrideState; chromaOrig = chroma.intensity.value; }
        if (distortion != null) { distOv = distortion.intensity.overrideState; distOrig = distortion.intensity.value; }
        if (motionBlur != null) { motionOv = motionBlur.intensity.overrideState; motionOrig = motionBlur.intensity.value; }

        if (exposure != null)
        {
            exposureMinOv = exposure.limitMin.overrideState;
            exposureMaxOv = exposure.limitMax.overrideState;
            exposureMinOrig = exposure.limitMin.value;
            exposureMaxOrig = exposure.limitMax.value;
        }

        if (panini != null)
        {
            paniniDistOv = panini.distance.overrideState;
            paniniCropOv = panini.cropToFit.overrideState;
            paniniDistOrig = panini.distance.value;
            paniniCropOrig = panini.cropToFit.value;
        }

        originalsCached = true;
    }

    public void PlayDizzy()
    {
        if (volume == null) return;
        if (!originalsCached) CacheVolumeComponents();

        if (routine != null)
        {
            StopCoroutine(routine);
            RestoreOriginals();
        }

        routine = StartCoroutine(DizzyRoutine());
    }

    // ✅ Enemy tarafının çağırdığı overload
    public void PlayDizzy(float customFadeIn, float customHold, float customFadeOut)
    {
        fadeIn = Mathf.Max(0f, customFadeIn);
        hold = Mathf.Max(0f, customHold);
        fadeOut = Mathf.Max(0f, customFadeOut);
        PlayDizzy();
    }

    public void StopAndReset()
    {
        if (routine != null) StopCoroutine(routine);
        routine = null;
        RestoreOriginals();
    }

    private IEnumerator DizzyRoutine()
    {
        // Enable overrides
        if (vignette != null) vignette.intensity.overrideState = true;
        if (bloom != null) bloom.intensity.overrideState = true;
        if (color != null) color.postExposure.overrideState = true;
        if (chroma != null) chroma.intensity.overrideState = true;
        if (distortion != null) distortion.intensity.overrideState = true;

        if (usePanini && panini != null)
        {
            panini.distance.overrideState = true;
            panini.cropToFit.overrideState = true;
        }

        if (useMotionBlur && motionBlur != null) motionBlur.intensity.overrideState = true;

        if (alsoChangeExposureLimits && exposure != null)
        {
            exposure.limitMin.overrideState = true;
            exposure.limitMax.overrideState = true;
        }

        // Fade in
        yield return Blend(0f, 1f, fadeIn);

        // Hold
        if (hold > 0f)
            yield return new WaitForSeconds(hold);

        // Fade out
        yield return Blend(1f, 0f, fadeOut);

        // Restore
        RestoreOriginals();
        routine = null;
    }

    private IEnumerator Blend(float from, float to, float duration)
    {
        if (duration <= 0f)
        {
            ApplyMix(to);
            yield break;
        }

        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            float a = Mathf.Clamp01(t / duration);
            float mix = Mathf.Lerp(from, to, a);

            ApplyMix(mix);
            yield return null;
        }

        ApplyMix(to);
    }

    private void ApplyMix(float mix)
    {
        if (vignette != null) vignette.intensity.value = Mathf.Lerp(vignetteOrig, vignetteIntensityTarget, mix);
        if (bloom != null) bloom.intensity.value = Mathf.Lerp(bloomOrig, bloomIntensityTarget, mix);
        if (color != null) color.postExposure.value = Mathf.Lerp(postExposureOrig, postExposureTarget, mix);
        if (chroma != null) chroma.intensity.value = Mathf.Lerp(chromaOrig, chromaIntensityTarget, mix);
        if (distortion != null) distortion.intensity.value = Mathf.Lerp(distOrig, lensDistortionTarget, mix);

        if (usePanini && panini != null)
        {
            panini.distance.value = Mathf.Lerp(paniniDistOrig, paniniDistanceTarget, mix);
            panini.cropToFit.value = Mathf.Lerp(paniniCropOrig, paniniCropToFitTarget, mix);
        }

        if (useMotionBlur && motionBlur != null)
            motionBlur.intensity.value = Mathf.Lerp(motionOrig, motionBlurIntensityTarget, mix);

        if (alsoChangeExposureLimits && exposure != null)
        {
            exposure.limitMin.value = Mathf.Lerp(exposureMinOrig, exposureLimitMinTarget, mix);
            exposure.limitMax.value = Mathf.Lerp(exposureMaxOrig, exposureLimitMaxTarget, mix);
        }
    }

    private void RestoreOriginals()
    {
        if (vignette != null) { vignette.intensity.value = vignetteOrig; vignette.intensity.overrideState = vignetteOv; }
        if (bloom != null) { bloom.intensity.value = bloomOrig; bloom.intensity.overrideState = bloomOv; }
        if (color != null) { color.postExposure.value = postExposureOrig; color.postExposure.overrideState = colorOv; }
        if (chroma != null) { chroma.intensity.value = chromaOrig; chroma.intensity.overrideState = chromaOv; }
        if (distortion != null) { distortion.intensity.value = distOrig; distortion.intensity.overrideState = distOv; }
        if (motionBlur != null) { motionBlur.intensity.value = motionOrig; motionBlur.intensity.overrideState = motionOv; }

        if (panini != null)
        {
            panini.distance.value = paniniDistOrig;
            panini.cropToFit.value = paniniCropOrig;
            panini.distance.overrideState = paniniDistOv;
            panini.cropToFit.overrideState = paniniCropOv;
        }

        if (exposure != null)
        {
            exposure.limitMin.value = exposureMinOrig;
            exposure.limitMax.value = exposureMaxOrig;
            exposure.limitMin.overrideState = exposureMinOv;
            exposure.limitMax.overrideState = exposureMaxOv;
        }
    }
}
