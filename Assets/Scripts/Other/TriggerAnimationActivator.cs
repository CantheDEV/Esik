using System;
using System.Collections;
using UnityEngine;

public class TriggerAnimationActivator : MonoBehaviour
{
    [Serializable]
    public class AnimationTarget
    {
        [Tooltip("Animasyon oynatılacak GameObject")]
        public GameObject targetObject;

        [Tooltip("Animator bileşeni (boşsa targetObject'ten alınır)")]
        public Animator animator;

        [Tooltip("Tetiklenecek Animator Trigger adı")]
        public string triggerName = "Play";

        [Tooltip("Bu animasyon için gecikme süresi (saniye)")]
        public float delay = 0f;

        [Tooltip("Animasyondan önce GameObject'i aktif et")]
        public bool activateObjectFirst = false;

        [Tooltip("Animasyon yerine bool parameter kullan")]
        public bool useBoolInstead = false;

        [Tooltip("Bool değeri (useBoolInstead true ise)")]
        public bool boolValue = true;
    }

    [Serializable]
    public class SetActiveTarget
    {
        [Tooltip("Aktif/Deaktif edilecek GameObject")]
        public GameObject targetObject;

        [Tooltip("True = SetActive(true), False = SetActive(false)")]
        public bool setActive = true;

        [Tooltip("Bu işlem için gecikme süresi (saniye)")]
        public float delay = 0f;
    }

    [Header("Trigger Settings")]
    [Tooltip("Sadece bu tag'e sahip objeler tetikleyebilir")]
    [SerializeField] private string triggerTag = "Player";

    [Tooltip("Sadece bir kez tetiklenebilir mi?")]
    [SerializeField] private bool triggerOnce = true;

    [Tooltip("Tetiklendikten sonra bu collider'ı kapat")]
    [SerializeField] private bool disableColliderAfterTrigger = true;

    [Header("Animation Targets")]
    [Tooltip("Tetiklenecek animasyonlar listesi")]
    [SerializeField] private AnimationTarget[] animationTargets;

    [Header("SetActive Targets")]
    [Tooltip("Aktif/Deaktif edilecek objeler listesi (animasyon olmadan)")]
    [SerializeField] private SetActiveTarget[] setActiveTargets;

    [Header("Audio (Optional)")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip triggerSound;
    [SerializeField] private float audioDelay = 0f;

    [Header("Debug")]
    [SerializeField] private bool showDebugLogs = false;

    private bool hasTriggered = false;

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag(triggerTag)) return;

        if (triggerOnce && hasTriggered) return;

        hasTriggered = true;

        if (showDebugLogs)
            Debug.Log($"[TriggerAnimationActivator] {gameObject.name} triggered by {other.name}");

        // Collider'ı kapat
        if (disableColliderAfterTrigger)
        {
            var col = GetComponent<Collider>();
            if (col != null) col.enabled = false;
        }

        // Ses çal
        if (triggerSound != null)
            StartCoroutine(PlaySoundWithDelay());

        // Animasyonları tetikle
        if (animationTargets != null && animationTargets.Length > 0)
        {
            foreach (var target in animationTargets)
            {
                if (target != null && target.targetObject != null)
                    StartCoroutine(TriggerAnimation(target));
            }
        }

        // SetActive hedeflerini işle
        if (setActiveTargets != null && setActiveTargets.Length > 0)
        {
            foreach (var target in setActiveTargets)
            {
                if (target != null && target.targetObject != null)
                    StartCoroutine(ProcessSetActive(target));
            }
        }
    }

    private IEnumerator PlaySoundWithDelay()
    {
        if (audioDelay > 0f)
            yield return new WaitForSeconds(audioDelay);

        var src = audioSource != null ? audioSource : GetComponent<AudioSource>();
        if (src != null && triggerSound != null)
            src.PlayOneShot(triggerSound);
    }

    private IEnumerator TriggerAnimation(AnimationTarget target)
    {
        // Delay
        if (target.delay > 0f)
            yield return new WaitForSeconds(target.delay);

        // GameObject'i aktif et
        if (target.activateObjectFirst && !target.targetObject.activeSelf)
            target.targetObject.SetActive(true);

        // Animator bul
        Animator anim = target.animator;
        if (anim == null)
            anim = target.targetObject.GetComponent<Animator>();

        if (anim == null)
        {
            if (showDebugLogs)
                Debug.LogWarning($"[TriggerAnimationActivator] {target.targetObject.name} has no Animator!");
            yield break;
        }

        // Animator'ı aktif et
        if (!anim.enabled)
            anim.enabled = true;

        // Trigger veya Bool kullan
        if (target.useBoolInstead)
        {
            if (HasParameter(anim, target.triggerName))
            {
                anim.SetBool(target.triggerName, target.boolValue);
                if (showDebugLogs)
                    Debug.Log($"[TriggerAnimationActivator] Set bool '{target.triggerName}' = {target.boolValue} on {target.targetObject.name}");
            }
        }
        else
        {
            if (HasParameter(anim, target.triggerName))
            {
                anim.SetTrigger(target.triggerName);
                if (showDebugLogs)
                    Debug.Log($"[TriggerAnimationActivator] Triggered '{target.triggerName}' on {target.targetObject.name}");
            }
        }
    }

    private IEnumerator ProcessSetActive(SetActiveTarget target)
    {
        // Delay
        if (target.delay > 0f)
            yield return new WaitForSeconds(target.delay);

        target.targetObject.SetActive(target.setActive);

        if (showDebugLogs)
            Debug.Log($"[TriggerAnimationActivator] SetActive({target.setActive}) on {target.targetObject.name}");
    }

    /// <summary>
    /// Dışarıdan manuel tetikleme için
    /// </summary>
    public void ActivateManually()
    {
        if (triggerOnce && hasTriggered) return;

        hasTriggered = true;

        if (showDebugLogs)
            Debug.Log($"[TriggerAnimationActivator] {gameObject.name} manually activated");

        if (triggerSound != null)
            StartCoroutine(PlaySoundWithDelay());

        if (animationTargets != null && animationTargets.Length > 0)
        {
            foreach (var target in animationTargets)
            {
                if (target != null && target.targetObject != null)
                    StartCoroutine(TriggerAnimation(target));
            }
        }

        if (setActiveTargets != null && setActiveTargets.Length > 0)
        {
            foreach (var target in setActiveTargets)
            {
                if (target != null && target.targetObject != null)
                    StartCoroutine(ProcessSetActive(target));
            }
        }
    }

    /// <summary>
    /// Animator'da belirtilen parametrenin var olup olmadığını kontrol eder
    /// </summary>
    private bool HasParameter(Animator animator, string paramName)
    {
        if (animator == null || string.IsNullOrEmpty(paramName)) return false;

        foreach (AnimatorControllerParameter param in animator.parameters)
        {
            if (param.name == paramName)
                return true;
        }

        if (showDebugLogs)
            Debug.LogWarning($"[TriggerAnimationActivator] Parameter '{paramName}' not found in {animator.name}");

        return false;
    }

    /// <summary>
    /// Trigger durumunu sıfırla (tekrar tetiklenebilir yap)
    /// </summary>
    public void ResetTrigger()
    {
        hasTriggered = false;

        var col = GetComponent<Collider>();
        if (col != null) col.enabled = true;

        if (showDebugLogs)
            Debug.Log($"[TriggerAnimationActivator] {gameObject.name} reset");
    }
}
