using System;
using System.Collections;
using UnityEngine;

public class PlayerMovement : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform groundCheck;
    [SerializeField] private LayerMask groundMask;

    [Header("Hand Items (Start False)")]
    [SerializeField] private GameObject torchObject;
    [SerializeField] private GameObject swordObject;

    [Header("Audio")]
    [SerializeField] private AudioSource footstepSource;
    [SerializeField] private AudioSource actionSource;
    [SerializeField] private AudioClip[] footstepClips;
    [SerializeField] private AudioClip attackClip;

    [Header("Variables")]
    [SerializeField] private float speed = 12f;
    [SerializeField] private float runSpeed = 18f;
    [SerializeField] private float gravity = -9.8f;
    [SerializeField] private float groundDistance = 0.4f;

    [Header("Movement Smoothing")]
    [SerializeField] private float accelerationTime = 0.15f;
    [SerializeField] private float decelerationTime = 0.12f;

    [Header("Movement Control")]
    [SerializeField] private bool canMove = true;

    [Header("Animation Smoothing")]
    [SerializeField] private float animationDampTime = 0.12f;

    [Header("Footstep Settings")]
    [SerializeField] private float walkStepInterval = 0.5f;
    [SerializeField] private float runStepInterval = 0.3f;

    [Header("Input Lock")]
    [SerializeField] private bool movementInputEnabled = true;

    [Header("Sword Ray Attack")]
    [SerializeField] private Transform attackRayOrigin;   // öneri: Main Camera
    [SerializeField] private float swordRayRange = 2.5f;
    [SerializeField] private float swordHitDelay = 0.5f;
    [SerializeField] private LayerMask enemyRayMask = ~0;
    [SerializeField] private bool drawDebugRay = false;

    [Header("Interact (Pickup)")]
    [SerializeField] private KeyCode pickupKey = KeyCode.E;
    [SerializeField] private float pickupRayRange = 2.5f;
    [SerializeField] private LayerMask pickupRayMask = ~0;
    [Tooltip("Pickup animasyonu ne kadar sürüyorsa o kadar ver (anim bitince item aktif olacak)")]
    [SerializeField] private float pickupApplyDelay = 0.6f;

    [Header("Attack Lock")]
    [SerializeField] private float attackInputLockTime = 0.85f;

    [Header("Pickup Anim Events (Lock Movement)")]
    [Tooltip("Animation Event'ler bunu açıp kapatır (debug amaçlı inspector'da görünür).")]
    [SerializeField] private bool pickupAnimMovementLocked = false;

    [Header("Pickup Camera Near Clip")]
    [SerializeField] private Camera playerCamera;
    [SerializeField] private float pickupNearClip = 0.2f;

    private float cachedNearClip;
    private bool cachedNearCaptured;

    private bool cachedMovementInputEnabled;
    private bool cachedAllowRunning;
    private bool cachedCaptured;

    private Animator animator;
    private CharacterController characterController;
    private Vector3 velocity;
    private bool isGrounded;

    private float stepTimer;

    private bool isRunning;
    private bool isSitting;

    private bool hasTorch;
    private bool hasSword;

    private float defaultWalkSpeed;
    private float defaultRunSpeed;
    private bool allowRunning = true;

    private Coroutine swordRayRoutine;

    private bool attackLocked;
    private Coroutine attackLockRoutine;

    // ✅ Pickup state
    private enum PendingPickup { None, Torch, Sword }
    private bool pickupLocked;
    private Coroutine pickupRoutine;

    // ✅ Animator hash cache (performans için)
    private static readonly int HashMoveX = Animator.StringToHash("MoveX");
    private static readonly int HashMoveY = Animator.StringToHash("MoveY");
    private static readonly int HashIsRunning = Animator.StringToHash("IsRunning");
    private static readonly int HashIsSitting = Animator.StringToHash("IsSitting");
    private static readonly int HashIsTorch = Animator.StringToHash("IsTorch");
    private static readonly int HashHasSword = Animator.StringToHash("HasSword");
    private static readonly int HashAttack = Animator.StringToHash("Attack");
    private static readonly int HashPickup = Animator.StringToHash("Pickup");

    // ✅ Input smoothing state
    private float smoothedXInput;
    private float smoothedYInput;
    private float xInputVelocity;
    private float yInputVelocity;

    public bool IsSitting => isSitting;
    public bool IsRunning => isRunning;
    public bool HasTorch => hasTorch;
    public bool HasSword => hasSword;
    public bool IsPickupAnimMovementLocked => pickupAnimMovementLocked;

    private void Awake()
    {
        characterController = GetComponent<CharacterController>();
        animator = GetComponent<Animator>();

        defaultWalkSpeed = speed;
        defaultRunSpeed = runSpeed;
    }

    private void Start()
    {
        if (torchObject != null) torchObject.SetActive(false);
        if (swordObject != null) swordObject.SetActive(false);

        // Kamera referansı verilmediyse otomatik bul
        if (playerCamera == null)
        {
            if (Camera.main != null) playerCamera = Camera.main;
            else playerCamera = GetComponentInChildren<Camera>();
        }

        RefreshHeldStates();
    }

    private void Update()
    {
        float dt = Time.deltaTime;

        // ✅ Ground check (sadece controller aktifse)
        if (characterController.enabled)
        {
            isGrounded = Physics.CheckSphere(groundCheck.position, groundDistance, groundMask);
            if (isGrounded && velocity.y < 0f) velocity.y = -2f;
        }

        float rawXInput = 0f;
        float rawYInput = 0f;

        if (canMove)
        {
            isSitting = false;
            characterController.enabled = true;

            bool inputAllowed = movementInputEnabled && !pickupAnimMovementLocked;

            if (inputAllowed)
            {
                rawXInput = Input.GetAxis("Horizontal");
                rawYInput = Input.GetAxis("Vertical");
            }

            // ✅ Input smoothing - daha akıcı hareket
            float targetX = rawXInput;
            float targetY = rawYInput;
            bool hasRawInput = Mathf.Abs(rawXInput) > 0.01f || Mathf.Abs(rawYInput) > 0.01f;

            float smoothTime = hasRawInput ? accelerationTime : decelerationTime;
            smoothedXInput = Mathf.SmoothDamp(smoothedXInput, targetX, ref xInputVelocity, smoothTime, Mathf.Infinity, dt);
            smoothedYInput = Mathf.SmoothDamp(smoothedYInput, targetY, ref yInputVelocity, smoothTime, Mathf.Infinity, dt);

            // ✅ Küçük değerleri sıfırla (drift önleme)
            if (Mathf.Abs(smoothedXInput) < 0.001f) smoothedXInput = 0f;
            if (Mathf.Abs(smoothedYInput) < 0.001f) smoothedYInput = 0f;

            bool shiftHeld = inputAllowed && (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));
            bool hasMoveInput = Mathf.Abs(smoothedXInput) > 0.01f || Mathf.Abs(smoothedYInput) > 0.01f;

            isRunning = inputAllowed && allowRunning && shiftHeld && hasMoveInput;

            // ✅ Animator (hash ile - daha hızlı)
            animator.SetFloat(HashMoveX, smoothedXInput, animationDampTime, dt);
            animator.SetFloat(HashMoveY, smoothedYInput, animationDampTime, dt);
            animator.SetBool(HashIsRunning, isRunning);
            animator.SetBool(HashIsSitting, false);

            // ✅ E: Ray ile topla (Torch/Sword)
            if (!pickupAnimMovementLocked && Input.GetKeyDown(pickupKey))
            {
                TryPickupWithRay();
            }

            // ✅ Sol tık: saldırı
            if (!pickupAnimMovementLocked && Input.GetMouseButtonDown(0))
            {
                if (hasSword && !attackLocked)
                {
                    DoSwordAttack();
                }
            }

            HandleFootsteps(hasMoveInput);

            // ✅ Hareket hesabı - tek Move çağrısı (performans)
            float currentSpeed = isRunning ? runSpeed : speed;
            Vector3 horizontalMove = (transform.right * smoothedXInput + transform.forward * smoothedYInput) * currentSpeed;

            velocity.y += gravity * dt;

            Vector3 finalMove = (horizontalMove + velocity) * dt;
            characterController.Move(finalMove);
        }
        else
        {
            isRunning = false;
            isSitting = true;
            velocity = Vector3.zero;
            characterController.enabled = false;

            // ✅ Smoothed input'u da sıfırla
            smoothedXInput = Mathf.SmoothDamp(smoothedXInput, 0f, ref xInputVelocity, decelerationTime, Mathf.Infinity, dt);
            smoothedYInput = Mathf.SmoothDamp(smoothedYInput, 0f, ref yInputVelocity, decelerationTime, Mathf.Infinity, dt);

            animator.SetFloat(HashMoveX, smoothedXInput, animationDampTime, dt);
            animator.SetFloat(HashMoveY, smoothedYInput, animationDampTime, dt);
            animator.SetBool(HashIsRunning, false);
            animator.SetBool(HashIsSitting, true);
        }
    }

    private void TryPickupWithRay()
    {
        if (pickupLocked) return;

        Transform origin = attackRayOrigin != null
            ? attackRayOrigin
            : (Camera.main != null ? Camera.main.transform : transform);

        Ray ray = new Ray(origin.position, origin.forward);

        if (drawDebugRay)
            Debug.DrawRay(ray.origin, ray.direction * pickupRayRange, Color.green, 0.35f);

        if (!Physics.Raycast(ray, out RaycastHit hit, pickupRayRange, pickupRayMask, QueryTriggerInteraction.Collide))
            return;

        GameObject pickedObj = hit.collider.attachedRigidbody != null
            ? hit.collider.attachedRigidbody.gameObject
            : hit.collider.gameObject;

        if (pickedObj.CompareTag("Torch"))
        {
            if (hasTorch)
            {
                Destroy(pickedObj);
                return;
            }

            StartPickupSequence(PendingPickup.Torch, pickedObj);
            return;
        }

        if (pickedObj.CompareTag("Sword"))
        {
            if (hasSword)
            {
                Destroy(pickedObj);
                return;
            }

            StartPickupSequence(PendingPickup.Sword, pickedObj);
            return;
        }

        // ✅ Torch/Sword değilse: DoorInteract var mı?
        DoorInteract door = hit.collider.GetComponentInParent<DoorInteract>();
        if (door != null)
        {
            door.Interact();
            return;
        }

        StepMoveSoundObject mover = hit.collider.GetComponentInParent<StepMoveSoundObject>();
        if (mover != null)
        {
            mover.Interact();
            return;
        }
    }



    private void StartPickupSequence(PendingPickup type, GameObject pickedObj)
    {
        pickupLocked = true;

        if (pickupRoutine != null)
            StopCoroutine(pickupRoutine);

        // anim başlat
        if (animator != null)
            animator.SetTrigger(HashPickup);

        pickupRoutine = StartCoroutine(PickupRoutine(type, pickedObj));
    }

    private IEnumerator PickupRoutine(PendingPickup type, GameObject pickedObj)
    {
        // anim bitene kadar bekle
        yield return new WaitForSeconds(pickupApplyDelay);

        // item bu anda aktif olsun
        if (type == PendingPickup.Torch)
        {
            if (torchObject != null) torchObject.SetActive(true);
        }
        else if (type == PendingPickup.Sword)
        {
            if (swordObject != null) swordObject.SetActive(true);
        }

        RefreshHeldStates();

        // pickup objesini en sonda yok et
        if (pickedObj != null)
            Destroy(pickedObj);

        pickupRoutine = null;
        pickupLocked = false;
    }

    private void DoSwordAttack()
    {
        LockAttackInput();

        animator.SetTrigger(HashAttack);
        PlayAttackSound();

        StartSwordRayKill();
    }

    private void LockAttackInput()
    {
        attackLocked = true;

        if (attackLockRoutine != null)
            StopCoroutine(attackLockRoutine);

        attackLockRoutine = StartCoroutine(AttackLockRoutine());
    }

    private IEnumerator AttackLockRoutine()
    {
        yield return new WaitForSeconds(attackInputLockTime);
        attackLocked = false;
        attackLockRoutine = null;
    }

    private void StartSwordRayKill()
    {
        if (swordRayRoutine != null) StopCoroutine(swordRayRoutine);
        swordRayRoutine = StartCoroutine(SwordRayKillRoutine());
    }

    private IEnumerator SwordRayKillRoutine()
    {
        yield return new WaitForSeconds(swordHitDelay);

        if (!hasSword) yield break;

        Transform origin = attackRayOrigin != null
            ? attackRayOrigin
            : (Camera.main != null ? Camera.main.transform : transform);

        Ray ray = new Ray(origin.position, origin.forward);

        if (drawDebugRay)
            Debug.DrawRay(ray.origin, ray.direction * swordRayRange, Color.red, 0.35f);

        if (Physics.Raycast(ray, out RaycastHit hit, swordRayRange, enemyRayMask, QueryTriggerInteraction.Collide))
        {
            Enemy enemy = hit.collider.GetComponentInParent<Enemy>();
            if (enemy != null)
            {
                enemy.Kill();
            }
        }
    }

    private void RefreshHeldStates()
    {
        bool newTorch = torchObject != null && torchObject.activeInHierarchy;
        bool newSword = swordObject != null && swordObject.activeInHierarchy;

        // ✅ Sadece değişiklik olduğunda Animator'a yaz (performans)
        if (newTorch != hasTorch)
        {
            hasTorch = newTorch;
            animator.SetBool(HashIsTorch, hasTorch);
        }

        if (newSword != hasSword)
        {
            hasSword = newSword;
            animator.SetBool(HashHasSword, hasSword);
        }
    }

    private void HandleFootsteps(bool hasMoveInput)
    {
        if (!isGrounded || !hasMoveInput)
        {
            stepTimer = 0f;
            return;
        }

        stepTimer += Time.deltaTime;
        float interval = isRunning ? runStepInterval : walkStepInterval;

        if (stepTimer >= interval)
        {
            PlayFootstep();
            stepTimer = 0f;
        }
    }

    private void PlayFootstep()
    {
        if (footstepClips == null || footstepClips.Length == 0 || footstepSource == null) return;
        AudioClip clip = footstepClips[UnityEngine.Random.Range(0, footstepClips.Length)];
        footstepSource.PlayOneShot(clip);
    }

    private void PlayAttackSound()
    {
        if (attackClip == null || actionSource == null) return;
        actionSource.PlayOneShot(attackClip);
    }

    public void SetCanMove(bool value)
    {
        canMove = value;
        isSitting = !value;

        if (!value)
        {
            velocity = Vector3.zero;
            characterController.enabled = false;
        }
        else
        {
            characterController.enabled = true;
        }

        animator.SetBool(HashIsRunning, false);
        animator.SetBool(HashIsSitting, isSitting);
    }

    public void SetMovementInputEnabled(bool enabled)
    {
        movementInputEnabled = enabled;

        if (!enabled)
        {
            isRunning = false;
            animator.SetFloat(HashMoveX, 0f, animationDampTime, Time.deltaTime);
            animator.SetFloat(HashMoveY, 0f, animationDampTime, Time.deltaTime);
            animator.SetBool(HashIsRunning, false);
        }
    }

    public void ApplySpeedLimit(float limitedWalkSpeed, bool disableRun)
    {
        speed = Mathf.Max(0f, limitedWalkSpeed);
        allowRunning = !disableRun;

        if (disableRun)
        {
            isRunning = false;
            animator.SetBool(HashIsRunning, false);
        }
    }

    public void RestoreDefaultMovement()
    {
        speed = defaultWalkSpeed;
        runSpeed = defaultRunSpeed;
        allowRunning = true;
    }

    // ==========================================================
    // ✅ ANIMATION EVENTS (Pickup Clip içine koy)
    // 1) AnimEvent_PickupLockMovement  -> pickup başında
    // 2) AnimEvent_PickupUnlockMovement -> pickup sonunda
    // ==========================================================

    public void AnimEvent_PickupLockMovement()
    {
        if (pickupAnimMovementLocked) return;

        // mevcut state'i sakla (başka sistem kilitlediyse geri dönüş doğru olsun)
        cachedMovementInputEnabled = movementInputEnabled;
        cachedAllowRunning = allowRunning;
        cachedCaptured = true;

        pickupAnimMovementLocked = true;

        movementInputEnabled = false;
        allowRunning = false;
        isRunning = false;

        // ✅ Kamera near clip'i 0.2 yap (eskiyi sakla)
        if (playerCamera != null && !cachedNearCaptured)
        {
            cachedNearClip = playerCamera.nearClipPlane;
            cachedNearCaptured = true;
            playerCamera.nearClipPlane = pickupNearClip; // 0.2
        }

        if (animator != null)
        {
            animator.SetFloat(HashMoveX, 0f, animationDampTime, Time.deltaTime);
            animator.SetFloat(HashMoveY, 0f, animationDampTime, Time.deltaTime);
            animator.SetBool(HashIsRunning, false);
        }
    }

    public void AnimEvent_PickupUnlockMovement()
    {
        if (!pickupAnimMovementLocked) return;

        pickupAnimMovementLocked = false;

        if (cachedCaptured)
        {
            movementInputEnabled = cachedMovementInputEnabled;
            allowRunning = cachedAllowRunning;
            cachedCaptured = false;
        }

        // ✅ Kamera near clip'i eski haline döndür
        if (playerCamera != null && cachedNearCaptured)
        {
            playerCamera.nearClipPlane = cachedNearClip;
            cachedNearCaptured = false;
        }
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        Transform origin = attackRayOrigin;

        if (origin == null)
        {
            if (Camera.main != null) origin = Camera.main.transform;
            else origin = transform;
        }

        Vector3 pStart = origin.position;
        Vector3 pEnd = pStart + origin.forward * pickupRayRange;
        Gizmos.color = Color.green;
        Gizmos.DrawLine(pStart, pEnd);
        Gizmos.DrawWireSphere(pEnd, 0.06f);

        Vector3 sEnd = pStart + origin.forward * swordRayRange;
        Gizmos.color = Color.red;
        Gizmos.DrawLine(pStart, sEnd);
        Gizmos.DrawWireSphere(sEnd, 0.06f);
    }
#endif
}
