using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

// Подготовка сохранённых объектов сцены. В Play Mode ничего не создаётся.
public static class CitySceneTools
{
    const string MeshPath = "Assets/Models/CitizenCapsule.asset";
    static Font Font => Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

    [InitializeOnLoadMethod]
    static void UpdateExistingScene()
    {
        EditorApplication.delayCall += () =>
        {
            if (Application.isPlaying || UnityEngine.SceneManagement.SceneManager.GetActiveScene().path != CitySceneBuilder.ScenePath)
                return;
            if (Object.FindFirstObjectByType<Canvas>() == null) UpdateStructure();
        };
    }

    [MenuItem("City/Update scene structure")]
    public static void UpdateStructure()
    {
        if (Application.isPlaying) return;
        foreach (Citizen citizen in Object.FindObjectsByType<Citizen>(FindObjectsSortMode.None))
        {
            if (citizen.GetComponent<MeshFilter>() != null) continue;
            MeshFilter body = citizen.GetComponentInChildren<MeshFilter>();
            Material material = body.GetComponent<Renderer>().sharedMaterial;
            SetCapsuleGeometry(citizen.gameObject, body.sharedMesh);
            citizen.GetComponent<Renderer>().sharedMaterial = material;
            Object.DestroyImmediate(body.gameObject);
        }
        CityClock clock = Object.FindFirstObjectByType<CityClock>();
        CrowdMetrics metrics = Object.FindFirstObjectByType<CrowdMetrics>();
        DangerZone danger = Object.FindFirstObjectByType<DangerZone>();
        ExperimentRunner experiments = Object.FindFirstObjectByType<ExperimentRunner>();
        if (Object.FindFirstObjectByType<Canvas>() == null)
        {
            SimulationPanel oldPanel = Object.FindFirstObjectByType<SimulationPanel>();
            if (oldPanel != null) Object.DestroyImmediate(oldPanel);
            CreateUi(clock, danger, metrics, experiments);
        }
        clock.automaticTime = true;
        EditorSceneManager.MarkSceneDirty(clock.gameObject.scene);
        EditorSceneManager.SaveScene(clock.gameObject.scene);
        AssetDatabase.SaveAssets();
        Debug.Log("Scene updated: saved Canvas and 50 independent capsule objects.");
    }

