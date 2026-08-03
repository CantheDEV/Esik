using UnityEngine;

public class HeadBob : MonoBehaviour
{
    [SerializeField] private PlayerMovement playerMovement;
    [SerializeField] private CharacterController characterController;

    [Header("Frequency")]
    [SerializeField] private float walkFrequency = 1.6f;
    [SerializeField] private float runFrequency = 2.2f;

    [Header("Amplitude")]
    [SerializeField] private float walkAmplitude = 0.035f;
    [SerializeField] private float runAmplitude = 0.055f;

    [Header("Smoothing")]
    [SerializeField] private float positionSmoothTime = 0.08f;
    [SerializeField] private float returnSmoothTime = 0.12f;

    private Vector3 startLocalPos;
    private Vector3 currentVelocity;
    private float t;
    private float currentAmplitude;
    private float currentFrequency;
    private float amplitudeVelocity;
    private float frequencyVelocity;

    private void Awake()
    {
        startLocalPos = transform.localPosition;
        if (!characterController) characterController = GetComponentInParent<CharacterController>();
        if (!playerMovement) playerMovement = GetComponentInParent<PlayerMovement>();
    }

    private void Update()
    {
        if (!characterController || !playerMovement)
        {
            transform.localPosition = Vector3.SmoothDamp(transform.localPosition, startLocalPos, ref currentVelocity, returnSmoothTime);
            return;
        }

        if (playerMovement.IsSitting)
        {
            t = 0f;
            currentAmplitude = Mathf.SmoothDamp(currentAmplitude, 0f, ref amplitudeVelocity, returnSmoothTime);
            transform.localPosition = Vector3.SmoothDamp(transform.localPosition, startLocalPos, ref currentVelocity, returnSmoothTime);
            return;
        }

        Vector3 v = characterController.velocity;
        float speed = new Vector2(v.x, v.z).magnitude;

        if (speed < 0.05f || !characterController.isGrounded)
        {
            t = 0f;
            currentAmplitude = Mathf.SmoothDamp(currentAmplitude, 0f, ref amplitudeVelocity, returnSmoothTime);
            transform.localPosition = Vector3.SmoothDamp(transform.localPosition, startLocalPos, ref currentVelocity, returnSmoothTime);
            return;
        }

        float targetFreq = playerMovement.IsRunning ? runFrequency : walkFrequency;
        float targetAmp = playerMovement.IsRunning ? runAmplitude : walkAmplitude;

        // Smooth transition between walk and run
        currentFrequency = Mathf.SmoothDamp(currentFrequency, targetFreq, ref frequencyVelocity, 0.15f);
        currentAmplitude = Mathf.SmoothDamp(currentAmplitude, targetAmp, ref amplitudeVelocity, 0.15f);

        // Speed-based frequency scaling
        float speedFactor = Mathf.Clamp(speed / 6f, 0.5f, 1.5f);
        t += Time.deltaTime * currentFrequency * speedFactor;

        float bobY = Mathf.Sin(t * Mathf.PI * 2f) * currentAmplitude;
        float bobX = Mathf.Cos(t * Mathf.PI) * (currentAmplitude * 0.5f);

        Vector3 target = startLocalPos + new Vector3(bobX, bobY, 0f);
        transform.localPosition = Vector3.SmoothDamp(transform.localPosition, target, ref currentVelocity, positionSmoothTime);
    }
}
