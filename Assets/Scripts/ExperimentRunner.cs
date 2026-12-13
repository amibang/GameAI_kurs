using UnityEngine;
using UnityEngine.AI;

// Оба режима используют одинаковую расстановку и одинаковое время суток.
public class ExperimentRunner : MonoBehaviour
{
    public CityClock clock;
    public DangerZone danger;
    public CrowdMetrics metrics;
    public int seed = 42;
    bool running;

    void Update()
    {
        if (!running || metrics.Measuring) return;
        running = false;
        clock.automaticTime = true;
    }

    public void StartRun(bool withDanger)
    {
        if (metrics.Measuring) return;
        Random.InitState(seed);
        clock.paused = true;
        clock.automaticTime = false;
        clock.hour = 10;
        danger.active = false;

        for (int i = 0; i < metrics.citizens.Length; i++)
        {
            // Свободная площадь: 10 столбцов, 5 рядов, без начальных пересечений.
            Vector3 position = new Vector3((i % 10 - 4.5f) * 1.3f, 0, (i / 10 - 2) * 1.3f);
            if (NavMesh.SamplePosition(position, out NavMeshHit hit, 1, NavMesh.AllAreas))
                metrics.citizens[i].ResetPosition(hit.position);
        }

        danger.active = withDanger;
        clock.paused = false;
        metrics.measurementDuration = 30;
        metrics.StartMeasurement(withDanger ? "danger" : "normal", seed);
        running = true;
    }
}
