using UnityEngine;
using UnityEngine.AI;

public class NpcMovementAnimator : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private NavMeshAgent agent;
    [SerializeField] private Animator animator;

    [Header("Settings")]
    [SerializeField] private float moveThreshold = 0.05f;

    [Header("Footstep Audio")]
    [SerializeField] private AudioSource footstepSource;
    [SerializeField] private AudioClip[] footstepClips;
    [Tooltip("Kaç saniyede bir adım sesi çalsın")]
    [SerializeField] private float stepInterval = 0.5f;

    private static readonly int IsWalkingHash = Animator.StringToHash("IsWalking");
    private bool lastIsWalking;
    private float stepTimer;

    private void Reset()
    {
        agent = GetComponent<NavMeshAgent>();
        animator = GetComponentInChildren<Animator>();
    }

    private void Awake()
    {
        if (agent == null) agent = GetComponent<NavMeshAgent>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
    }

    private void OnDisable()
    {
        // Obje kapan�rken Update bir kez daha ko�sa bile parametre basmayal�m.
        lastIsWalking = false;
    }

    private void Update()
    {
        // Unity destroy s�recinde "fake null" olabildi�i i�in b�yle kontrol ediyoruz
        if (!agent || !animator) return;

        // Agent aktif de�ilse / component kapal�ysa hi� dokunma
        if (!agent.isActiveAndEnabled || !agent.gameObject.activeInHierarchy) return;

        // EN �NEML�S�: NavMesh �st�nde de�ilken isStopped �a��rma -> hata verdiren yer buras�
        if (!agent.isOnNavMesh) return;

        // Animator controller yoksa SetBool atmak "Animator is not playing..." �retebilir
        if (!animator.isActiveAndEnabled || animator.runtimeAnimatorController == null) return;

        float thrSqr = moveThreshold * moveThreshold;

        bool isWalking =
            !agent.isStopped &&
            agent.velocity.sqrMagnitude > thrSqr;

        // Her frame aynı değeri basmayalım
        if (isWalking != lastIsWalking)
        {
            animator.SetBool(IsWalkingHash, isWalking);
            lastIsWalking = isWalking;

            // Yürümeye başladığında timer sıfırla
            if (isWalking)
                stepTimer = 0f;
        }

        // Adım sesi
        HandleFootsteps(isWalking);
    }

    private void HandleFootsteps(bool isWalking)
    {
        if (!isWalking)
        {
            stepTimer = 0f;
            return;
        }

        stepTimer += Time.deltaTime;

        if (stepTimer >= stepInterval)
        {
            PlayFootstep();
            stepTimer = 0f;
        }
    }

    private void PlayFootstep()
    {
        if (footstepClips == null || footstepClips.Length == 0) return;
        if (footstepSource == null) return;

        AudioClip clip = footstepClips[Random.Range(0, footstepClips.Length)];
        footstepSource.PlayOneShot(clip);
    }
}
