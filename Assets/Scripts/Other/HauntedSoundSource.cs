using System.Collections;
using UnityEngine;

public class HauntedSoundSource : MonoBehaviour
{
    [Header("Audio")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip[] randomClips;

    [Header("Teleport Points")]
    [Tooltip("Sıralı noktalar: 0=Transform1, 1=Transform2, 2=Transform3...")]
    [SerializeField] private Transform[] points;

    [Header("Settings")]
    [SerializeField] private float delayBetweenClips = 0.1f;

    private int lastClipIndex = -1;
    private Coroutine loopCoroutine;

    private void Awake()
    {
        if (audioSource == null) audioSource = GetComponent<AudioSource>();
        if (audioSource != null)
        {
            audioSource.loop = false;
            audioSource.playOnAwake = false;
        }
    }

    private void Start()
    {
        // Başlangıçta ilk noktaya git
        TeleportToPoint(0);
        StartLoop();
    }

    private void OnEnable()
    {
        if (loopCoroutine == null) StartLoop();
    }

    private void OnDisable()
    {
        StopLoop();
    }

    private void StartLoop()
    {
        if (loopCoroutine != null) return;
        if (randomClips == null || randomClips.Length == 0) return;
        loopCoroutine = StartCoroutine(SoundLoop());
    }

    private void StopLoop()
    {
        if (loopCoroutine != null)
        {
            StopCoroutine(loopCoroutine);
            loopCoroutine = null;
        }
        if (audioSource != null) audioSource.Stop();
    }

    private IEnumerator SoundLoop()
    {
        while (true)
        {
            AudioClip clip = GetRandomClip();
            if (clip != null && audioSource != null)
            {
                audioSource.clip = clip;
                audioSource.Play();
                yield return new WaitForSeconds(clip.length + delayBetweenClips);
            }
            else
            {
                yield return new WaitForSeconds(0.5f);
            }
        }
    }

    private AudioClip GetRandomClip()
    {
        if (randomClips == null || randomClips.Length == 0) return null;

        int index;
        if (randomClips.Length == 1)
        {
            index = 0;
        }
        else
        {
            do { index = Random.Range(0, randomClips.Length); }
            while (index == lastClipIndex);
        }

        lastClipIndex = index;
        return randomClips[index];
    }

    /// <summary>
    /// Kapı numarasına göre ışınlan. Kapı 1 → Point 2, Kapı 2 → Point 3...
    /// </summary>
    public void TeleportFromDoor(int doorNumber)
    {
        int targetIndex = doorNumber; // Kapı 1 → index 1 (Point 2)
        TeleportToPoint(targetIndex);
    }

    public void TeleportToPoint(int index)
    {
        if (points == null || points.Length == 0) return;

        // Döngüsel - son noktadan sonra başa dön
        index = index % points.Length;

        if (points[index] == null) return;
        transform.position = points[index].position;
        transform.rotation = points[index].rotation;
    }
}
