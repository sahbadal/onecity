using System.Collections.Generic;
using System.IO;
using OneCity.Core;
using OneCity.Core.Editor;
using OneCity.Npc;
using OneCity.Npc.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OneCity.Dev.Editor
{
    public static class DevSceneBuilder
    {
        private const string SceneFolder = "Assets/Dev/Scenes";
        private const string SettingsFolder = "Assets/Dev/Settings";
        private const string MaterialFolder = "Assets/Dev/Materials";
        private const string CharacterFolder = "Assets/Dev/Characters";
        private const string SoundFolder = "Assets/Dev/Sounds";

        private const int BlocksPerSide = 3;
        private const float BlockSize = 18f;
        private const float RoadWidth = 8f;
        private const float FootpathWidth = 3f;
        private const float FootpathHeight = 0.05f;

        [MenuItem("Tools/OneCity Dev/Build Scene 01 - City Clock")]
        private static void BuildCityClockScene()
        {
            if (!TryStartScene("01_CityClock", new Vector3(0f, 22f, -34f), 35f, out Scene scene, out string path))
                return;

            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = Vector3.one * 5f;

            new GameObject("Crowd Preview").AddComponent<CrowdPreview>();
            Selection.activeGameObject = CityWorldCreator.Create(SettingsFolder).gameObject;
            EditorSceneManager.SaveScene(scene, path);
        }

        [MenuItem("Tools/OneCity Dev/Build Scene 02 - Sidewalk")]
        private static void BuildSidewalkScene()
        {
            if (!TryStartScene("02_Sidewalk", new Vector3(0f, 42f, -48f), 45f, out Scene scene, out string path))
                return;

            Material road = GetMaterial("Road", new Color(0.18f, 0.18f, 0.2f));
            Material footpath = GetMaterial("Footpath", new Color(0.62f, 0.62f, 0.6f));
            Material building = GetMaterial("Building", new Color(0.72f, 0.55f, 0.42f));
            Material crossing = GetMaterial("Crossing", new Color(0.9f, 0.9f, 0.9f));

            float spacing = BlockSize + RoadWidth;
            Transform city = new GameObject("City").transform;
            AddBox(city, "Road", road, new Vector3(0f, -0.5f, 0f), new Vector3(spacing * BlocksPerSide, 1f, spacing * BlocksPerSide));

            var network = new GameObject("Path Network").AddComponent<PathNetwork>();
            var corners = new int[BlocksPerSide, BlocksPerSide, 4];
            float corner = (BlockSize - FootpathWidth) * 0.5f;

            for (int x = 0; x < BlocksPerSide; x++)
            {
                for (int z = 0; z < BlocksPerSide; z++)
                {
                    float middle = (BlocksPerSide - 1) * 0.5f;
                    var centre = new Vector3((x - middle) * spacing, 0f, (z - middle) * spacing);
                    float height = 4f + (x * 5 + z * 3) % 5;
                    float buildingSize = BlockSize - FootpathWidth * 2f - 1f;
                    AddBox(city, "Footpath", footpath, centre + Vector3.up * (FootpathHeight * 0.5f), new Vector3(BlockSize, FootpathHeight, BlockSize));
                    AddBox(city, "Building", building, centre + Vector3.up * (height * 0.5f), new Vector3(buildingSize, height, buildingSize));

                    // Corners: 0 front left, 1 front right, 2 back right, 3 back left.
                    centre.y = FootpathHeight;
                    corners[x, z, 0] = network.AddNode(centre + new Vector3(-corner, 0f, -corner));
                    corners[x, z, 1] = network.AddNode(centre + new Vector3(corner, 0f, -corner));
                    corners[x, z, 2] = network.AddNode(centre + new Vector3(corner, 0f, corner));
                    corners[x, z, 3] = network.AddNode(centre + new Vector3(-corner, 0f, corner));
                    int door = network.AddNode(centre + new Vector3(0f, 0f, -corner), true);

                    network.SetLink(corners[x, z, 0], door, FootpathWidth);
                    network.SetLink(door, corners[x, z, 1], FootpathWidth);
                    network.SetLink(corners[x, z, 1], corners[x, z, 2], FootpathWidth);
                    network.SetLink(corners[x, z, 2], corners[x, z, 3], FootpathWidth);
                    network.SetLink(corners[x, z, 3], corners[x, z, 0], FootpathWidth);

                    if (x > 0)
                    {
                        AddCrossing(city, network, crossing, corners[x - 1, z, 1], corners[x, z, 0]);
                        AddCrossing(city, network, crossing, corners[x - 1, z, 2], corners[x, z, 3]);
                    }
                    if (z > 0)
                    {
                        AddCrossing(city, network, crossing, corners[x, z - 1, 3], corners[x, z, 0]);
                        AddCrossing(city, network, crossing, corners[x, z - 1, 2], corners[x, z, 1]);
                    }
                }
            }

            CreatePlayer(new Vector3(4f, 1f, -corner));

            new GameObject("Hud").AddComponent<CityHud>();
            PedestrianSystemCreator.Create(network, SettingsFolder);

            ShowNoArrivals(SettingsFolder);

            Selection.activeGameObject = CityWorldCreator.Create(SettingsFolder).gameObject;
            EditorSceneManager.SaveScene(scene, path);
        }

        [MenuItem("Tools/OneCity Dev/Build Scene 03 - Auto Footpath")]
        private static void BuildAutoFootpathScene()
        {
            if (!TryStartScene("03_AutoFootpath", new Vector3(0f, 85f, -95f), 45f, out Scene scene, out string path))
                return;

            CreateWarpedCity(new WarpedCity());

            // The paths are left empty on purpose: pressing Generate is what this scene is for.
            var network = new GameObject("Path Network").AddComponent<PathNetwork>();
            network.gameObject.AddComponent<AutoFootpath>();

            new GameObject("Hud").AddComponent<CityHud>();
            PedestrianSystemCreator.Create(network, SettingsFolder);
            CityWorldCreator.Create(SettingsFolder);
            Selection.activeGameObject = network.gameObject;
            EditorSceneManager.SaveScene(scene, path);
        }

        [MenuItem("Tools/OneCity Dev/Build Scene 04 - Places")]
        private static void BuildPlacesScene() => BuildLivingCity("04_Places", SettingsFolder, false);

        [MenuItem("Tools/OneCity Dev/Build Scene 05 - Goals")]
        private static void BuildGoalsScene() => BuildLivingCity("05_Goals", $"{SettingsFolder}/Goals", true);

        [MenuItem("Tools/OneCity Dev/Build Scene 06 - Daily Life")]
        private static void BuildDailyLifeScene() => BuildLivingCity("06_DailyLife", $"{SettingsFolder}/DailyLife", true);

        [MenuItem("Tools/OneCity Dev/Build Scene 07 - Reactions")]
        private static void BuildReactionsScene() => BuildLivingCity("07_Reactions", $"{SettingsFolder}/Reactions", true, true);

        [MenuItem("Tools/OneCity Dev/Build Scene 08 - Characters")]
        private static void BuildCharactersScene()
        {
            if (!AssetDatabase.IsValidFolder(CharacterFolder))
            {
                EditorUtility.DisplayDialog("No characters", $"Put characters and animations in {CharacterFolder} first.", "OK");
                return;
            }

            string folder = $"{SettingsFolder}/Characters";
            var settings = SettingsAssets.LoadOrCreate<PedestrianSettings>(folder);
            Debug.Log($"[OneCity] {CharacterMaker.Make(CharacterFolder, settings)}");

            // Full characters are drawn at every distance until the crowd rendering step, so fewer people for now.
            var data = new SerializedObject(settings);
            data.FindProperty("_maxPedestrians").intValue = 80;
            data.FindProperty("_minSpeed").floatValue = 0.9f;
            data.FindProperty("_maxSpeed").floatValue = 1.35f;
            data.FindProperty("_talkativeness").floatValue = 0.5f;
            data.ApplyModifiedPropertiesWithoutUndo();
            BuildLivingCity("08_Characters", folder, true, true);
        }

        [MenuItem("Tools/OneCity Dev/Build Scene 09 - Player")]
        private static void BuildPlayerScene()
        {
            string folder = $"{SettingsFolder}/Player";
            var settings = SettingsAssets.LoadOrCreate<PedestrianSettings>(folder);
            if (AssetDatabase.IsValidFolder($"{CharacterFolder}/Animations"))
                Debug.Log($"[OneCity] {CharacterMaker.Make(CharacterFolder, settings)}");
            BuildLivingCity("09_Player", folder, true, true, true);
        }

        [MenuItem("Tools/OneCity Dev/Build Scene 10 - Events")]
        private static void BuildEventsScene() => BuildFullScene("10_Events", $"{SettingsFolder}/Events");

        [MenuItem("Tools/OneCity Dev/Build Scene 11 - Activities")]
        private static void BuildActivitiesScene() => BuildFullScene("11_Activities", $"{SettingsFolder}/Activities");

        private static void BuildFullScene(string sceneName, string folder)
        {
            var settings = SettingsAssets.LoadOrCreate<PedestrianSettings>(folder);
            if (AssetDatabase.IsValidFolder($"{CharacterFolder}/Animations"))
                Debug.Log($"[OneCity] {CharacterMaker.Make(CharacterFolder, settings)}");
            if (!BuildLivingCity(sceneName, folder, true, true, true))
                return;

            foreach (CrowdEvent crowdEvent in StarterEvents.LoadOrCreate($"{folder}/Events"))
            {
                AddSounds(crowdEvent);
                CitySetup.AddEvent(crowdEvent);
            }
            Scene scene = SceneManager.GetActiveScene();
            EditorSceneManager.SaveScene(scene, scene.path);
        }

        [MenuItem("Tools/OneCity Dev/Build Scene 13 - Talk")]
        private static void BuildTalkScene()
        {
            string folder = $"{SettingsFolder}/Talk";
            BuildFullScene("13_Talk", folder);
            Scene scene = SceneManager.GetActiveScene();
            if (scene.name != "13_Talk")
                return;
            Debug.Log($"[OneCity] {CitySetup.AddSpeech(folder)}");
            GameObject.Find("Hud").AddComponent<TalkMenu>();
            EditorSceneManager.SaveScene(scene, scene.path);
        }

        [MenuItem("Tools/OneCity Dev/Build Scene 14 - Inside shops")]
        private static void BuildInsideScene()
        {
            string folder = $"{SettingsFolder}/Inside";
            BuildFullScene("14_Inside", folder);
            Scene scene = SceneManager.GetActiveScene();
            if (scene.name != "14_Inside")
                return;
            CitySetup.AddSpeech(folder);
            GameObject.Find("Hud").AddComponent<TalkMenu>();
            Vector3 player = GameObject.Find("Player").transform.position;
            Debug.Log($"[OneCity] {CitySetup.AddOpenShop(false, player)} {CitySetup.AddOpenShop(true, player)}");
            EditorSceneManager.SaveScene(scene, scene.path);
        }

        // Every sound in this folder is used as a scream.
        private static void AddSounds(CrowdEvent crowdEvent)
        {
            if (crowdEvent.name != "Explosion" || !AssetDatabase.IsValidFolder(SoundFolder))
                return;
            var sounds = new List<AudioClip>();
            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { SoundFolder }))
                sounds.Add(AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(guid)));
            foreach (CrowdEvent.Response response in crowdEvent.Responses)
                response.Sounds = sounds.ToArray();
            EditorUtility.SetDirty(crowdEvent);
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Tools/OneCity Dev/Build Scene 12 - Empty city for Setup")]
        private static void BuildSetupScene()
        {
            if (!TryStartScene("12_Setup", new Vector3(0f, 45f, -70f), 40f, out Scene scene, out string path))
                return;
            Transform root = CreateDemoCity(out WarpedCity city);
            AddColliders(root);
            WarpedCity.Prop stall = city.Props.Find(prop => prop.Name == "Food Stall");
            Vector3 street = stall.Position + stall.Rotation * new Vector3(0f, 0f, -1.8f);
            GameObject player = CreateWalkingPlayer(new Vector3(street.x, street.y + 0.2f, street.z));
            // The Setup window adds this, as it would for any player.
            Object.DestroyImmediate(player.GetComponent<CrowdObstacle>());
            new GameObject("Hud").AddComponent<CrowdView>();
            EditorSceneManager.SaveScene(scene, path);
            CitySetupWindow.Open();
        }

        private static Transform CreateDemoCity(out WarpedCity city)
        {
            city = new WarpedCity();
            Transform root = CreateWarpedCity(city);
            var propMaterials = new Dictionary<string, Material>
            {
                ["Food Stall"] = GetMaterial("Stall", new Color(0.95f, 0.6f, 0.1f)),
                ["Kiosk"] = GetMaterial("Stall", new Color(0.95f, 0.6f, 0.1f)),
                ["Shop Window"] = GetMaterial("Shop", new Color(0.3f, 0.6f, 0.9f)),
                ["Bus Stop"] = GetMaterial("BusStop", new Color(0.9f, 0.85f, 0.2f)),
                ["Office Door"] = GetMaterial("Office", new Color(0.55f, 0.35f, 0.75f)),
                ["ATM"] = GetMaterial("ATM", new Color(0.2f, 0.8f, 0.4f)),
                ["Bench"] = GetMaterial("Bench", new Color(0.45f, 0.28f, 0.15f))
            };
            foreach (WarpedCity.Prop prop in city.Props)
            {
                AddBox(root, prop.Name, propMaterials[prop.Name], prop.Position, prop.Size);
                root.GetChild(root.childCount - 1).rotation = prop.Rotation;
            }
            return root;
        }

        private static bool BuildLivingCity(string sceneName, string settingsFolder, bool hasGoals, bool hasPlayer = false, bool canWalk = false)
        {
            if (!TryStartScene(sceneName, new Vector3(0f, 45f, -70f), 40f, out Scene scene, out string path))
                return false;

            Transform root = CreateDemoCity(out WarpedCity city);
            var network = new GameObject("Path Network").AddComponent<PathNetwork>();
            AutoFootpathEditor.Generate(network.gameObject.AddComponent<AutoFootpath>());

            PedestrianSystem pedestrians = PedestrianSystemCreator.Create(network, settingsFolder);
            ShowNoArrivals(settingsFolder);
            if (hasGoals)
                PedestrianSystemEditor.AddStarterMind(pedestrians);
            Debug.Log($"[OneCity] {PedestrianSystemEditor.FindPlaces(pedestrians)}");

            var market = new GameObject("Crowd Zone - Evening market").AddComponent<CrowdZone>();
            market.transform.position = city.MarketCentre;
            market.Size = new Vector3(46f, 12f, 46f);
            var zone = new SerializedObject(market);
            zone.FindProperty("_crowd").floatValue = 6f;
            zone.FindProperty("_startHour").floatValue = 17f;
            zone.FindProperty("_endHour").floatValue = 22f;
            zone.ApplyModifiedPropertiesWithoutUndo();

            if (hasPlayer)
                AddPlayerAndAlarm(city, canWalk);
            if (canWalk)
                AddColliders(root);

            GameObject hud = new GameObject("Hud");
            hud.AddComponent<CityHud>();
            if (canWalk)
                hud.AddComponent<CrowdView>();
            Selection.activeGameObject = CityWorldCreator.Create(SettingsFolder).gameObject;
            EditorSceneManager.SaveScene(scene, path);
            return true;
        }

        private static void AddColliders(Transform city)
        {
            foreach (MeshFilter filter in city.GetComponentsInChildren<MeshFilter>())
            {
                if (!filter.TryGetComponent(out Collider _))
                    filter.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
            }
        }

        private static void AddPlayerAndAlarm(WarpedCity city, bool canWalk)
        {
            WarpedCity.Prop stall = city.Props.Find(prop => prop.Name == "Food Stall");
            // The back of the stall is against the wall, so the street is on its other side.
            Vector3 street = stall.Position + stall.Rotation * new Vector3(0f, 0f, -1.8f);
            if (canWalk)
                CreateWalkingPlayer(new Vector3(street.x, street.y + 0.2f, street.z));
            else
                CreatePlayer(new Vector3(street.x, street.y + 0.4f, street.z));

            var alarm = new GameObject("Crowd Alarm (press Set off)").AddComponent<CrowdAlarm>();
            alarm.transform.position = street + stall.Rotation * new Vector3(6f, 0f, -3f);

            // Close enough to see faces turn.
            Vector3 view = street + stall.Rotation * new Vector3(0f, 0f, -20f) + Vector3.up * 13f;
            Camera.main.transform.SetPositionAndRotation(view, Quaternion.LookRotation(street - view));
        }

        private static GameObject CreateWalkingPlayer(Vector3 position)
        {
            var player = new GameObject("Player");
            player.transform.position = position;
            var controller = player.AddComponent<CharacterController>();
            controller.center = new Vector3(0f, 0.93f, 0f);
            controller.height = 1.8f;
            controller.radius = 0.3f;
            player.AddComponent<CrowdObstacle>();
            player.AddComponent<DevPlayer>();

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.name = "Body";
            body.transform.SetParent(player.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            body.transform.localScale = new Vector3(0.5f, 0.9f, 0.5f);
            body.GetComponent<Renderer>().sharedMaterial = GetMaterial("Player", new Color(0.9f, 0.2f, 0.2f));
            return player;
        }

        private static void CreatePlayer(Vector3 position)
        {
            GameObject player = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            player.name = "Player (move me)";
            player.transform.position = position;
            player.transform.localScale = new Vector3(0.7f, 1f, 0.7f);
            player.GetComponent<Renderer>().sharedMaterial = GetMaterial("Player", new Color(0.9f, 0.2f, 0.2f));
            player.AddComponent<CrowdObstacle>();
        }

        // The camera sees the whole demo city, so nobody may pop in or out at a distance.
        private static void ShowNoArrivals(string folder)
        {
            var settings = new SerializedObject(SettingsAssets.LoadOrCreate<PedestrianSettings>(folder));
            settings.FindProperty("_hiddenDistance").floatValue = 200f;
            settings.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }

        private static Transform CreateWarpedCity(WarpedCity source)
        {
            var materials = new Dictionary<string, Material>
            {
                [WarpedCity.Road] = GetMaterial("Road", new Color(0.18f, 0.18f, 0.2f)),
                [WarpedCity.Footpath] = GetMaterial("Footpath", new Color(0.62f, 0.62f, 0.6f)),
                [WarpedCity.Building] = GetMaterial("Building", new Color(0.72f, 0.55f, 0.42f)),
                [WarpedCity.Lamp] = GetMaterial("Lamp", new Color(0.15f, 0.15f, 0.15f)),
                [WarpedCity.Grass] = GetMaterial("Grass", new Color(0.3f, 0.55f, 0.28f))
            };

            Transform city = new GameObject("City").transform;
            foreach (WarpedCity.Part part in source.Parts)
            {
                var mesh = new Mesh { name = part.Kind };
                mesh.SetVertices(part.Vertices);
                mesh.SetTriangles(part.Triangles, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();

                var piece = new GameObject(part.Kind, typeof(MeshFilter), typeof(MeshRenderer)) { isStatic = true };
                piece.transform.SetParent(city, false);
                piece.GetComponent<MeshFilter>().sharedMesh = mesh;
                piece.GetComponent<MeshRenderer>().sharedMaterial = materials[part.Kind];
            }
            return city;
        }

        private static bool TryStartScene(string sceneName, Vector3 cameraPosition, float cameraPitch, out Scene scene, out string path)
        {
            scene = default;
            path = $"{SceneFolder}/{sceneName}.unity";
            if (File.Exists(path) && !EditorUtility.DisplayDialog("Rebuild scene?", $"{path} will be replaced.", "Replace", "Cancel"))
                return false;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return false;

            Directory.CreateDirectory(SceneFolder);
            AssetDatabase.Refresh();
            scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            Camera.main.transform.SetPositionAndRotation(cameraPosition, Quaternion.Euler(cameraPitch, 0f, 0f));
            Object.FindFirstObjectByType<Light>().gameObject.AddComponent<SunPreview>();
            return true;
        }

        private static void AddCrossing(Transform parent, PathNetwork network, Material material, int from, int to)
        {
            network.SetLink(from, to, FootpathWidth);
            Vector3 a = network.GetPosition(from);
            Vector3 b = network.GetPosition(to);
            bool alongX = Mathf.Abs(b.x - a.x) > Mathf.Abs(b.z - a.z);

            const int stripes = 5;
            for (int i = 0; i < stripes; i++)
            {
                float t = (i + 0.5f) / stripes;
                Vector3 position = (a + b) * 0.5f + (b - a).normalized * ((t - 0.5f) * RoadWidth);
                position.y = FootpathHeight * 0.5f;
                Vector3 size = alongX
                    ? new Vector3(0.8f, FootpathHeight, FootpathWidth)
                    : new Vector3(FootpathWidth, FootpathHeight, 0.8f);
                AddBox(parent, "Crossing", material, position, size);
            }
        }

        private static void AddBox(Transform parent, string boxName, Material material, Vector3 position, Vector3 size)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = boxName;
            box.isStatic = true;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = position;
            box.transform.localScale = size;
            box.GetComponent<Renderer>().sharedMaterial = material;
        }

        private static Material GetMaterial(string materialName, Color color)
        {
            string path = $"{MaterialFolder}/{materialName}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null)
                return material;

            Directory.CreateDirectory(MaterialFolder);
            AssetDatabase.Refresh();
            material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = color };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }
    }
}
