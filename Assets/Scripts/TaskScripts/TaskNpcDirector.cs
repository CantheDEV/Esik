using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

#if UNITY_EDITOR
using UnityEditor;
#endif

public class TaskNpcDirector : MonoBehaviour
{
    [Serializable]
    public class NpcMoveCommand
    {
        public string name;
        public NavMeshAgent agent;

        [Header("Targets (Route)")]
        public Transform target;          // Tek hedef
        public Transform[] targets;       // Rota

        [Header("Move")]
        public float stopDistance = 0.25f;
        public bool stopOnArrival = true;
        public bool stopOnlyAtLastTarget = true;
        public bool rotateToTargetOnStop = false;
        public float rotateSpeed = 10f;

        [Header("Route Flow (No Stop Until Last)")]
        public bool flowUntilLastTarget = true;   // Son hedefe kadar durmadan ak
        public float passDistance = 1.0f;         // Ara hedefe bu kadar yaklaşınca next'e geç

        [Header("Pre Move (Wait + Sound)")]
        public float waitBeforeMove = 0f;
        public AudioSource audioSource;
        public AudioClip preMoveClip;
        public bool waitForClipToFinish = true;
        public float extraWaitAfterSound = 0f;

        [Header("Between Targets")]
        public float waitBetweenTargets = 0f;     // flowUntilLastTarget=true iken otomatik skip ederiz

        [Header("On Finish (Last Target)")]
        public bool destroyOnLastTarget = false;          // Son hedefe varınca yok et
        public float destroyDelay = 0f;                   // İstersen gecikmeli yok et
        public GameObject destroyObjectOverride = null;   // Boşsa agent.gameObject yok olur
    }

    [Serializable]
    public class TaskStep
    {
        public int whenCurrentTaskIndexIs = 1;
        public NpcMoveCommand[] commands;
    }

    [Header("Steps")]
    [SerializeField] private TaskStep[] steps;

    private readonly Dictionary<NavMeshAgent, Coroutine> running = new Dictionary<NavMeshAgent, Coroutine>();

    public void RunStepsForTaskIndex(int taskIndex)
    {
        if (steps == null) return;

        for (int i = 0; i < steps.Length; i++)
        {
            if (steps[i] == null) continue;
            if (steps[i].whenCurrentTaskIndexIs != taskIndex) continue;
            RunStep(steps[i]);
        }
    }

    public void RunStepByIndex(int stepIndex)
    {
        if (steps == null) return;
        if (stepIndex < 0 || stepIndex >= steps.Length) return;
        if (steps[stepIndex] == null) return;

        RunStep(steps[stepIndex]);
    }

    private void RunStep(TaskStep step)
    {
        if (step.commands == null) return;

        for (int i = 0; i < step.commands.Length; i++)
        {
            var cmd = step.commands[i];
            if (cmd == null) continue;
            if (cmd.agent == null) continue;

            bool hasRoute = cmd.targets != null && cmd.targets.Length > 0;
            if (!hasRoute && cmd.target == null) continue;

            if (running.TryGetValue(cmd.agent, out var c) && c != null)
                StopCoroutine(c);

            running[cmd.agent] = StartCoroutine(ExecuteCommand(cmd));
        }
    }