    // Общая геометрия обычной капсулы с точкой отсчёта у ног.
    // Это сохраняет прежнюю навигацию и размеры при удалении пустого родителя.
    public static void SetCapsuleGeometry(GameObject person, Mesh source)
    {
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
        if (mesh == null)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Models")) AssetDatabase.CreateFolder("Assets", "Models");
            mesh = Object.Instantiate(source);
            mesh.name = "Citizen Capsule";
            Vector3[] vertices = mesh.vertices;
            Vector3[] normals = mesh.normals;
            for (int i = 0; i < vertices.Length; i++)
            {
                vertices[i] = Vector3.Scale(vertices[i], new Vector3(0.7f, 1, 0.7f)) + Vector3.up;
                normals[i] = new Vector3(normals[i].x / 0.7f, normals[i].y, normals[i].z / 0.7f).normalized;
            }
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, MeshPath);
        }
        MeshFilter filter = person.GetComponent<MeshFilter>();
        if (filter == null) filter = person.AddComponent<MeshFilter>();
        filter.sharedMesh = mesh;
        if (person.GetComponent<MeshRenderer>() == null) person.AddComponent<MeshRenderer>();
        CapsuleCollider collider = person.GetComponent<CapsuleCollider>();
        if (collider == null) collider = person.AddComponent<CapsuleCollider>();
        collider.center = Vector3.up;
        collider.radius = 0.35f;
        collider.height = 2;
    }

    public static SimulationPanel CreateUi(CityClock clock, DangerZone danger, CrowdMetrics metrics, ExperimentRunner experiments)
    {
        GameObject canvasObject = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.matchWidthOrHeight = 0.5f;
        SimulationPanel ui = canvasObject.AddComponent<SimulationPanel>();
        ui.clock = clock;
        ui.danger = danger;
        ui.metrics = metrics;
        ui.experiments = experiments;

        RectTransform panel = Rect("Control Panel", canvas.transform);
        panel.anchorMin = panel.anchorMax = new Vector2(0, 1);
        panel.pivot = new Vector2(0, 1);
        panel.anchoredPosition = new Vector2(12, -12);
        panel.sizeDelta = new Vector2(280, 0);
        panel.gameObject.AddComponent<Image>().color = new Color(0.9f, 0.9f, 0.9f, 0.96f);
        VerticalLayoutGroup layout = Vertical(panel);
        layout.padding = new RectOffset(8, 8, 8, 8);
        panel.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        ui.visibilityText = Button(panel, "Visibility Button", "Скрыть управление", ui.ToggleVisibility).GetComponentInChildren<Text>();
        RectTransform controls = Rect("Controls", panel);
        Vertical(controls);
        ui.controls = controls.gameObject;
        ui.timeText = Label(controls, "Time", "07:00     Жителей: 50");
        ui.fpsText = Label(controls, "FPS", "FPS: —");
        ui.contactsText = Label(controls, "Contacts", "Контакты: 0");
        ui.durationText = Label(controls, "Duration", "Замер: 0 / 30 с");
        ui.pauseText = Button(controls, "Pause Button", "Пауза", ui.TogglePause).GetComponentInChildren<Text>();
        ui.dangerButton = Button(controls, "Danger Button", "Включить опасность", ui.ToggleDanger);
        ui.dangerText = ui.dangerButton.GetComponentInChildren<Text>();
        RectTransform times = Rect("Time Buttons", controls);
        Height(times, 28);
        HorizontalLayoutGroup row = times.gameObject.AddComponent<HorizontalLayoutGroup>();
        row.spacing = 4;
        row.childControlWidth = row.childControlHeight = true;
        row.childForceExpandWidth = true;
        row.childForceExpandHeight = false;
        ui.timeButtons = new[] {
            Button(times, "Home Button", "Дом", ui.SelectHome),
            Button(times, "Work Button", "Работа", ui.SelectWork),
            Button(times, "Shop Button", "Магазин", ui.SelectShop),
            Button(times, "Square Button", "Площадь", ui.SelectSquare)
        };
        Label(controls, "Experiments Label", "Эксперименты — по 30 секунд:");
        ui.normalButton = Button(controls, "Normal Run Button", "1. Обычное движение", ui.StartNormal);
        ui.evacuationButton = Button(controls, "Evacuation Run Button", "2. Бегство от опасности", ui.StartEvacuation);
        ui.stopButton = Button(controls, "Stop Measurement Button", "Завершить замер досрочно", ui.StopMeasurement);
        ui.stopButton.gameObject.SetActive(false);
        ui.saveButton = Button(controls, "Save CSV Button", "Сохранить CSV", ui.SaveCsv);
        Button(controls, "Open Results Button", "Открыть папку результатов", ui.OpenResults);
        ui.statusText = Label(controls, "Status", "Выберите режим эксперимента", 40);
        ui.exportText = Label(controls, "Export File", "", 32);
        ui.exportText.fontSize = 12;

        if (Object.FindFirstObjectByType<EventSystem>() == null)
        {
            GameObject events = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            events.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }
        return ui;
    }

    static RectTransform Rect(string name, Transform parent)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        obj.transform.SetParent(parent, false);
        return obj.GetComponent<RectTransform>();
    }

    static VerticalLayoutGroup Vertical(RectTransform rect)
    {
        VerticalLayoutGroup group = rect.gameObject.AddComponent<VerticalLayoutGroup>();
        group.spacing = 4;
        group.childControlWidth = group.childControlHeight = true;
        group.childForceExpandWidth = true;
        group.childForceExpandHeight = false;
        return group;
    }

    static void Height(RectTransform rect, float height)
    {
        LayoutElement element = rect.gameObject.AddComponent<LayoutElement>();
        element.preferredHeight = height;
        element.flexibleWidth = 1;
    }

    static Text Label(Transform parent, string name, string value, float height = 20)
    {
        RectTransform rect = Rect(name, parent);
        Height(rect, height);
        Text text = rect.gameObject.AddComponent<Text>();
        text.font = Font;
        text.fontSize = 14;
        text.color = Color.black;
        text.text = value;
        text.alignment = TextAnchor.MiddleLeft;
        text.raycastTarget = false;
        return text;
    }

    static Button Button(Transform parent, string name, string caption, UnityAction action)
    {
        RectTransform rect = Rect(name, parent);
        Height(rect, 28);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = Color.white;
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.None;
        Text text = Label(rect, "Text", caption, 28);
        text.alignment = TextAnchor.MiddleCenter;
        RectTransform textRect = text.rectTransform;
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = textRect.offsetMax = Vector2.zero;
        UnityEventTools.AddPersistentListener(button.onClick, action);
        return button;
    }
}
