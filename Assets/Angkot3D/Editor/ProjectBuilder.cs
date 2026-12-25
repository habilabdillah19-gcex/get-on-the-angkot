using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Angkot3D.Editor
{
    /// <summary>
    /// Builds the prefabs, the URP settings and the scene Trayek03 from the imported models and
    /// route_map.json. An existing scene is kept unless the rebuild menu item is used.
    /// </summary>
    public static class ProjectBuilder
    {
        public const string GameScene = "Assets/Angkot3D/Scenes/Trayek03.unity";
        public const string Prefabs = "Assets/Angkot3D/Prefabs/";
        const string Models = "Assets/Angkot3D/Art/Models/", Textures = "Assets/Angkot3D/Art/Textures/", Generated = "Assets/Angkot3D/Generated/";
        public static readonly string[] People = { "Person_1", "Person_2", "Person_3", "Person_4", "Person_5", "Person_6", "Person_7", "Person_8" };

        /// <summary>Which models stand for which kind of traffic.</summary>
        public static readonly Dictionary<CarKind, string[]> Traffic = new Dictionary<CarKind, string[]>
        {
            { CarKind.Sedan, new[] { "Car_Taxi" } }, { CarKind.Mpv, new[] { "Car_Mpv" } }, { CarKind.Suv, new[] { "Car_Suv" } }, { CarKind.Truck, new[] { "Car_Truck" } },
            { CarKind.Angkot, new[] { "Car_Angkot", "Car_Angkot_02" } }, { CarKind.Motor, new[] { "Rider_A", "Rider_B", "Rider_C" } }
        };

        /// <summary>Hips of the driver who shouts from the right front window.</summary>
        static readonly Dictionary<string, Vector3> Windows = new Dictionary<string, Vector3>
        {
            { "Car_Taxi", new Vector3(0.64f, 0.70f, 0.05f) }, { "Car_Mpv", new Vector3(0.68f, 0.84f, 0.10f) }, { "Car_Suv", new Vector3(0.70f, 0.94f, 0.10f) },
            { "Car_Angkot", new Vector3(0.54f, 0.96f, 0.60f) }, { "Car_Angkot_02", new Vector3(0.54f, 0.96f, 0.60f) }, { "Car_Truck", new Vector3(0.80f, 1.32f, 1.75f) }
        };

        static readonly Dictionary<string, GameObject> made = new Dictionary<string, GameObject>();
        static MaterialLibrary library;

        [InitializeOnLoadMethod]
        static void OnFirstOpen()
        {
            if (Application.isBatchMode || File.Exists(GameScene)) return;
            EditorApplication.delayCall += () =>
            {
                if (File.Exists(GameScene) || EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EnsureScene();
                EditorSceneManager.OpenScene(GameScene);
            };
        }

        [MenuItem("Get On The Angkot/Open Game Scene")]
        static void Open()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EnsureScene();
            EditorSceneManager.OpenScene(GameScene);
        }

        [MenuItem("Get On The Angkot/Rebuild Scene and Prefabs (discards scene edits)")]
        static void RebuildFromMenu()
        {
            if (!EditorUtility.DisplayDialog("Get On The Angkot", "Rebuild the scene and prefabs from the models? Manual edits in them are lost.", "Rebuild", "Cancel")) return;
            Build();
        }

        /// <summary>CI entry point: -executeMethod Angkot3D.Editor.ProjectBuilder.EnsureScene</summary>
        public static void EnsureScene()
        {
            if (!File.Exists(GameScene)) Build();
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(GameScene, true) };
        }

        static void Build()
        {
            foreach (string folder in new[] { "Assets/Angkot3D/Scenes", Prefabs, Generated }) Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
            made.Clear();
            SetUpPipeline();
            library = new MaterialLibrary(Generated + "Materials/");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RouteMap map = GameData.Map();

            var world = new GameObject("World").transform;
            List<Transform> lamps;
            List<SignalView> signals;
            Chunks chunks;
            BuildStreet(world, map, out lamps, out signals, out chunks);
            PlayerAngkot player = PlacePlayer(map);
            AngkotView view = player.GetComponent<AngkotView>();
            CameraRig rig = BuildCamera(view);
            Atmosphere atmosphere = BuildAtmosphere(world, map, lamps, chunks);
            StreetChunks street = chunks.Finish();

            var traffic = new GameObject("Traffic").AddComponent<TrafficView>();
            traffic.models = Traffic.Select(t => new TrafficView.Model { kind = t.Key, prefabs = t.Value.Select(TrafficPrefab).ToArray() }).ToArray();
            var people = new GameObject("People").AddComponent<PeopleView>();
            people.angkot = view;
            people.looks = People.Select(PersonPrefab).ToArray();
            people.officer = PersonPrefab("Officer");
            people.driver = PersonPrefab("Driver_Foot");

            BuildGame(player, view, rig, traffic, people, atmosphere, signals, street);
            EditorSceneManager.SaveScene(scene, GameScene);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(GameScene, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("Scene built: " + GameScene);
        }

        // ------------------------------------------------------------ URP

        static void SetUpPipeline()
        {
            const string path = Generated + "AngkotURP.asset", rendererPath = Generated + "AngkotRenderer.asset";
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
            if (pipeline == null)
            {
                var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, rendererPath);
                ResourceReloader.ReloadAllNullIn(renderer, UniversalRenderPipelineAsset.packagePath);
                renderer.postProcessData = Load<PostProcessData>(UniversalRenderPipelineAsset.packagePath + "/Runtime/Data/PostProcessData.asset");
                renderer.renderingMode = RenderingMode.ForwardPlus;
                EditorUtility.SetDirty(renderer);
                pipeline = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(pipeline, path);
            }
            pipeline.supportsHDR = true;
            pipeline.msaaSampleCount = 4;
            pipeline.renderScale = 0.9f;
            pipeline.shadowDistance = 42f;
            pipeline.shadowCascadeCount = 2;
            pipeline.useSRPBatcher = true;
            var hidden = new SerializedObject(pipeline);
            Set(hidden, "m_MainLightShadowmapResolution", 2048);
            Set(hidden, "m_AdditionalLightsRenderingMode", (int)LightRenderingMode.PerPixel);
            Set(hidden, "m_SoftShadowsSupported", 1);
            hidden.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pipeline);
            AssetDatabase.SaveAssets();
            GraphicsSettings.defaultRenderPipeline = pipeline;
            int level = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = pipeline;
            }
            QualitySettings.SetQualityLevel(level, false);
        }

        static void Set(SerializedObject target, string property, int value)
        {
            SerializedProperty p = target.FindProperty(property);
            if (p == null) throw new InvalidOperationException("URP setting not found: " + property);
            if (p.propertyType == SerializedPropertyType.Boolean) p.boolValue = value != 0;
            else p.intValue = value;
        }

        // ------------------------------------------------------------ street

        static void BuildStreet(Transform world, RouteMap map, out List<Transform> lamps, out List<SignalView> signals, out Chunks chunks)
        {
            chunks = new Chunks(world);
            foreach (string model in new[] { "Route_Ground", "Route_Places", "Kapten_Muslihat" })
            {
                Transform part = Instantiate(ModelPrefab(model), world);
                foreach (MeshRenderer r in part.GetComponentsInChildren<MeshRenderer>())
                {
                    // seen flat on, or too far away for the shadow distance
                    bool flat = r.name.StartsWith("Road_", StringComparison.Ordinal) || r.name.StartsWith("Skyline_", StringComparison.Ordinal) || r.name == "Lots_Ground";
                    r.shadowCastingMode = flat ? ShadowCastingMode.Off : ShadowCastingMode.On;
                    chunks.Add(r.transform, r.bounds.min.z, r.bounds.max.z);
                }
            }
            lamps = new List<Transform>();
            signals = new List<SignalView>();
            foreach (GameData.Prop p in GameData.Props().props)
            {
                GameObject prefab = p.model == "TrafficSignal" ? SignalPrefab() : p.model == "StreetLamp" ? LampPrefab() : ModelPrefab(p.model);
                Transform t = Instantiate(prefab, world);
                float ground = OnPavement(map, p.x, p.z) ? 0.16f : 0f;
                t.SetPositionAndRotation(new Vector3(p.x, ground, p.z), Quaternion.Euler(0f, p.yaw, 0f));
                t.localScale = Vector3.Scale(t.localScale, new Vector3(p.scale * p.stretch, p.scale, p.scale * p.deep));
                if (p.model == "StreetLamp") lamps.Add(Part.Find(t, "LampHead"));
                chunks.Add(t, p.z, p.z);
                var signal = t.GetComponent<SignalView>();
                if (signal == null) continue;
                signal.id = p.signal;
                signal.cross = p.cross;
                signals.Add(signal);
            }
            // the walls the rules know are the walls physics uses
            var walls = new GameObject("Walls").transform;
            walls.SetParent(world, false);
            foreach (MapRect w in map.walls)
            {
                var box = new GameObject(w.id).AddComponent<BoxCollider>();
                box.transform.SetParent(walls, false);
                box.transform.position = new Vector3((w.minX + w.maxX) / 2f, 1.5f, (w.minZ + w.maxZ) / 2f);
                box.size = new Vector3(w.maxX - w.minX, 3f, w.maxZ - w.minZ);
                box.gameObject.AddComponent<ContactId>().id = w.id;
                box.gameObject.isStatic = true;
            }
        }

        /// <summary>Sorts the scenery into stretches of 100 m. Long pieces get a stretch of their own.</summary>
        sealed class Chunks
        {
            const float Step = 100f;
            readonly StreetChunks view;
            readonly SortedDictionary<int, StreetChunks.Chunk> stretches = new SortedDictionary<int, StreetChunks.Chunk>();
            readonly List<StreetChunks.Chunk> all = new List<StreetChunks.Chunk>();

            public Chunks(Transform world)
            {
                view = new GameObject("Street").AddComponent<StreetChunks>();
                view.transform.SetParent(world, false);
            }

            StreetChunks.Chunk Make(string name, float minZ, float maxZ)
            {
                var c = new StreetChunks.Chunk { root = new GameObject(name), minZ = minZ, maxZ = maxZ };
                c.root.transform.SetParent(view.transform, false);
                all.Add(c);
                return c;
            }

            public void Add(Transform part, float minZ, float maxZ)
            {
                StreetChunks.Chunk c;
                int k = Mathf.FloorToInt((minZ + maxZ) / 2f / Step);
                if (maxZ - minZ > 1.6f * Step) c = Make(part.name, minZ, maxZ);
                else if (!stretches.TryGetValue(k, out c)) stretches.Add(k, c = Make("Street " + k * Step, minZ, maxZ));
                c.minZ = Mathf.Min(c.minZ, minZ);
                c.maxZ = Mathf.Max(c.maxZ, maxZ);
                part.SetParent(c.root.transform, true);
            }

            public StreetChunks Finish()
            {
                view.chunks = all.ToArray();
                return view;
            }
        }

        static bool OnPavement(RouteMap map, float x, float z)
        {
            return map.sidewalks.Any(r => r.Contains(x, z)) || map.parks.Any(r => r.Contains(x, z));
        }

        // ------------------------------------------------------------ prefabs

        /// <summary>The imported model with the game's materials under an unturned, unscaled root.</summary>
        static GameObject Dress(string model)
        {
            var root = new GameObject(model);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(Models + model + ".fbx"));
            instance.name = "Model";
            instance.transform.SetParent(root.transform, false);
            library.Apply(instance);
            return root;
        }

        static GameObject Save(GameObject instance, string name)
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(instance, Prefabs + name + ".prefab");
            Object.DestroyImmediate(instance);
            made[name] = prefab;
            return prefab;
        }

        static GameObject ModelPrefab(string model)
        {
            GameObject prefab;
            return made.TryGetValue(model, out prefab) ? prefab : Save(Dress(model), model);
        }

        static GameObject LampPrefab()
        {
            GameObject prefab;
            if (made.TryGetValue("StreetLamp", out prefab)) return prefab;
            GameObject lamp = Dress("StreetLamp");
            Vector3 head = Part.Find(lamp.transform, "LampHead").position;
            Quad(lamp.transform, "Pool", "Lamp pool", new Vector3(head.x, 0.03f, head.z), new Vector2(11f, 13f), Quaternion.Euler(90f, 0f, 0f));
            return Save(lamp, "StreetLamp");
        }

        static GameObject SignalPrefab()
        {
            GameObject prefab;
            if (made.TryGetValue("TrafficSignal", out prefab)) return prefab;
            GameObject pole = Dress("TrafficSignal");
            var view = pole.AddComponent<SignalView>();
            view.red = Part.Find(pole.transform, "Signal_Red").GetComponent<Renderer>();
            view.yellow = Part.Find(pole.transform, "Signal_Yellow").GetComponent<Renderer>();
            view.green = Part.Find(pole.transform, "Signal_Green").GetComponent<Renderer>();
            return Save(pole, "TrafficSignal");
        }

        static Renderer Quad(Transform parent, string name, string material, Vector3 position, Vector2 size, Quaternion rotation)
        {
            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.name = name;
            quad.transform.SetParent(parent, false);
            quad.transform.SetPositionAndRotation(position, rotation);
            quad.transform.localScale = new Vector3(size.x, size.y, 1f);
            var renderer = quad.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = library[material];
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        static Bounds Bounds(GameObject g)
        {
            Renderer[] all = g.GetComponentsInChildren<Renderer>(true);
            Bounds b = all[0].bounds;
            foreach (Renderer r in all) b.Encapsulate(r.bounds);
            return b;
        }

        static TrafficBody TrafficPrefab(string model)
        {
            GameObject prefab;
            if (made.TryGetValue(model, out prefab)) return prefab.GetComponent<TrafficBody>();
            GameObject car = Dress(model);
            Bounds b = Bounds(car);
            car.AddComponent<Rigidbody>().isKinematic = true;
            car.AddComponent<ContactId>();
            var box = car.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.75f, b.center.z);
            box.size = new Vector3(Mathf.Min(1.85f, b.size.x * 0.94f), 1.3f, b.size.z);
            var body = car.AddComponent<TrafficBody>();
            Quad(car.transform, "Contact shadow", "Contact shadow", new Vector3(0f, 0.022f, b.center.z), new Vector2(b.size.x * 1.35f, b.size.z * 1.18f), Quaternion.Euler(90f, 0f, 0f));
            body.brakeGlow = Quad(car.transform, "Brake glow", "Brake glow", new Vector3(0f, 0.85f, b.min.z - 0.06f), new Vector2(b.size.x * 1.15f, 0.55f), Quaternion.identity);
            body.brakeGlow.enabled = false;
            body.headGlow = new[] { Quad(car.transform, "Head light on road", "Lamp pool", new Vector3(0f, 0.026f, b.max.z + 3.4f), new Vector2(4.4f, 8f), Quaternion.Euler(90f, 0f, 0f)) };
            Vector3 window;
            if (Windows.TryGetValue(model, out window))
            {
                Transform driver = Instantiate(ModelPrefab("Scolder"), car.transform);
                driver.localPosition = window;
                driver.localRotation = Quaternion.AngleAxis(-24f, Vector3.forward) * driver.localRotation;     // leans out
                body.scolder = driver.GetComponentInChildren<SkinnedMeshRenderer>();
                body.scolder.localBounds = new Bounds(body.scolder.localBounds.center, body.scolder.localBounds.size * 1.6f);
                body.scolder.enabled = false;
            }
            return Save(car, model).GetComponent<TrafficBody>();
        }

        static PersonView PersonPrefab(string model)
        {
            GameObject prefab;
            if (made.TryGetValue(model, out prefab)) return prefab.GetComponent<PersonView>();
            GameObject person = Dress(model);
            person.AddComponent<ContactId>();
            var capsule = person.AddComponent<CapsuleCollider>();
            capsule.radius = Pedestrians.Radius;
            capsule.height = 1.7f;
            capsule.center = new Vector3(0f, 0.86f, 0f);
            person.AddComponent<Rigidbody>().isKinematic = true;
            var view = person.AddComponent<PersonView>();
            view.solid = capsule;
            SkinnedMeshRenderer[] skins = person.GetComponentsInChildren<SkinnedMeshRenderer>();
            view.skin = skins.OrderByDescending(s => s.sharedMesh.vertexCount).First();
            view.badges = skins.Where(s => s != view.skin).ToArray();
            // poses reach further than the resting mesh
            view.skin.localBounds = new Bounds(view.skin.localBounds.center, view.skin.localBounds.size * 1.6f);
            Quad(person.transform, "Contact shadow", "Contact shadow", new Vector3(0f, 0.015f, 0f), new Vector2(0.75f, 0.75f), Quaternion.Euler(90f, 0f, 0f));
            return Save(person, model).GetComponent<PersonView>();
        }

        static PlayerAngkot PlacePlayer(RouteMap map)
        {
            GameObject car = Dress("Angkot");
            car.name = "PlayerAngkot";
            Transform model = car.transform;
            var body = car.AddComponent<Rigidbody>();
            body.useGravity = false;
            body.mass = 1300f;
            var box = car.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.95f, 0f);
            box.size = new Vector3(VehicleModel.Width, 1.5f, VehicleModel.Length);
            box.sharedMaterial = Slippery();
            var player = car.AddComponent<PlayerAngkot>();

            var view = car.AddComponent<AngkotView>();
            view.model = model;
            Transform driver = Instantiate(ModelPrefab("Driver"), car.transform);
            driver.SetPositionAndRotation(Part.Find(model, "DriverSeat").position, Quaternion.identity);
            view.driver = driver;
            view.mirrors = new[] { "ANGKOT_Mirror_Inside", "ANGKOT_Mirror_L", "ANGKOT_Mirror_R" }.Select(n => Part.Find(model, n).GetComponent<Renderer>()).ToArray();
            view.headLeft = Lamp(car.transform, "Head light left", LightType.Spot, new Vector3(-0.6f, 0.74f, 2.15f), Quaternion.Euler(6f, 0f, 0f), new Color(1f, 0.9f, 0.74f), 26f, 58f);
            view.headRight = Lamp(car.transform, "Head light right", LightType.Spot, new Vector3(0.6f, 0.74f, 2.15f), Quaternion.Euler(6f, 0f, 0f), new Color(1f, 0.9f, 0.74f), 26f, 58f);
            view.cabin = Lamp(car.transform, "Cabin light", LightType.Point, new Vector3(0f, 1.62f, -0.55f), Quaternion.identity, new Color(1f, 0.84f, 0.62f), 2.6f, 0f);
            Quad(car.transform, "Contact shadow", "Contact shadow", new Vector3(0f, 0.022f, 0f), new Vector2(2.4f, 5f), Quaternion.Euler(90f, 0f, 0f));
            Save(car, "PlayerAngkot");
            Transform placed = Instantiate(made["PlayerAngkot"], null);
            placed.position = new Vector3(map.startX, 0f, map.startZ);
            return placed.GetComponent<PlayerAngkot>();
        }

        static PhysicsMaterial Slippery()
        {
            const string path = Generated + "Body.physicMaterial";
            var material = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
            if (material != null) return material;
            material = new PhysicsMaterial("Body") { dynamicFriction = 0.15f, staticFriction = 0.15f, bounciness = 0f, frictionCombine = PhysicsMaterialCombine.Minimum, bounceCombine = PhysicsMaterialCombine.Minimum };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static UnityEngine.Light Lamp(Transform parent, string name, LightType type, Vector3 position, Quaternion rotation, Color color, float range, float angle)
        {
            var light = new GameObject(name).AddComponent<UnityEngine.Light>();
            light.transform.SetParent(parent, false);
            light.transform.localPosition = position;
            light.transform.localRotation = rotation;
            light.type = type;
            light.color = color;
            light.range = range;
            if (type == LightType.Spot)
            {
                light.spotAngle = angle;
                light.innerSpotAngle = angle * 0.45f;
            }
            light.shadows = LightShadows.None;
            return light;
        }

        static Transform Instantiate(GameObject prefab, Transform parent)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.transform.SetParent(parent, false);
            return instance.transform;
        }

        static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null) throw new InvalidOperationException("Asset not imported: " + path);
            return asset;
        }

        // ------------------------------------------------------------ camera, light, game

        static CameraRig BuildCamera(AngkotView view)
        {
            var camera = new GameObject("Camera") { tag = "MainCamera" }.AddComponent<Camera>();
            camera.farClipPlane = 320f;
            camera.allowHDR = true;
            camera.gameObject.AddComponent<AudioListener>();
            UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.None;
            var rig = camera.gameObject.AddComponent<CameraRig>();
            rig.angkot = view;

            var rear = new GameObject("Mirror camera").AddComponent<Camera>();
            rear.transform.SetParent(view.transform, false);
            rear.transform.localPosition = new Vector3(0.15f, 1.45f, -2.2f);
            rear.transform.localRotation = Quaternion.Euler(3f, 180f, 0f);
            rear.fieldOfView = 26f;
            rear.farClipPlane = 90f;
            rear.depth = -10f;
            rear.enabled = false;
            rear.GetUniversalAdditionalCameraData().renderShadows = false;
            var mirrors = rig.gameObject.AddComponent<MirrorView>();
            mirrors.rear = rear;
            mirrors.rig = rig;
            mirrors.angkot = view;
            return rig;
        }

        static Atmosphere BuildAtmosphere(Transform world, RouteMap map, List<Transform> lamps, Chunks chunks)
        {
            var a = new GameObject("Atmosphere").AddComponent<Atmosphere>();
            Transform root = a.transform;
            root.SetParent(world, false);
            var sun = new GameObject("Sun").AddComponent<UnityEngine.Light>();
            sun.transform.SetParent(root, false);
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.75f;
            // in line with the glow of the dusk sky, ahead and to the left
            sun.transform.rotation = Quaternion.LookRotation(new Vector3(0.64f, -0.30f, -0.73f));
            a.sun = sun;
            RenderSettings.sun = sun;

            const string skyPath = Generated + "Sky.mat";
            var sky = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
            if (sky == null)
            {
                sky = new Material(Shader.Find("Angkot3D/Dusk Night Sky"));
                AssetDatabase.CreateAsset(sky, skyPath);
            }
            sky.SetTexture("_Dusk", Load<Texture2D>(Textures + "SkyDusk.hdr"));
            sky.SetTexture("_Night", Load<Texture2D>(Textures + "SkyNight.hdr"));
            sky.SetFloat("_Exposure", 1.25f);
            a.sky = sky;
            RenderSettings.skybox = sky;
            a.duskReflection = Load<Cubemap>(Textures + "SkyDuskReflection.hdr");
            a.nightReflection = Load<Cubemap>(Textures + "SkyNightReflection.hdr");
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = a.duskReflection;

            a.glows = library.Glows.ToArray();
            a.wetGround = library.WetGround.ToArray();
            a.lampHeads = lamps.ToArray();
            a.lampLights = Enumerable.Range(0, 4).Select(i => Lamp(root, "Street light " + i, LightType.Spot, new Vector3(0f, 7f, i * 5f), Quaternion.Euler(90f, 0f, 0f), new Color(1f, 0.72f, 0.42f), 14f, 128f)).ToArray();
            var shops = new List<UnityEngine.Light>();
            foreach (StopZone s in map.stops)
            {
                bool fuel = s.Kind == StopKind.Fuel;
                if (s.Kind == StopKind.Restricted) continue;
                shops.Add(Lamp(root, "Light " + s.id, LightType.Point, new Vector3(fuel ? s.x : s.waitX, fuel ? 4.6f : 2.6f, s.z), Quaternion.identity, fuel ? new Color(0.88f, 0.95f, 1f) : new Color(1f, 0.82f, 0.58f), fuel ? 12f : 7f, 0f));
            }
            foreach (GameData.Flood f in GameData.Props().floods)
                shops.Add(Lamp(root, "Light yard", LightType.Point, new Vector3(f.x, f.y, f.z), Quaternion.identity, f.cool ? new Color(0.88f, 0.95f, 1f) : new Color(1f, 0.84f, 0.6f), 13f, 0f));
            a.shopLights = shops.ToArray();
            // a light belongs to its stretch of street and is off with it
            foreach (UnityEngine.Light l in shops) chunks.Add(l.transform, l.transform.position.z, l.transform.position.z);

            a.volume = new GameObject("Picture").AddComponent<Volume>();
            a.volume.transform.SetParent(root, false);
            a.volume.isGlobal = true;
            a.volume.sharedProfile = Profile();
            a.rain = Rain(root);
            return a;
        }

        static VolumeProfile Profile()
        {
            const string path = Generated + "Picture.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile != null) return profile;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            var tone = profile.Add<Tonemapping>();
            tone.mode.Override(TonemappingMode.ACES);
            var bloom = profile.Add<Bloom>();
            bloom.threshold.Override(1.0f);
            bloom.intensity.Override(0.55f);
            bloom.scatter.Override(0.62f);
            var grade = profile.Add<ColorAdjustments>();
            grade.postExposure.Override(0.1f);
            grade.contrast.Override(6f);
            grade.saturation.Override(6f);
            var vignette = profile.Add<Vignette>();
            vignette.intensity.Override(0.20f);
            vignette.smoothness.Override(0.55f);
            foreach (VolumeComponent c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
            EditorUtility.SetDirty(profile);
            return profile;
        }

        static ParticleSystem Rain(Transform parent)
        {
            var rain = new GameObject("Rain").AddComponent<ParticleSystem>();
            rain.transform.SetParent(parent, false);
            ParticleSystem.MainModule main = rain.main;
            main.playOnAwake = false;
            main.loop = true;
            main.startLifetime = 0.85f;
            main.startSpeed = 0f;
            main.startSize = 0.012f;
            main.maxParticles = 1400;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            ParticleSystem.EmissionModule emission = rain.emission;
            emission.rateOverTime = 1500f;
            ParticleSystem.ShapeModule shape = rain.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(18f, 0.1f, 26f);
            ParticleSystem.VelocityOverLifetimeModule fall = rain.velocityOverLifetime;
            fall.enabled = true;
            fall.space = ParticleSystemSimulationSpace.World;
            fall.x = 0.8f;
            fall.y = -11f;
            fall.z = 0f;
            var renderer = rain.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.045f;
            renderer.lengthScale = 1f;
            renderer.sharedMaterial = library["Rain"];
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return rain;
        }

        static void BuildGame(PlayerAngkot player, AngkotView view, CameraRig rig, TrafficView traffic, PeopleView people, Atmosphere atmosphere, List<SignalView> signals, StreetChunks street)
        {
            var canvas = new GameObject("Interface").AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.gameObject.AddComponent<GraphicRaycaster>();
            var safe = new GameObject("Safe area", typeof(RectTransform)).GetComponent<RectTransform>();
            safe.SetParent(canvas.transform, false);
            var events = new GameObject("Events");
            events.AddComponent<EventSystem>();
            events.AddComponent<StandaloneInputModule>();

            var game = new GameObject("Game");
            var c = game.AddComponent<ShiftController>();
            c.player = player;
            c.angkot = view;
            c.cameraRig = rig;
            c.traffic = traffic;
            c.people = people;
            c.atmosphere = atmosphere;
            c.signals = signals.ToArray();
            c.street = street;
            c.hud = game.AddComponent<Hud>();
            c.pages = game.AddComponent<Pages>();
            c.canvas = canvas;
            c.safeArea = safe;
        }
    }
}
