using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class Citizen : MonoBehaviour
{
    public enum State { Walking, Waiting, Fleeing }

    [System.Serializable]
    public class ScheduleEntry
    {
        [Range(0, 24)] public float hour;
        public Transform place;
    }

    public CityClock clock;
    public DangerZone danger;
    public Transform[] safePlaces;
    public ScheduleEntry[] schedule;
    public float walkSpeed = 2;
    public float runSpeed = 4.5f;
    public float arrivalSpread = 3;
    [SerializeField] State state;
    [SerializeField] Transform currentPlace;

    NavMeshAgent agent;
    int currentActivity = -1;
    float retryAt;
    public State CurrentState => state;
    public Transform CurrentPlace => currentPlace;

    void Start()
    {
        agent = GetComponent<NavMeshAgent>();
        UpdateSchedule();
    }

    void Update()
    {
        if (!agent.isOnNavMesh) return;

        agent.isStopped = clock.paused;
        if (clock.paused) return;

        // Паника сохраняется до отключения угрозы, даже за пределами радиуса.
        if (state == State.Fleeing)
        {
            if (!danger.active)
            {
                currentActivity = -1;
                UpdateSchedule();
            }
            else if (!agent.hasPath && Time.time >= retryAt && danger.Threatens(transform.position))
                Flee();
            return;
        }

        if (danger.Threatens(transform.position))
        {
            Flee();
            return;
        }

        UpdateSchedule();
        if (state == State.Walking && !agent.pathPending)
        {
            if (Vector3.Distance(transform.position, agent.destination) <= agent.stoppingDistance + 0.2f)
                state = State.Waiting;
            else if (!agent.hasPath || agent.pathStatus != NavMeshPathStatus.PathComplete)
            {
                if (Time.time >= retryAt) TravelTo(currentPlace);
            }
        }
    }

    public void ResetPosition(Vector3 position)
    {
        if (agent == null) agent = GetComponent<NavMeshAgent>();
        agent.Warp(position);
        agent.ResetPath();
        agent.isStopped = clock.paused;
        agent.speed = walkSpeed;
        currentActivity = -1;
        currentPlace = null;
        state = State.Waiting;
    }

    void UpdateSchedule()
    {
        if (schedule == null || schedule.Length == 0) return;
        int activity = schedule.Length - 1;
        for (int i = 0; i < schedule.Length; i++)
            if (clock.hour >= schedule[i].hour) activity = i;

        if (activity == currentActivity) return;
        currentActivity = activity;
        currentPlace = schedule[activity].place;
        agent.speed = walkSpeed;
        TravelTo(currentPlace);
    }

    void TravelTo(Transform place)
    {
        if (place == null) return;
        retryAt = Time.time + 2;
        state = State.Walking;
        Vector2 offset = Random.insideUnitCircle * arrivalSpread;
        Vector3 target = place.position + new Vector3(offset.x, 0, offset.y);
        if (NavMesh.SamplePosition(target, out NavMeshHit hit, 3, agent.areaMask))
            agent.SetDestination(hit.position);
    }

    void Flee()
    {
        state = State.Fleeing;
        agent.speed = runSpeed;
        retryAt = Time.time + 2;
        Vector3 away = (transform.position - danger.transform.position).normalized;
        float bestScore = float.NegativeInfinity;
        NavMeshPath bestPath = null;

        foreach (Transform place in safePlaces)
        {
            NavMeshPath path = new NavMeshPath();
            if (!agent.CalculatePath(place.position, path) || path.status != NavMeshPathStatus.PathComplete)
                continue;

            Vector3 direction = place.position - transform.position;
            float score = Vector3.Dot(direction.normalized, away) * 30 - direction.magnitude * 0.1f;
            // Не выбирать путь, который сначала ведёт прямо к источнику угрозы.
            float initialDistance = Vector3.Distance(transform.position, danger.transform.position);
            for (int i = 1; i < path.corners.Length; i++)
            {
                Vector3 a = path.corners[i - 1];
                Vector3 segment = path.corners[i] - a;
                float t = Mathf.Clamp01(Vector3.Dot(danger.transform.position - a, segment) /
                                        Mathf.Max(segment.sqrMagnitude, 0.001f));
                if (Vector3.Distance(a + segment * t, danger.transform.position) < initialDistance - 1)
                    score -= 100;
            }
            if (danger.Threatens(place.position)) score -= 1000;
            if (score <= bestScore) continue;
            bestScore = score;
            bestPath = path;
        }
        if (bestPath != null) agent.SetPath(bestPath);
    }

    void OnDrawGizmosSelected()
    {
        if (currentPlace == null) return;
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(transform.position, currentPlace.position);
    }
}
