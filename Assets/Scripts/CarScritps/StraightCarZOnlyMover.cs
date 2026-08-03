using System.Collections;
using UnityEngine;

public class StraightCarZOnlyMover : MonoBehaviour
{
    [Header("Players (Swap On Arrive)")]
    [SerializeField] private GameObject carPlayerObject;          // Araba giderken AKTİF
    [SerializeField] private PlayerMovement carPlayerMovement;    // Opsiyonel

    [SerializeField] private GameObject onFootPlayerObject;       // Araba durunca AKTİF
    [SerializeField] private PlayerMovement onFootPlayerMovement; // Opsiyonel

    [Header("Swap Settings")]
    [SerializeField] private bool placeOnFootPlayerAtCarPlayer = true;
    [SerializeField] private Transform onFootSpawnPoint; // Eğer set edilirse buraya koyar, yoksa carPlayer pozuna koyar
    [SerializeField] private bool detachCarPlayerOnArrive = true;

    [Header("Path")]
    [SerializeField] private Transform startPoint;
    [SerializeField] private Transform endPoint;

    [Header("Movement")]
    [SerializeField] private float moveSpeed = 4f;
    [SerializeField] private float arriveDistance = 0.05f;
    [SerializeField] private bool moveOnStart = false;

    [Header("Fade Transition")]
    [SerializeField] private ScreenFader screenFader;
    [SerializeField] private float fadeOutDuration = 0.35f;
    [SerializeField] private float blackHoldDuration = 0.05f;
    [SerializeField] private float fadeInDuration = 0.35f;

    [Header("Game Start Effect")]
    [SerializeField] private bool playStartFade = true;
    [SerializeField] private float startFadeInDuration = 1.2f;

    [Header("Start Eye Blink (2x)")]
    [SerializeField] private bool playStartBlink = true;
    [SerializeField] private int startBlinkCount = 2;
    [SerializeField] private float startBlinkDelay = 0.05f;      // Start fade'den sonra bekleme
    [SerializeField] private float blinkOutDuration = 0.08f;     // göz kapama
    [SerializeField] private float blinkHoldDuration = 0.04f;    // kapalı bekleme
    [SerializeField] private float blinkInDuration = 0.10f;      // göz açma
    [SerializeField] private float blinkDelayBetween = 0.08f;    // blinkler arası boşluk

    [Header("Ride Shake (inside car)")]
    [SerializeField] private Transform shakePivot;
    [SerializeField] private bool enableShake = true;
    [SerializeField] private float positionShakeAmount = 0.015f;
    [SerializeField] private float rotationShakeAmount = 0.8f;
    [SerializeField] private float shakeFrequency = 12f;
    [SerializeField] private float shakeWhenMovingMultiplier = 1f;

    [Header("Brake SFX")]
    [SerializeField] private float brakeTriggerDistance = 1f;
    [SerializeField] private AudioSource brakeAudioSource;
    [SerializeField] private AudioClip brakeClip;

    [Header("Stop These Sounds After Brake")]
    [SerializeField] private AudioSource[] soundsToStop;
    [SerializeField] private bool fadeStopSounds = true;
    [SerializeField] private float stopFadeDuration = 0.35f;

    [Header("After Brake Extra SFX")]
    [SerializeField] private AudioSource afterBrakeAudioSource;
    [SerializeField] private AudioClip afterBrakeClip;
    [SerializeField] private float afterBrakeDelay = 1f;

    private Vector3 shakePivotDefaultLocalPos;
    private Quaternion shakePivotDefaultLocalRot;

    private bool isMoving;
    private bool arrived;
    private float noiseSeed;

    private bool brakeTriggered;
    private Coroutine stopSoundsRoutine;
    private Coroutine startBlinkRoutine;

    private void Start()
    {
        noiseSeed = Random.Range(0f, 999f);

        if (shakePivot != null)
        {
            shakePivotDefaultLocalPos = shakePivot.localPosition;
            shakePivotDefaultLocalRot = shakePivot.localRotation;
        }

        // PlayerMovement verilmemişse otomatik yakala
        if (carPlayerMovement == null && carPlayerObject != null)
            carPlayerMovement = carPlayerObject.GetComponent<PlayerMovement>();

        if (onFootPlayerMovement == null && onFootPlayerObject != null)
            onFootPlayerMovement = onFootPlayerObject.GetComponent<PlayerMovement>();

        // Başlangıçta: araba player aktif, dışarıdaki pasif (istersen Inspector’dan değiştir)
        SetPlayersForMovingState();

        // Start fade (aynı kaldı)
        if (screenFader != null && playStartFade)
            screenFader.FadeIn(startFadeInDuration);

        // Start blink (2x)
        if (screenFader != null && playStartBlink && startBlinkCount > 0)
        {
            if (startBlinkRoutine != null) StopCoroutine(startBlinkRoutine);
            startBlinkRoutine = StartCoroutine(PlayStartBlinkSequence());
        }

        if (moveOnStart)
            Begin(true);
    }

