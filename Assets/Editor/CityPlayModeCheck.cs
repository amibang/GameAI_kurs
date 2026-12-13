using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;

// Проверка настоящей сцены в Play Mode; результат остаётся в Temp/CityCheck.txt.
[InitializeOnLoad]
public static class CityPlayModeCheck
{
    const string Running = "CityCheck.Running";
    static int phase;
    static double started;
    static float phaseTime;
    static Citizen[] citizens;
    static Vector3[] initialPositions;
    static CityClock clock;
    static DangerZone danger;
    static CrowdMetrics metrics;
    static string report;

    static CityPlayModeCheck()
    {
        EditorApplication.update += Tick;
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredEditMode) return;
            SessionState.SetBool(Running, false);
            phase = 0;
            started = 0;
        };
    }

    [MenuItem("City/Check simulation in Play Mode")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene(CitySceneBuilder.ScenePath);
        SessionState.SetBool(Running, true);
        EditorApplication.isPlaying = true;
    }

    static void Tick()
    {
        if (!SessionState.GetBool(Running, false)) return;
        if (!EditorApplication.isPlaying) return;
        if (started == 0) started = EditorApplication.timeSinceStartup;
        if (EditorApplication.timeSinceStartup - started > 150)
        {
            Finish("FAIL: timeout");
            return;
        }
        try { Step(); }
        catch (Exception error) { Finish("FAIL: " + error + "\n" + report); }
    }

    static void Step()
    {
        if (Time.time < 1) return;
        if (phase == 0)
        {
            report = "";
            citizens = UnityEngine.Object.FindObjectsByType<Citizen>(FindObjectsSortMode.None);
            clock = UnityEngine.Object.FindFirstObjectByType<CityClock>();
            danger = UnityEngine.Object.FindFirstObjectByType<DangerZone>();
            metrics = UnityEngine.Object.FindFirstObjectByType<CrowdMetrics>();
            Require(citizens.Length == 50, "50 citizens");
            Require(citizens.All(c => c.transform.childCount == 0 && c.GetComponent<Renderer>() != null &&
                c.GetComponent<CapsuleCollider>() != null), "all citizens are independent capsules without empty parents");
            SimulationPanel ui = UnityEngine.Object.FindFirstObjectByType<SimulationPanel>();
            Canvas canvas = ui.GetComponent<Canvas>();
            Require(canvas != null && canvas.gameObject.scene.path == CitySceneBuilder.ScenePath,
                "Canvas and UI are in the saved main scene");
            foreach (Button button in canvas.GetComponentsInChildren<Button>(true))
            {
                Require(button.GetComponent<Image>().color == Color.white &&
                    button.GetComponentInChildren<Text>().color == Color.black,
                    "white buttons and black text", false);
                Require(button.onClick.GetPersistentEventCount() == 1, "saved button event", false);
            }
            report += "PASS: all UI buttons have saved handlers and plain white/black appearance\n";
            Require(citizens.All(c => c.GetComponent<NavMeshAgent>().isOnNavMesh), "all citizens on saved NavMesh");
            foreach (Citizen citizen in citizens)
            foreach (Citizen.ScheduleEntry entry in citizen.schedule)
            {
                Require(entry.place != null, "schedule references", false);
                NavMeshPath path = new NavMeshPath();
                Require(citizen.GetComponent<NavMeshAgent>().CalculatePath(entry.place.position, path) &&
                        path.status == NavMeshPathStatus.PathComplete, "reachable schedule destination: " + citizen.name + " -> " + entry.place.name + " | status=" + path.status + " | from=" + citizen.transform.position + " | to=" + entry.place.position, false);
            }
            report += "PASS: all 250 scheduled destinations reachable\n";
            Require(citizens.All(c => c.GetComponentInChildren<Renderer>().sharedMaterial != null), "NPC materials");
            clock.automaticTime = false;
            clock.hour = 10;
            Time.timeScale = 3;
            initialPositions = citizens.Select(c => c.transform.position).ToArray();
            metrics.measurementDuration = 4;
            metrics.StartMeasurement();
            phaseTime = Time.time;
            phase = 1;
        }
        else if (phase == 1 && Time.time - phaseTime > 16)
        {
            int moved = citizens.Where((c, i) => Vector3.Distance(c.transform.position, initialPositions[i]) > 0.5f).Count();
            Require(moved >= 40, "movement toward work: " + moved + "/50");
            Require(!metrics.Measuring && metrics.AverageFps > 0, "timed FPS measurement finishes");
            metrics.ExportCsv();
            Require(File.Exists(metrics.LastExport), "CSV exported");
            Require(File.ReadAllLines(metrics.LastExport).Length >= 3, "CSV contains measurements");
            clock.SetPaused(true);
            phaseTime = Time.unscaledTime;
            phase = 10;
        }
        else if (phase == 10 && Time.unscaledTime - phaseTime > 0.25f)
        {
            initialPositions = citizens.Select(c => c.transform.position).ToArray();
            metrics.StartMeasurement("pause_test");
            phaseTime = Time.unscaledTime;
            phase = 11;
        }
        else if (phase == 11 && Time.unscaledTime - phaseTime > 1)
        {
            Require(citizens.All(c => c.GetComponent<NavMeshAgent>().isStopped), "pause stops every NavMeshAgent");
            Require(citizens.Where((c, i) => Vector3.Distance(c.transform.position, initialPositions[i]) > 0.01f).Count() == 0,
                "no citizen movement while paused");
            Require(metrics.Elapsed == 0 && clock.hour == 10 && Time.timeScale == 0, "pause freezes measurement and day clock");
            metrics.StopMeasurement();
            SimulationPanel ui = UnityEngine.Object.FindFirstObjectByType<SimulationPanel>();
            ui.pauseText.GetComponentInParent<Button>().onClick.Invoke();
            Require(!clock.paused && clock.automaticTime && Time.timeScale == 3, "Continue button restores the automatic day clock and previous speed");
            metrics.StartMeasurement("resume_test");
            phaseTime = Time.time;
            phase = 12;
        }
        else if (phase == 12 && Time.time - phaseTime > 2)
        {
            float expectedHour = 10 + (Time.time - phaseTime) * 24 / clock.dayDuration;
            Require(Mathf.Abs(clock.hour - expectedHour) < 0.03f, "day clock resumes at the same speed");
            Require(citizens.All(c => !c.GetComponent<NavMeshAgent>().isStopped), "citizens resume movement");
            Require(metrics.Elapsed > 0, "measurement resumes");
            metrics.StopMeasurement();
            SimulationPanel ui = UnityEngine.Object.FindFirstObjectByType<SimulationPanel>();
            ui.timeButtons[1].onClick.Invoke();
            Require(clock.hour == 10 && clock.automaticTime, "day selector keeps the clock running");
            clock.automaticTime = false;
            clock.hour = 19;
            phaseTime = Time.time;
            phase = 2;
        }
        else if (phase == 2 && Time.time - phaseTime > 36)
        {
            danger.active = true;
            int nearby = citizens.Count(c => danger.Threatens(c.transform.position));
            Require(nearby >= 35, "citizens gathered near square: " + nearby);
            phaseTime = Time.time;
            phase = 3;
        }
        else if (phase == 3 && Time.time - phaseTime > 1)
        {
            Require(citizens.Count(c => c.CurrentState == Citizen.State.Fleeing) >= 35, "danger triggers fleeing");
            phaseTime = Time.time;
            phase = 4;
        }
        else if (phase == 4 && Time.time - phaseTime > 22)
        {
            int remaining = citizens.Count(c => danger.Threatens(c.transform.position));
            Require(remaining <= 5, "escape from danger, remaining: " + remaining);
            danger.active = false;
            phaseTime = Time.time;
            phase = 5;
        }
        else if (phase == 5 && Time.time - phaseTime > 1)
        {
            Require(citizens.All(c => c.CurrentState != Citizen.State.Fleeing), "return to schedule after danger");
            clock.hour = 6;
            phaseTime = Time.time;
            phase = 6;
        }
        else if (phase == 6 && Time.time - phaseTime > 1)
        {
            Require(citizens.All(c => c.CurrentPlace.name.StartsWith("Home")), "home schedule after day wraps");
            Time.timeScale = 1;
            UnityEngine.Object.FindFirstObjectByType<ExperimentRunner>().StartRun(false);
            initialPositions = metrics.citizens.Select(c => c.transform.position).ToArray();
            Require(metrics.InsideRadius == 50, "experiment starts with 50 citizens on the square");
            phase = 20;
        }
        else if (phase == 20 && !metrics.Measuring && clock.automaticTime)
        {
            Require(metrics.Elapsed >= 30 && !danger.active, "normal experiment completes 30 seconds");
            Require(clock.automaticTime, "day clock restored after the experiment");
            metrics.ExportCsv();
            Require(Path.GetFileName(metrics.LastExport).StartsWith("normal_"), "normal CSV identified by name");
            Require(File.Exists(metrics.LastExport.Replace(".csv", "_info.txt")), "run metadata exported");
            UnityEngine.Object.FindFirstObjectByType<ExperimentRunner>().StartRun(true);
            Require(metrics.citizens.Where((c, i) => Vector3.Distance(c.transform.position, initialPositions[i]) > 0.01f).Count() == 0,
                "both experiments start from identical positions");
            phase = 21;
        }
        else if (phase == 21 && !metrics.Measuring)
        {
            Require(metrics.Elapsed >= 30 && danger.active, "danger experiment completes 30 seconds");
            Require(metrics.InsideRadius == 0, "all citizens escape the threat radius");
            metrics.ExportCsv();
            Require(Path.GetFileName(metrics.LastExport).StartsWith("danger_"), "danger CSV identified by name");
            string[] lines = File.ReadAllLines(metrics.LastExport);
            Require(lines.Length >= 31 && lines[0].Contains("inside_threat_radius"), "CSV records evacuation progress");
            Finish("PASS: simulation check completed\n" + report);
        }
    }

    static void Require(bool condition, string message, bool record = true)
    {
        if (!condition) throw new Exception(message);
        if (record) report += "PASS: " + message + "\n";
    }

    static void Finish(string result)
    {
        File.WriteAllText("Temp/CityCheck.txt", result);
        Debug.Log(result);
        if (clock != null) clock.SetPaused(false);
        Time.timeScale = 1;
        SessionState.SetBool(Running, false);
        EditorApplication.isPlaying = false;
        phase = 0;
        started = 0;
    }
}
