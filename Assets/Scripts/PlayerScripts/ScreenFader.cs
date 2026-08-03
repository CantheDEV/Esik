using System;
using System.Collections;
using UnityEngine;

public class ScreenFader : MonoBehaviour
{
    [SerializeField] private CanvasGroup canvasGroup;

    private Coroutine current;

    private void Awake()
    {
        if (canvasGroup != null)
        {
            canvasGroup.alpha = 1f;
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;
        }
    }

    public void FadeIn(float duration)
    {
        if (canvasGroup == null) return;

        if (current != null) StopCoroutine(current);
        current = StartCoroutine(FadeTo(0f, duration, true));
    }

    public void FadeOut(float duration)
    {
        if (canvasGroup == null) return;

        if (current != null) StopCoroutine(current);
        current = StartCoroutine(FadeTo(1f, duration, true));
    }

    public void PlayFadeOutIn(float fadeOutDuration, float blackHoldDuration, float fadeInDuration, Action onBlack = null)
    {
        if (canvasGroup == null) return;

        if (current != null) StopCoroutine(current);
        current = StartCoroutine(FadeRoutine(fadeOutDuration, blackHoldDuration, fadeInDuration, onBlack));
    }

    private IEnumerator FadeRoutine(float fadeOutDuration, float blackHoldDuration, float fadeInDuration, Action onBlack)
    {
        canvasGroup.blocksRaycasts = true;

        yield return FadeTo(1f, fadeOutDuration, false);

        onBlack?.Invoke();

        if (blackHoldDuration > 0f)
            yield return new WaitForSeconds(blackHoldDuration);

        yield return FadeTo(0f, fadeInDuration, false);

        canvasGroup.blocksRaycasts = false;
        current = null;
    }

    private IEnumerator FadeTo(float target, float duration, bool finishClearCoroutine)
    {
        float start = canvasGroup.alpha;

        if (duration <= 0f)
        {
            canvasGroup.alpha = target;
            if (finishClearCoroutine) current = null;
            yield break;
        }

        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / duration);
            canvasGroup.alpha = Mathf.Lerp(start, target, k);
            yield return null;
        }

        canvasGroup.alpha = target;
        if (finishClearCoroutine) current = null;
    }
}