    private void OnDisable()
    {
        if (startBlinkRoutine != null)
        {
            StopCoroutine(startBlinkRoutine);
            startBlinkRoutine = null;
        }
    }

    private IEnumerator PlayStartBlinkSequence()
    {
        // Start fade varsa onun bitmesini bekleyip blink'e başla
        float wait = 0f;
        if (playStartFade)
            wait = Mathf.Max(0f, startFadeInDuration);

        yield return new WaitForSeconds(wait + startBlinkDelay);

        for (int i = 0; i < startBlinkCount; i++)
        {
            if (screenFader == null) yield break;

            // Blink = hızlı karart + kısa bekle + hızlı aç
            screenFader.PlayFadeOutIn(blinkOutDuration, blinkHoldDuration, blinkInDuration, null);

            float total = blinkOutDuration + blinkHoldDuration + blinkInDuration;
            yield return new WaitForSeconds(total + blinkDelayBetween);
        }
    }

    private void Update()
    {
        if (isMoving)
        {
            CheckBrakeTrigger();
            MoveZOnly();
            ApplyShake();
        }
        else
        {
            ResetShakeSmooth();
        }
    }

    private void SetPlayersForMovingState()
    {
        if (carPlayerObject != null) carPlayerObject.SetActive(true);
        if (onFootPlayerObject != null) onFootPlayerObject.SetActive(false);

        if (carPlayerMovement != null) carPlayerMovement.SetCanMove(false);
        if (onFootPlayerMovement != null) onFootPlayerMovement.SetCanMove(false);
    }

    private void SetPlayersForOnFootState()
    {
        // OnFoot spawn konumu ayarla (istersen)
        if (placeOnFootPlayerAtCarPlayer && onFootPlayerObject != null)
        {
            Vector3 targetPos = onFootPlayerObject.transform.position;
            Quaternion targetRot = onFootPlayerObject.transform.rotation;

            if (onFootSpawnPoint != null)
            {
                targetPos = onFootSpawnPoint.position;
                targetRot = onFootSpawnPoint.rotation;
            }
            else if (carPlayerObject != null)
            {
                targetPos = carPlayerObject.transform.position;
                targetRot = carPlayerObject.transform.rotation;
            }

            onFootPlayerObject.transform.position = targetPos;
            onFootPlayerObject.transform.rotation = targetRot;
        }

        // Swap
        if (carPlayerObject != null) carPlayerObject.SetActive(false);
        if (onFootPlayerObject != null) onFootPlayerObject.SetActive(true);

        // Kontrolü dışarıdaki player’a ver
        if (onFootPlayerMovement != null)
            onFootPlayerMovement.SetCanMove(true);
    }

    private void CheckBrakeTrigger()
    {
        if (brakeTriggered || endPoint == null) return;

        float dz = Mathf.Abs(endPoint.position.z - transform.position.z);
        if (dz <= brakeTriggerDistance)
        {
            brakeTriggered = true;
            PlayBrakeAndStopSounds();
        }
    }

    private void PlayBrakeAndStopSounds()
    {
        if (brakeAudioSource != null)
        {
            if (brakeClip != null) brakeAudioSource.PlayOneShot(brakeClip);
            else brakeAudioSource.Play();
        }

        if (stopSoundsRoutine != null)
            StopCoroutine(stopSoundsRoutine);

        stopSoundsRoutine = StartCoroutine(StopSelectedSounds());
        StartCoroutine(PlayAfterBrakeSound());
    }

    private IEnumerator PlayAfterBrakeSound()
    {
        yield return new WaitForSeconds(afterBrakeDelay);

        if (afterBrakeAudioSource == null) yield break;

        if (afterBrakeClip != null)
            afterBrakeAudioSource.PlayOneShot(afterBrakeClip);
        else
            afterBrakeAudioSource.Play();
    }