    private IEnumerator ExecuteCommand(NpcMoveCommand cmd)
    {
        var agent = cmd.agent;
        if (agent == null) yield break;

        // Başlangıç temizliği
        agent.isStopped = true;
        agent.ResetPath();

        // Pre-wait
        float wait = Mathf.Max(0f, cmd.waitBeforeMove);
        if (wait > 0f)
        {
            float t = 0f;
            while (t < wait)
            {
                if (!IsAgentValid(agent)) yield break;
                t += Time.deltaTime;
                yield return null;
            }
        }

        if (!IsAgentValid(agent)) yield break;

        // Pre-sound
        AudioSource src = cmd.audioSource != null ? cmd.audioSource : agent.GetComponent<AudioSource>();
        if (src != null && cmd.preMoveClip != null)
            src.PlayOneShot(cmd.preMoveClip);

        if (cmd.preMoveClip != null && cmd.waitForClipToFinish)
        {
            float clipWait = Mathf.Max(0f, cmd.preMoveClip.length);
            float t = 0f;
            while (t < clipWait)
            {
                if (!IsAgentValid(agent)) yield break;
                t += Time.deltaTime;
                yield return null;
            }
        }

        // Extra wait after sound
        float extra = Mathf.Max(0f, cmd.extraWaitAfterSound);
        if (extra > 0f)
        {
            float t = 0f;
            while (t < extra)
            {
                if (!IsAgentValid(agent)) yield break;
                t += Time.deltaTime;
                yield return null;
            }
        }

        if (!IsAgentValid(agent)) yield break;

        // Move setup
        agent.isStopped = false;

        // Kritik: hedefe yaklaşınca fren yapmasın (ara targetlarda yavaşlama hissini çok azaltır)
        agent.autoBraking = false;

        // Route list oluştur
        List<Transform> route = new List<Transform>();
        if (cmd.targets != null && cmd.targets.Length > 0)
        {
            for (int i = 0; i < cmd.targets.Length; i++)
                if (cmd.targets[i] != null) route.Add(cmd.targets[i]);
        }
        else if (cmd.target != null)
        {
            route.Add(cmd.target);
        }

        if (route.Count == 0) yield break;

        // Sırayla tüm hedeflere git
        for (int i = 0; i < route.Count; i++)
        {
            if (!IsAgentValid(agent)) yield break;

            Transform currentTarget = route[i];
            if (currentTarget == null) continue;

            bool isLast = (i == route.Count - 1);

            // Ara hedeflerde durma yok: stoppingDistance=0 ve sadece "yaklaştı mı?" kontrolü
            if (cmd.flowUntilLastTarget && !isLast)
                agent.stoppingDistance = 0f;
            else
                agent.stoppingDistance = Mathf.Max(0f, cmd.stopDistance);

            // NOT: Loop içinde ResetPath yapmıyoruz (micro-pause hissi yapabiliyor)
            agent.SetDestination(currentTarget.position);

            if (cmd.flowUntilLastTarget && !isLast)
            {
                // Ara hedef: durmayı bekleme, sadece passDistance kadar yaklaşınca next'e geç
                yield return StartCoroutine(WaitUntilClose(agent, cmd.passDistance));
                continue;
            }

            // Son hedef (veya flow kapalıysa her hedef): gerçek varışı bekle
            yield return StartCoroutine(WaitUntilArrived(agent, agent.stoppingDistance));

            if (!IsAgentValid(agent)) yield break;

            bool shouldStopHere = cmd.stopOnArrival && (!cmd.stopOnlyAtLastTarget || isLast);

            if (shouldStopHere)
            {
                agent.isStopped = true;

                if (cmd.rotateToTargetOnStop && currentTarget != null)
                    yield return StartCoroutine(RotateTowards(agent.transform, currentTarget.position, cmd.rotateSpeed));
            }

            if (isLast)
            {
                // Son hedefe ulaştı -> istersen yok et
                if (cmd.destroyOnLastTarget)
                {
                    float d = Mathf.Max(0f, cmd.destroyDelay);
                    if (d > 0f)
                    {
                        float tt = 0f;
                        while (tt < d)
                        {
                            if (!IsAgentValid(agent)) yield break;
                            tt += Time.deltaTime;
                            yield return null;
                        }
                    }

                    // running temizle
                    if (running.ContainsKey(agent))
                        running[agent] = null;

                    GameObject go = cmd.destroyObjectOverride != null ? cmd.destroyObjectOverride : agent.gameObject;
                    if (go != null) Destroy(go);

                    yield break;
                }

                break; // destroy yoksa normal bitir
            }

            // flow kapalıysa hedefler arası bekleme uygulanabilir
            if (!cmd.flowUntilLastTarget)
            {
                float between = Mathf.Max(0f, cmd.waitBetweenTargets);
                if (between > 0f)
                {
                    float t = 0f;
                    while (t < between)
                    {
                        if (!IsAgentValid(agent)) yield break;
                        t += Time.deltaTime;
                        yield return null;
                    }
                }
            }
        }

        if (running.ContainsKey(agent))
            running[agent] = null;
    }

