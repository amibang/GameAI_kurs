using System.IO;
using UnityEngine;
using UnityEngine.UI;

// Ссылки ведут на обычные объекты Canvas, сохранённые в Scene1.
public class SimulationPanel : MonoBehaviour
{
    public CityClock clock;
    public DangerZone danger;
    public CrowdMetrics metrics;
    public ExperimentRunner experiments;
    public GameObject controls;
    public Text visibilityText, timeText, fpsText, contactsText, durationText;
    public Text pauseText, dangerText, statusText, exportText;
    public Button dangerButton, normalButton, evacuationButton, stopButton, saveButton;
    public Button[] timeButtons;

    void Update()
    {
        visibilityText.text = controls.activeSelf ? "Скрыть управление" : "Показать управление";
        timeText.text = $"{clock.DisplayTime}     Жителей: {metrics.ActiveCitizens}";
        if (metrics.Measuring) timeText.text += "  (замер)";
        fpsText.text = $"FPS: {metrics.CurrentFps:F0}   Средний: {metrics.AverageFps:F1}";
        contactsText.text = $"Контакты: {metrics.Contacts}   В радиусе: {metrics.InsideRadius}";
        durationText.text = $"Замер: {metrics.Elapsed:F1} / {metrics.measurementDuration:F0} с";
        pauseText.text = clock.paused ? "Продолжить" : "Пауза";
        dangerText.text = danger.active ? "Убрать опасность" : "Включить опасность";
        dangerButton.interactable = !metrics.Measuring;
        normalButton.interactable = !metrics.Measuring;
        evacuationButton.interactable = !metrics.Measuring;
        foreach (Button button in timeButtons) button.interactable = !metrics.Measuring;
        stopButton.gameObject.SetActive(metrics.Measuring);
        saveButton.interactable = !metrics.Measuring && metrics.Elapsed > 0;
        statusText.text = metrics.Status;
        exportText.text = Path.GetFileName(metrics.LastExport);
    }

    public void ToggleVisibility() => controls.SetActive(!controls.activeSelf);

    public void TogglePause()
    {
        clock.SetPaused(!clock.paused);
        if (!clock.paused && !metrics.Measuring) clock.automaticTime = true;
    }

    public void ToggleDanger() => danger.active = !danger.active;
    public void SelectHome() => SelectHour(6);
    public void SelectWork() => SelectHour(10);
    public void SelectShop() => SelectHour(14);
    public void SelectSquare() => SelectHour(19);
    public void StartNormal() => experiments.StartRun(false);
    public void StartEvacuation() => experiments.StartRun(true);
    public void StopMeasurement() => metrics.StopMeasurement();
    public void SaveCsv() => metrics.ExportCsv();
    public void OpenResults() => Application.OpenURL(new System.Uri(metrics.ExportFolder).AbsoluteUri);

    void SelectHour(float hour)
    {
        clock.hour = hour;
        clock.automaticTime = true;
    }
}
