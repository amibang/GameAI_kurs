using System.Collections.Generic;
using System.IO;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Генератор работает только в редакторе. В игре используются сохранённые объекты сцены.
public static class CitySceneBuilder
{
    public const string ScenePath = "Assets/Scenes/Scene1.unity";
    const string DataFolder = "Assets/Navigation";

    [MenuItem("City/Create city scene")]
    public static void CreateScene()
    {
        if (File.Exists(ScenePath))
        {
            Debug.Log("Сцена уже существует. Откройте " + ScenePath + ". Она не будет перезаписана.");
            return;
        }
        Directory.CreateDirectory(DataFolder);
        Directory.CreateDirectory("Assets/Materials");
        AssetDatabase.Refresh();
        Scene previous = SceneManager.GetActiveScene();
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        scene.name = "Scene1";
        Random.State previousRandom = Random.state;
        Random.InitState(42);

        GameObject city = new GameObject("City");
        Transform buildings = Group("Buildings - replace cubes with models", city.transform);
        Cube("Ground", city.transform, new Vector3(0, -0.25f, 0), new Vector3(72, 0.5f, 72));
        Transform places = Group("Places of interest");
        var homes = new List<Transform>();
        var work = new List<Transform>();
        var shops = new List<Transform>();
        float[] coordinates = { -24, -9, 9, 24 };
        int number = 0;
        foreach (float x in coordinates)
        foreach (float z in coordinates)
        {
            if (Mathf.Abs(x) == 9 && Mathf.Abs(z) == 9) continue;
            float width = Random.Range(6f, 9f);
            float depth = Random.Range(6f, 9f);
            float height = Random.Range(4f, 11f);
            string kind = number % 3 == 0 ? "Home" : number % 3 == 1 ? "Work" : "Shop";
            Cube($"Building {++number:00} - {kind}", buildings,
                new Vector3(x, height / 2, z), new Vector3(width, height, depth));
            Transform point = Group($"{kind} {number:00}", places);
            point.position = new Vector3(x, 0, z - depth / 2 - 2);
            if (kind == "Home") homes.Add(point);
            else if (kind == "Work") work.Add(point);
            else shops.Add(point);
        }
        Transform square = Group("Town square", places);
        square.position = Vector3.zero;
        Transform refugeRoot = Group("Safe places");
        var refuges = new List<Transform>();
        Vector3[] refugePositions = {
            new Vector3(-32, 0, -32), new Vector3(0, 0, -32), new Vector3(32, 0, -32),
            new Vector3(-32, 0, 0), new Vector3(32, 0, 0),
            new Vector3(-32, 0, 32), new Vector3(0, 0, 32), new Vector3(32, 0, 32)
        };
        for (int i = 0; i < refugePositions.Length; i++)
        {
            Transform refuge = Group("Safe place " + (i + 1), refugeRoot);
            refuge.position = refugePositions[i];
            refuges.Add(refuge);
        }

        NavMeshSurface surface = city.AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.Children;
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        Physics.SyncTransforms();
        surface.BuildNavMesh();
        NavMeshData navData = Object.Instantiate(surface.navMeshData);
        AssetDatabase.CreateAsset(navData, DataFolder + "/CityNavMesh.asset");
        surface.RemoveData();
        surface.navMeshData = navData;
        surface.AddData();

        GameObject simulation = new GameObject("Simulation");
        CityClock clock = simulation.AddComponent<CityClock>();
        CrowdMetrics metrics = simulation.AddComponent<CrowdMetrics>();
        GameObject threatObject = new GameObject("Danger - move to change threat location");
        DangerZone danger = threatObject.AddComponent<DangerZone>();
        danger.marker = Cube("Danger marker", threatObject.transform, new Vector3(0, 1.5f, 0), new Vector3(1, 3, 1));
        danger.marker.GetComponent<Collider>().enabled = false;
        danger.marker.SetActive(false);
        Transform population = Group("Citizens (50)");
        var citizens = new List<Citizen>();
        var positions = new List<Vector3>();
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        for (int i = 0; i < 50; i++)
        {
            Vector3 spawn = FindSpawn(positions);
            positions.Add(spawn);
            GameObject person = new GameObject($"Citizen {i + 1:00}");
            person.transform.SetParent(population);
            person.transform.position = spawn;
            GameObject primitive = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            CitySceneTools.SetCapsuleGeometry(person, primitive.GetComponent<MeshFilter>().sharedMesh);
            Object.DestroyImmediate(primitive);
            Material material = new Material(shader);
            material.SetColor("_BaseColor", Color.HSVToRGB(i / 50f, 0.7f, 0.9f));
            AssetDatabase.CreateAsset(material, $"Assets/Materials/Citizen{i + 1:00}.mat");
            person.GetComponent<Renderer>().sharedMaterial = material;
            NavMeshAgent agent = person.AddComponent<NavMeshAgent>();
            agent.radius = 0.35f;
            agent.height = 2;
            agent.speed = Random.Range(1.8f, 2.4f);
            agent.angularSpeed = 360;
            agent.acceleration = 12;
            agent.stoppingDistance = 0.35f;
            agent.avoidancePriority = 20 + i;
            Citizen citizen = person.AddComponent<Citizen>();
            citizen.clock = clock;
            citizen.danger = danger;
            citizen.safePlaces = refuges.ToArray();
            citizen.walkSpeed = agent.speed;
            citizen.runSpeed = agent.speed * 2;
            float shift = Random.Range(-0.5f, 0.5f);
            Transform home = homes[i % homes.Count];
            citizen.schedule = new[] {
                Entry(0, home), Entry(8 + shift, work[(i / 2) % work.Count]),
                Entry(12 + shift, shops[(i / 3) % shops.Count]),
                Entry(17 + shift, square), Entry(21 + shift, home)
            };
            citizens.Add(citizen);
        }
        metrics.citizens = citizens.ToArray();
        metrics.danger = danger;
        ExperimentRunner experiments = simulation.AddComponent<ExperimentRunner>();
        experiments.clock = clock;
        experiments.danger = danger;
        experiments.metrics = metrics;
        CitySceneTools.CreateUi(clock, danger, metrics, experiments);
        metrics.clock = clock;
        GameObject cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
        cameraObject.tag = "MainCamera";
        cameraObject.transform.position = new Vector3(48, 65, -60);
        cameraObject.transform.LookAt(Vector3.zero);
        Camera camera = cameraObject.GetComponent<Camera>();
        camera.orthographic = false;
        camera.fieldOfView = 55;
        camera.orthographicSize = 48;
        camera.farClipPlane = 250;
        camera.clearFlags = CameraClearFlags.Skybox;
        RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
        GameObject sun = new GameObject("Sun", typeof(Light));
        sun.transform.rotation = Quaternion.Euler(55, -35, 0);
        Light light = sun.GetComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.3f;
        light.shadows = LightShadows.Soft;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.65f, 0.68f, 0.72f);
        RenderSettings.sun = light;
        Random.state = previousRandom;
        EditorSceneManager.SaveScene(scene, ScenePath);
        var buildScenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        buildScenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
        EditorBuildSettings.scenes = buildScenes.ToArray();
        AssetDatabase.SaveAssets();
        if (previous.IsValid() && !previous.isDirty && previous.path.EndsWith("/SampleScene.unity"))
            EditorSceneManager.CloseScene(previous, true);
        Selection.activeGameObject = simulation;
        if (SceneView.lastActiveSceneView != null)
            SceneView.lastActiveSceneView.LookAt(Vector3.zero, Quaternion.Euler(60, 0, 0), 55);
        Debug.Log("City city created: 12 buildings, 50 citizens, saved NavMesh.");
    }

    [MenuItem("City/Rebake city navigation")]
    public static void RebakeNavigation()
    {
        if (Application.isPlaying) return;
        NavMeshSurface surface = Object.FindFirstObjectByType<NavMeshSurface>();
        if (surface == null) return;
        Physics.SyncTransforms();
        surface.BuildNavMesh();
        NavMeshData saved = AssetDatabase.LoadAssetAtPath<NavMeshData>(DataFolder + "/CityNavMesh.asset");
        EditorUtility.CopySerialized(surface.navMeshData, saved);
        surface.RemoveData();
        surface.navMeshData = saved;
        surface.AddData();
        var occupied = new List<Vector3>();
        foreach (Citizen citizen in Object.FindObjectsByType<Citizen>(FindObjectsSortMode.None))
        {
            citizen.arrivalSpread = 3;
            NavMeshPath path = new NavMeshPath();
            if (!NavMesh.CalculatePath(citizen.transform.position, Vector3.zero, NavMesh.AllAreas, path) ||
                path.status != NavMeshPathStatus.PathComplete)
                citizen.transform.position = FindSpawn(occupied);
            occupied.Add(citizen.transform.position);
        }
        EditorUtility.SetDirty(saved);
        EditorSceneManager.MarkSceneDirty(surface.gameObject.scene);
        EditorSceneManager.SaveScene(surface.gameObject.scene);
        AssetDatabase.SaveAssets();
        Debug.Log("City navigation rebaked and saved.");
    }

    static Citizen.ScheduleEntry Entry(float hour, Transform place)
    {
        return new Citizen.ScheduleEntry { hour = hour, place = place };
    }

    static Vector3 FindSpawn(List<Vector3> occupied)
    {
        for (int attempt = 0; attempt < 1000; attempt++)
        {
            Vector3 point = new Vector3(Random.Range(-32f, 32f), 0, Random.Range(-32f, 32f));
            if (!NavMesh.SamplePosition(point, out NavMeshHit hit, 2, NavMesh.AllAreas) || hit.position.y > 0.1f)
                continue;
            if (occupied.Exists(other => Vector3.Distance(other, hit.position) < 1.4f)) continue;
            if (Physics.CheckCapsule(hit.position + Vector3.up * 0.6f,
                                     hit.position + Vector3.up * 1.4f, 0.4f)) continue;
            NavMeshPath path = new NavMeshPath();
            if (!NavMesh.CalculatePath(hit.position, Vector3.zero, NavMesh.AllAreas, path) ||
                path.status != NavMeshPathStatus.PathComplete) continue;
            return hit.position;
        }
        throw new System.InvalidOperationException("Не удалось найти свободное место для жителя.");
    }

    static Transform Group(string name, Transform parent = null)
    {
        GameObject group = new GameObject(name);
        group.transform.SetParent(parent, false);
        return group.transform;
    }

    static GameObject Cube(string name, Transform parent, Vector3 position, Vector3 scale)
    {
        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = name;
        cube.transform.SetParent(parent, false);
        cube.transform.localPosition = position;
        cube.transform.localScale = scale;
        return cube;
    }
}
