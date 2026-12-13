using UnityEngine;

public class CityClock : MonoBehaviour
{
    [Min(30)] public float dayDuration = 180;
    [Range(0, 24)] public float hour = 7;
    public bool paused;
    public bool automaticTime = true;

    bool appliedPause;
    float runningTimeScale = 1;

    void Update()
    {
        ApplyPause();
        if (!paused && automaticTime)
            hour = Mathf.Repeat(hour + Time.deltaTime * 24 / dayDuration, 24);
    }

    public void SetPaused(bool value)
    {
        paused = value;
        ApplyPause();
    }

    void ApplyPause()
    {
        if (paused == appliedPause) return;
        if (paused)
        {
            runningTimeScale = Time.timeScale;
            Time.timeScale = 0;
        }
        else Time.timeScale = runningTimeScale;
        appliedPause = paused;
    }

    void OnDisable()
    {
        if (appliedPause) Time.timeScale = runningTimeScale;
    }

    public string DisplayTime => $"{(int)hour:00}:{(int)(hour % 1 * 60):00}";
}