    private bool IsAgentValid(NavMeshAgent agent)
    {
        return agent != null && agent.enabled && agent.gameObject.activeInHierarchy;
    }

    // Ara hedeflerde: sadece "yaklaştı mı?" bak (durmayı beklemez)
    private IEnumerator WaitUntilClose(NavMeshAgent agent, float passDistance)
    {
        float pd = Mathf.Max(0.05f, passDistance);

        while (agent != null && agent.enabled && agent.gameObject.activeInHierarchy)
        {
            if (!agent.pathPending)
            {
                if (agent.remainingDistance <= pd)
                    yield break;
            }
            yield return null;
        }
    }

    // Son hedefte: gerçekten varmayı bekle (velocity düşebilir)
    private IEnumerator WaitUntilArrived(NavMeshAgent agent, float stopDistance)
    {
        float sd = Mathf.Max(0f, stopDistance);

        while (agent != null && agent.enabled && agent.gameObject.activeInHierarchy)
        {
            if (!agent.pathPending)
            {
                bool arrived =
                    agent.remainingDistance <= sd + 0.02f &&
                    (!agent.hasPath || agent.velocity.sqrMagnitude < 0.01f);

                if (arrived) yield break;
            }

            yield return null;
        }
    }

    private IEnumerator RotateTowards(Transform mover, Vector3 targetPos, float rotateSpeed)
    {
        Vector3 lookDir = targetPos - mover.position;
        lookDir.y = 0f;

        if (lookDir.sqrMagnitude <= 0.0001f) yield break;

        Quaternion targetRot = Quaternion.LookRotation(lookDir.normalized, Vector3.up);

        while (Quaternion.Angle(mover.rotation, targetRot) > 0.5f)
        {
            float t = 1f - Mathf.Exp(-Mathf.Max(0.1f, rotateSpeed) * Time.deltaTime);
            mover.rotation = Quaternion.Slerp(mover.rotation, targetRot, t);
            yield return null;
        }
    }

    [Header("Gizmos")]
    [SerializeField] private bool drawRouteGizmos = true;
    [SerializeField] private float gizmoSphereRadius = 0.15f;

    private void OnDrawGizmos()
    {
        if (!drawRouteGizmos) return;
        if (steps == null) return;

        for (int s = 0; s < steps.Length; s++)
        {
            var step = steps[s];
            if (step == null || step.commands == null) continue;

            for (int c = 0; c < step.commands.Length; c++)
            {
                var cmd = step.commands[c];
                if (cmd == null) continue;

                List<Transform> route = new List<Transform>();
                if (cmd.targets != null && cmd.targets.Length > 0)
                {
                    for (int i = 0; i < cmd.targets.Length; i++)
                        if (cmd.targets[i] != null) route.Add(cmd.targets[i]);
                }
                else
                {
                    if (cmd.target != null) route.Add(cmd.target);
                }

                if (route.Count == 0) continue;

                Vector3 prevPos = cmd.agent != null ? cmd.agent.transform.position : route[0].position;

                if (cmd.agent != null)
                    Gizmos.DrawWireSphere(prevPos, gizmoSphereRadius);

                for (int i = 0; i < route.Count; i++)
                {
                    var t = route[i];
                    if (t == null) continue;

                    Vector3 p = t.position;
                    Gizmos.DrawLine(prevPos, p);
                    Gizmos.DrawWireSphere(p, gizmoSphereRadius);

#if UNITY_EDITOR
                    Handles.Label(p + Vector3.up * 0.25f, $"{cmd.name} [{i + 1}]");
#endif
                    prevPos = p;
                }
            }
        }
    }
}