    private IEnumerator StopSelectedSounds()
    {
        if (soundsToStop == null || soundsToStop.Length == 0) yield break;

        if (!fadeStopSounds || stopFadeDuration <= 0f)
        {
            for (int i = 0; i < soundsToStop.Length; i++)
            {
                if (soundsToStop[i] == null) continue;
                soundsToStop[i].Stop();
            }
            yield break;
        }

        float t = 0f;
        float[] startVolumes = new float[soundsToStop.Length];

        for (int i = 0; i < soundsToStop.Length; i++)
            startVolumes[i] = soundsToStop[i] != null ? soundsToStop[i].volume : 0f;

        while (t < stopFadeDuration)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / stopFadeDuration);

            for (int i = 0; i < soundsToStop.Length; i++)
            {
                if (soundsToStop[i] == null) continue;
                soundsToStop[i].volume = Mathf.Lerp(startVolumes[i], 0f, k);
            }

            yield return null;
        }

        for (int i = 0; i < soundsToStop.Length; i++)
        {
            if (soundsToStop[i] == null) continue;
            soundsToStop[i].Stop();
            soundsToStop[i].volume = startVolumes[i];
        }
    }

    private void MoveZOnly()
    {
        if (endPoint == null || arrived) return;

        Vector3 currentPos = transform.position;
        float targetZ = endPoint.position.z;
        float newZ = Mathf.MoveTowards(currentPos.z, targetZ, moveSpeed * Time.deltaTime);

        transform.position = new Vector3(currentPos.x, currentPos.y, newZ);

        if (Mathf.Abs(newZ - targetZ) <= arriveDistance)
        {
            transform.position = new Vector3(currentPos.x, currentPos.y, targetZ);
            arrived = true;
            OnArrive();
        }
    }

    private void OnArrive()
    {
        isMoving = false;

        // Hareket açık kalmasın
        if (carPlayerMovement != null) carPlayerMovement.SetCanMove(false);
        if (onFootPlayerMovement != null) onFootPlayerMovement.SetCanMove(false);

        if (screenFader != null)
            screenFader.PlayFadeOutIn(fadeOutDuration, blackHoldDuration, fadeInDuration, DoArriveActions);
        else
            DoArriveActions();
    }

    private void DoArriveActions()
    {
        if (detachCarPlayerOnArrive)
            DetachCarPlayerFromCarIfChild();

        // BURADA SWAP
        SetPlayersForOnFootState();
    }

    private void DetachCarPlayerFromCarIfChild()
    {
        if (carPlayerObject == null) return;

        if (carPlayerObject.transform.parent == transform)
            carPlayerObject.transform.SetParent(null, true);
    }

    private void ApplyShake()
    {
        if (!enableShake || shakePivot == null) return;

        float t = Time.time * shakeFrequency + noiseSeed;

        float nx = (Mathf.PerlinNoise(t, 0.1f) * 2f) - 1f;
        float ny = (Mathf.PerlinNoise(0.1f, t) * 2f) - 1f;
        float nr = (Mathf.PerlinNoise(t, t) * 2f) - 1f;

        float m = shakeWhenMovingMultiplier;

        Vector3 posOffset = new Vector3(nx, ny, 0f) * positionShakeAmount * m;
        Vector3 rotOffset = new Vector3(ny, nx, nr) * rotationShakeAmount * m;

        shakePivot.localPosition = shakePivotDefaultLocalPos + posOffset;
        shakePivot.localRotation = shakePivotDefaultLocalRot * Quaternion.Euler(rotOffset);
    }

    private void ResetShakeSmooth()
    {
        if (shakePivot == null) return;

        shakePivot.localPosition = Vector3.Lerp(shakePivot.localPosition, shakePivotDefaultLocalPos, 12f * Time.deltaTime);
        shakePivot.localRotation = Quaternion.Slerp(shakePivot.localRotation, shakePivotDefaultLocalRot, 12f * Time.deltaTime);
    }

    public void Begin(bool snapToStart)
    {
        if (startPoint == null || endPoint == null) return;

        if (snapToStart)
        {
            Vector3 pos = transform.position;
            transform.position = new Vector3(pos.x, pos.y, startPoint.position.z);
        }

        // Başlarken: araba player açık, dışarı player kapalı
        SetPlayersForMovingState();

        brakeTriggered = false;
        arrived = false;
        isMoving = true;
    }

    public void Stop()
    {
        isMoving = false;
    }
}
