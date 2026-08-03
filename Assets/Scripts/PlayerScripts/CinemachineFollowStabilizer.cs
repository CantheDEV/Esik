using UnityEngine;

public class CinemachineFollowStabilizer : MonoBehaviour
{
    [SerializeField] private Transform playerRoot;
    [SerializeField] private Transform headBone;

    [Header("Offset")]
    [SerializeField] private float forwardOffset = 0.2f;
    [SerializeField] private float headYOffset = 0.1f;

    [Header("Smoothing")]
    [SerializeField] private float positionSmoothTime = 0.05f;
    [SerializeField] private float maxSpeed = 15f;

    private Vector3 velocity;
    private Vector3 lastValidPosition;
    private bool hasLastPosition;

    private void LateUpdate()
    {
        if (!playerRoot || !headBone) return;

        Vector3 basePos = playerRoot.TransformPoint(new Vector3(0f, 0f, forwardOffset));
        Vector3 targetPos = new Vector3(
            basePos.x,
            headBone.position.y + headYOffset,
            basePos.z
        );

        // Prevent sudden jumps
        if (hasLastPosition)
        {
            float distance = Vector3.Distance(targetPos, lastValidPosition);
            if (distance > 2f)
            {
                targetPos = Vector3.Lerp(lastValidPosition, targetPos, 0.1f);
            }
        }

        transform.position = Vector3.SmoothDamp(
            transform.position,
            targetPos,
            ref velocity,
            positionSmoothTime,
            maxSpeed
        );

        lastValidPosition = transform.position;
        hasLastPosition = true;
    }
}
