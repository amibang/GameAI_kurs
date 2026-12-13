using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

// Контакт — начало пересечения пары капсул, а не каждый кадр тесного соседства.
public class CrowdMetrics : MonoBehaviour
{
    public Citizen[] citizens;
    public CityClock clock;
    public DangerZone danger;
    [Min(1)] public float measurementDuration = 30;
    public float contactDistance = 0.68f;
    public bool Measuring { get; private set; }
    public float Elapsed { get; private set; }
    public int Contacts { get; private set; }
    public float AverageFps => Elapsed > 0 ? frames / Elapsed : 0;
    public float CurrentFps { get; private set; }
    public string LastExport { get; private set; } = "";
    public string Status { get; private set; } = "Выберите режим эксперимента";
    public string ExportFolder => Path.Combine(Application.persistentDataPath, "Measurements");
    public int ActiveCitizens => CountCitizens(false);
    public int InsideRadius => CountCitizens(true);

    readonly HashSet<int> previousContacts = new HashSet<int>();
    readonly HashSet<int> currentContacts = new HashSet<int>();
    readonly StringBuilder rows = new StringBuilder();
    int frames;
    float sampleAt;
    float fpsTime;
    int fpsFrames;
    string scenario;
    string runInfo;

    void Update()
    {
        fpsTime += Time.unscaledDeltaTime;
        fpsFrames++;
        if (fpsTime >= 0.5f)
        {
            CurrentFps = fpsFrames / fpsTime;
            fpsTime = 0;
            fpsFrames = 0;
        }
        if (!Measuring || clock.paused) return;
        Elapsed += Time.unscaledDeltaTime;
        frames++;
        CountContacts();
        if (Elapsed >= sampleAt)
        {
            AppendSample();
            sampleAt += 1;
        }
        if (Elapsed >= measurementDuration) StopMeasurement();
    }

    int CountCitizens(bool insideOnly)
    {
        int count = 0;
        foreach (Citizen citizen in citizens)
        {
            if (!citizen.isActiveAndEnabled) continue;
            Vector3 delta = citizen.transform.position - danger.transform.position;
            delta.y = 0;
            if (!insideOnly || delta.sqrMagnitude < danger.radius * danger.radius) count++;
        }
        return count;
    }

    public void StartMeasurement(string mode = "manual", int seed = 42)
    {
        scenario = mode;
        Elapsed = 0;
        frames = 0;
        Contacts = 0;
        sampleAt = 1;
        LastExport = "";
        rows.Clear();
        rows.AppendLine("elapsed_seconds,average_fps,contact_events,active_citizens,danger_active,inside_threat_radius,fleeing_citizens,scenario");
        previousContacts.Clear();
        CountContacts();
        Contacts = 0;
        AppendSample();
        runInfo = $"Scenario: {mode}\nSeed: {seed}\nUnity: {Application.unityVersion}\n" +
            $"Platform: {Application.platform}\nEditor: {Application.isEditor}\n" +
            $"CPU: {SystemInfo.processorType}\nGPU: {SystemInfo.graphicsDeviceName}\n" +
            $"Resolution: {Screen.width} x {Screen.height}\nQuality: {QualitySettings.names[QualitySettings.GetQualityLevel()]}\n" +
            $"VSync: {QualitySettings.vSyncCount}\nTarget FPS: {Application.targetFrameRate}\n" +
            $"Population: {ActiveCitizens}\nDay hour: {clock.hour}\nAutomatic time: {clock.automaticTime}\n" +
            $"Danger position: {danger.transform.position}\nDanger radius: {danger.radius}\n" +
            $"Contact distance: {contactDistance}\nTime scale: {Time.timeScale}\n";
        Measuring = true;
        Status = mode == "danger" ? "Идёт замер бегства" : "Идёт замер обычного движения";
    }

    public void StopMeasurement()
    {
        if (!Measuring) return;
        AppendSample();
        Measuring = false;
        Status = $"Готово: {Elapsed:F1} с, {AverageFps:F1} FPS, контактов: {Contacts}";
    }

    void AppendSample()
    {
        int fleeing = 0;
        foreach (Citizen citizen in citizens)
            if (citizen.isActiveAndEnabled && citizen.CurrentState == Citizen.State.Fleeing) fleeing++;
        rows.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0:F3},{1:F2},{2},{3},{4},{5},{6},{7}",
            Elapsed, AverageFps, Contacts, ActiveCitizens, danger.active ? 1 : 0, InsideRadius, fleeing, scenario));
    }

    void CountContacts()
    {
        currentContacts.Clear();
        for (int i = 0; i < citizens.Length; i++)
        {
            if (!citizens[i].isActiveAndEnabled) continue;
            for (int j = i + 1; j < citizens.Length; j++)
            {
                if (!citizens[j].isActiveAndEnabled) continue;
                Vector3 delta = citizens[i].transform.position - citizens[j].transform.position;
                delta.y = 0;
                if (delta.sqrMagnitude >= contactDistance * contactDistance) continue;
                int pair = i * citizens.Length + j;
                currentContacts.Add(pair);
                if (!previousContacts.Contains(pair)) Contacts++;
            }
        }
        previousContacts.Clear();
        previousContacts.UnionWith(currentContacts);
    }

    public void ExportCsv()
    {
        if (frames == 0 || Measuring) { Status = "Сначала завершите замер"; return; }
        try
        {
            Directory.CreateDirectory(ExportFolder);
            string name = scenario + "_" + System.DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
            LastExport = Path.Combine(ExportFolder, name + ".csv");
            File.WriteAllText(LastExport, rows.ToString(), Encoding.UTF8);
            File.WriteAllText(Path.Combine(ExportFolder, name + "_info.txt"), runInfo, Encoding.UTF8);
            Status = "Сохранены CSV и параметры запуска";
            Debug.Log("Results saved: " + LastExport);
        }
        catch (IOException error) { Status = "Ошибка записи: " + error.Message; }
        catch (System.UnauthorizedAccessException error) { Status = "Нет доступа: " + error.Message; }
    }
}
