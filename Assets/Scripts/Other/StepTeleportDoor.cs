using UnityEngine;

public class StepMoveSoundObject : MonoBehaviour
{
    [Header("Move This Object")]
    [Tooltip("Boşsa kendi transformunu taşır.")]
    [SerializeField] private Transform objectToMove;

    [Header("Path Points (1 -> 2 -> 3 -> ... )")]
    [Tooltip("Sıralı noktalar. 0 index=1.nokta, 1 index=2.nokta...")]
    [SerializeField] private Transform[] points;

    [Tooltip("Başlangıçta objectToMove'u points[0]'a koysun mu?")]
    [SerializeField] private bool placeAtFirstPointOnStart = true;

    [Header("Per-Point Random Sounds")]
    [Tooltip("Her nokta için ayrı clip listesi. Boyut, points sayısı ile aynı olmalı.")]
    [SerializeField] private AudioClipListPerPoint[] perPointClips;

    [SerializeField] private AudioSource audioSource;
    [Tooltip("Teleporttan sonra mı çalsın? (genelde evet)")]
    [SerializeField] private bool playSoundAfterMove = true;

    [Header("Interaction")]
    [SerializeField] private float cooldown = 0.25f;
    [Tooltip("Mouse ile objeye tıklayınca çalışsın mı? (Collider şart)")]
    [SerializeField] private bool allowMouseClick = true;

    [System.Serializable]
    public class AudioClipListPerPoint
    {
        public AudioClip[] clips;
    }

    private int currentIndex = 0;
    private float nextUseTime = 0f;

    private void Reset()
    {
        if (audioSource == null) audioSource = GetComponent<AudioSource>();
        objectToMove = transform;
    }

    private void Awake()
    {
        if (objectToMove == null) objectToMove = transform;
    }

    private void Start()
    {
        if (placeAtFirstPointOnStart && points != null && points.Length > 0 && points[0] != null)
        {
            MoveToIndex(0, playSoundAfterMove);
        }
    }

    private void OnMouseDown()
    {
        if (!allowMouseClick) return;
        Interact();
    }

    // ✅ PlayerMovement ray / DoorInteract gibi sistemler burayı çağırabilir
    public void Interact()
    {
        if (Time.time < nextUseTime) return;
        nextUseTime = Time.time + cooldown;

        if (points == null || points.Length == 0) return;
        if (objectToMove == null) return;

        int nextIndex = currentIndex + 1;
        if (nextIndex >= points.Length) nextIndex = 0; // döngü (istemiyorsan kaldırırız)

        MoveToIndex(nextIndex, playSoundAfterMove);
    }

    private void MoveToIndex(int index, bool playSound)
    {
        if (index < 0 || index >= points.Length) return;
        if (points[index] == null) return;

        objectToMove.SetPositionAndRotation(points[index].position, points[index].rotation);
        currentIndex = index;

        if (playSound)
            PlayRandomClipForPoint(index);
    }

    private void PlayRandomClipForPoint(int index)
    {
        if (audioSource == null) return;
        if (perPointClips == null || perPointClips.Length == 0) return;
        if (index < 0 || index >= perPointClips.Length) return;

        AudioClip[] clips = perPointClips[index].clips;
        if (clips == null || clips.Length == 0) return;

        AudioClip chosen = clips[Random.Range(0, clips.Length)];
        if (chosen != null) audioSource.PlayOneShot(chosen);
    }

    // İstersen dışarıdan ayarlamak için:
    public void SetCurrentIndex(int index)
    {
        if (points == null || points.Length == 0) { currentIndex = 0; return; }
        currentIndex = Mathf.Clamp(index, 0, points.Length - 1);
    }
}
