using UnityEngine;

public class DangerZone : MonoBehaviour
{
    [Min(1)] public float radius = 12;
    public bool active;
    public GameObject marker;

    void Update()
    {
        if (marker != null && marker.activeSelf != active)
            marker.SetActive(active);
    }

    public bool Threatens(Vector3 position)
    {
        Vector3 delta = position - transform.position;
        delta.y = 0;
        return active && delta.sqrMagnitude < radius * radius;
    }

    void OnDrawGizmos()
    {
        Gizmos.color = active ? Color.red : Color.yellow;
        Gizmos.DrawWireSphere(transform.position, radius);
    }
}
