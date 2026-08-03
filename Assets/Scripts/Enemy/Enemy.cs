using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(Animator))]
public class Enemy : MonoBehaviour
{
    [Header("Target")]
    [SerializeField] private string playerTag = "Player";

    [Header("Detection (Aggro Area)")]
    [SerializeField] private float detectionRadius = 10f;
    [Tooltip("Enemy üzerinde otomatik bir SphereCollider (isTrigger) oluşturur/günceller.")]
    [SerializeField] private bool autoSetupDetectionTrigger = true;
    [SerializeField] private SphereCollider detectionTrigger;

    [Header("Ranges")]
    [SerializeField] private float attackRange = 1.8f;
    [SerializeField] private float keepDistanceWhileAttacking = 1.2f;

    [Header("Attack")]
    [SerializeField] private float attackCooldown = 1.2f;

    [Header("Animator Params")]
    [SerializeField] private string runningBool = "Running";
    [SerializeField] private string attackTrigger = "Attack";

    [Header("Avatar Mask / Layer")]
    [Tooltip("Attack animini oynattığın UpperBody layer index'i. (Base=0, UpperBody genelde 1)")]
    [SerializeField] private int upperBodyLayerIndex = 1;
    [Range(0f, 1f)]
    [SerializeField] private float upperBodyLayerWeight = 1f;

    [Header("Player Dizzy On Hit (Attack Anim End)")]
    [SerializeField] private bool playDizzyOnAttackEnd = true;
    [SerializeField] private float hitCheckExtraRange = 0.25f;
    [SerializeField] private float dizzyFadeIn = 0.12f;
    [SerializeField] private float dizzyHold = 0.35f;
    [SerializeField] private float dizzyFadeOut = 0.22f;

    [Header("Death VFX")]
    [SerializeField] private GameObject deathSmokePrefab;
    [SerializeField] private float smokeLifetime = 2.5f;
    [SerializeField] private Vector3 smokeOffset = new Vector3(0f, 0.6f, 0f);

    private Transform player;
    private NavMeshAgent agent;
    private Animator anim;

    private float nextAttackTime;
    private bool dead;

    // Detection state
    private bool hasTarget;

    // Dizzy
    private bool pendingAttackEndEvent;
    private PlayerDizzyEffectHDRP playerDizzy;

    private void Reset()
    {
        agent = GetComponent<NavMeshAgent>();
        anim = GetComponent<Animator>();

        if (autoSetupDetectionTrigger)
        {
            detectionTrigger = GetComponent<SphereCollider>();
            if (detectionTrigger == null) detectionTrigger = gameObject.AddComponent<SphereCollider>();
            detectionTrigger.isTrigger = true;
            detectionTrigger.radius = detectionRadius;
        }
    }

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        anim = GetComponent<Animator>();

        // UpperBody layer weight’i aç (Animator’da layer yoksa sorun olmaz)
        if (anim != null && upperBodyLayerIndex >= 0 && upperBodyLayerIndex < anim.layerCount)
            anim.SetLayerWeight(upperBodyLayerIndex, upperBodyLayerWeight);

        if (autoSetupDetectionTrigger)
        {
            if (detectionTrigger == null)
                detectionTrigger = GetComponent<SphereCollider>();

            if (detectionTrigger == null)
                detectionTrigger = gameObject.AddComponent<SphereCollider>();

            detectionTrigger.isTrigger = true;
            detectionTrigger.radius = detectionRadius;
        }
    }

    private void Start()
    {
        if (agent != null)
        {
            agent.stoppingDistance = Mathf.Max(0.05f, keepDistanceWhileAttacking);
            agent.isStopped = true;
            agent.ResetPath();
        }
    }

    private void Update()
    {
        if (dead) return;

        // Detection alanında değilse takip/attack yok
        if (!hasTarget || player == null)
        {
            StopChase();
            return;
        }

        if (!IsAgentReady())
        {
            SetRunning(false);
            return;
        }

        float dist = Vector3.Distance(transform.position, player.position);

        // Takip
        agent.isStopped = false;
        agent.SetDestination(player.position);

        bool isMoving = agent.velocity.sqrMagnitude > 0.05f;
        SetRunning(isMoving);

        // Attack range içindeyse: yürürken de saldırı tetikle (UpperBody layer’da oynar)
        if (dist <= attackRange)
        {
            FaceTarget(player.position);

            if (Time.time >= nextAttackTime)
            {
                anim.ResetTrigger(attackTrigger);
                anim.SetTrigger(attackTrigger);

                // Attack anim bitiş event'i geldiğinde bu saldırı için çalışsın
                pendingAttackEndEvent = true;

                nextAttackTime = Time.time + attackCooldown;
            }
        }
    }

    private void StopChase()
    {
        SetRunning(false);

        if (IsAgentReady())
        {
            agent.isStopped = true;
            agent.ResetPath();
        }
    }

    private bool IsAgentReady()
    {
        return agent != null && agent.enabled && agent.gameObject.activeInHierarchy && agent.isOnNavMesh;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (dead) return;
        if (!other.CompareTag(playerTag)) return;

        player = other.transform;
        hasTarget = true;

        // Player'da dizzy scripti varsa cache et
        playerDizzy = other.GetComponent<PlayerDizzyEffectHDRP>();

        if (IsAgentReady()) agent.isStopped = false;
    }

    private void OnTriggerExit(Collider other)
    {
        if (dead) return;
        if (!other.CompareTag(playerTag)) return;

        if (player != null && other.transform == player)
        {
            hasTarget = false;
            player = null;
            playerDizzy = null;
            pendingAttackEndEvent = false;
            StopChase();
        }
    }

    private void SetRunning(bool value)
    {
        if (anim != null)
            anim.SetBool(runningBool, value);
    }

    private void FaceTarget(Vector3 targetPos)
    {
        Vector3 dir = targetPos - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) return;

        Quaternion rot = Quaternion.LookRotation(dir);
        transform.rotation = Quaternion.Slerp(transform.rotation, rot, Time.deltaTime * 10f);
    }

    // ✅ Attack animasyonunun SONUNA Animation Event ekleyip bunu çağır.
    public void OnAttackAnimationEnd()
    {
        if (dead) return;
        if (!pendingAttackEndEvent) return;

        pendingAttackEndEvent = false;

        if (!playDizzyOnAttackEnd) return;
        if (player == null) return;

        float dist = Vector3.Distance(transform.position, player.position);
        if (dist > attackRange + hitCheckExtraRange) return;

        if (playerDizzy != null)
            playerDizzy.PlayDizzy(dizzyFadeIn, dizzyHold, dizzyFadeOut);
    }

    // ✅ Ray ile öldürmek için dışarıdan çağrılır
    public void Kill()
    {
        if (dead) return;
        dead = true;

        hasTarget = false;
        pendingAttackEndEvent = false;
        player = null;
        playerDizzy = null;

        if (agent != null)
        {
            if (agent.isOnNavMesh) agent.isStopped = true;
            agent.enabled = false;
        }

        SpawnDeathSmoke();
        Destroy(gameObject);
    }

    private void SpawnDeathSmoke()
    {
        if (deathSmokePrefab == null) return;

        Vector3 pos = transform.position + smokeOffset;
        GameObject fx = Instantiate(deathSmokePrefab, pos, Quaternion.identity);
        Destroy(fx, smokeLifetime);
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        detectionRadius = Mathf.Max(0.1f, detectionRadius);
        attackRange = Mathf.Max(0.1f, attackRange);
        keepDistanceWhileAttacking = Mathf.Max(0.05f, keepDistanceWhileAttacking);

        if (autoSetupDetectionTrigger)
        {
            if (detectionTrigger == null)
                detectionTrigger = GetComponent<SphereCollider>();

            if (detectionTrigger != null)
            {
                detectionTrigger.isTrigger = true;
                detectionTrigger.radius = detectionRadius;
            }
        }
    }
#endif

    private void OnDrawGizmosSelected()
    {
        // Detection
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectionRadius);

        // Attack
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, attackRange);

        // Keep Distance
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, Mathf.Max(0.05f, keepDistanceWhileAttacking));

        // Target line
        if (player != null)
        {
            Gizmos.color = Color.white;
            Gizmos.DrawLine(transform.position + Vector3.up * 0.2f, player.position + Vector3.up * 0.2f);
        }
    }
}
