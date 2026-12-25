using System;
using System.Linq;
using Angkot3D.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace Angkot3D.Tests
{
    /// <summary>Checks the imported models, the prefabs and the generated scene.</summary>
    public sealed class SceneTests
    {
        [OneTimeSetUp]
        public void OpenScene()
        {
            ProjectBuilder.EnsureScene();
            EditorSceneManager.OpenScene(ProjectBuilder.GameScene);
        }

        static GameObject Prefab(string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ProjectBuilder.Prefabs + name + ".prefab");
            Assert.IsNotNull(prefab, name);
            return prefab;
        }

        [Test]
        public void T01_SceneHasNoMissingScriptsMeshesOrMaterials()
        {
            foreach (GameObject root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            {
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                    Assert.That(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject), Is.Zero, t.name);
                foreach (MeshFilter m in root.GetComponentsInChildren<MeshFilter>(true)) Assert.IsNotNull(m.sharedMesh, m.name);
                foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (r is ParticleSystemRenderer) continue;
                    foreach (Material m in r.sharedMaterials)
                    {
                        Assert.IsNotNull(m, r.name);
                        Assert.That(m.shader.name, Does.StartWith("Universal Render Pipeline/"), r.name + " uses " + m.name);
                    }
                }
            }
        }

        [Test]
        public void T01_ControllerIsWired()
        {
            var game = Object.FindFirstObjectByType<ShiftController>();
            Assert.IsNotNull(game);
            foreach (Object part in new Object[] { game.player, game.angkot, game.cameraRig, game.traffic, game.people, game.atmosphere, game.street, game.hud, game.pages, game.canvas, game.safeArea })
                Assert.IsTrue(part != null);
            Assert.That(game.signals.Select(s => s.id).Distinct(), Is.EquivalentTo(GameData.Map().signals.Select(s => s.id)));
            foreach (CarKind kind in Enum.GetValues(typeof(CarKind))) Assert.That(game.traffic.models.Count(m => m.kind == kind && m.prefabs.Length > 0), Is.EqualTo(1), kind.ToString());
            Assert.IsInstanceOf<UniversalRenderPipelineAsset>(GraphicsSettings.defaultRenderPipeline);
        }

        /// <summary>Wherever the angkot is, it stands on a road that is switched on, with houses or trees beside it.</summary>
        [Test]
        public void T01_EveryStretchOfTheRouteHasItsStreet()
        {
            var street = Object.FindFirstObjectByType<StreetChunks>();
            RouteMap map = GameData.Map();
            for (float z = map.startZ; z <= map.endZ; z += 50f)
            {
                StreetChunks.Chunk[] near = street.chunks.Where(c => c.minZ <= z && c.maxZ >= z).ToArray();
                Assert.That(near.SelectMany(c => c.root.GetComponentsInChildren<MeshRenderer>(true)).Any(r => r.name.StartsWith("Road_", StringComparison.Ordinal)), "road at " + z);
                Assert.That(near.Sum(c => c.root.transform.childCount), Is.GreaterThan(5), "scenery at " + z);
            }
        }

        [Test]
        public void T01_AngkotIsLifeSizedAndLooksAlongZ()
        {
            GameObject angkot = Prefab("PlayerAngkot");
            Transform model = angkot.transform;
            Vector3 front = Part.Find(model, "ANGKOT_Wheel_FL").position, rear = Part.Find(model, "ANGKOT_Wheel_RL").position, right = Part.Find(model, "ANGKOT_Wheel_FR").position;
            Assert.That(front.z - rear.z, Is.InRange(1.9f, 2.8f), "wheelbase in metres");
            Assert.That(right.x - front.x, Is.InRange(1.1f, 1.7f), "track, right side at +X");
            Assert.That(front.y, Is.EqualTo(VehicleModel.WheelRadius).Within(0.05f), "wheels stand on the road");
            Assert.That(Part.Find(model, "EyePoint").position.x, Is.GreaterThan(0.1f), "right hand drive");
            Assert.That(Part.Find(model, "DoorStep").position.x, Is.LessThan(-0.4f), "door on the kerb side");
        }

        [Test]
        public void T03_TenDifferentSeatsAreInsideTheAngkot()
        {
            Transform model = Prefab("PlayerAngkot").transform;
            Vector3[] seats = Enumerable.Range(1, 10).Select(i => Part.Find(model, "PassengerSeat_" + i.ToString("00")).position).ToArray();
            foreach (Vector3 s in seats) Assert.That(Mathf.Abs(s.x) < VehicleModel.Width / 2f && Mathf.Abs(s.z) < VehicleModel.Length / 2f && s.y > 0.3f && s.y < 1.3f, s.ToString());
            for (int i = 0; i < seats.Length; i++)
                for (int k = 0; k < i; k++) Assert.That(Vector3.Distance(seats[i], seats[k]), Is.GreaterThan(0.25f));
        }

        [Test]
        public void T08_EveryImpactZoneHasADent()
        {
            SkinnedMeshRenderer[] skins = Prefab("PlayerAngkot").GetComponentsInChildren<SkinnedMeshRenderer>(true);
            string[] shapes = skins.SelectMany(s => Enumerable.Range(0, s.sharedMesh.blendShapeCount).Select(i => s.sharedMesh.GetBlendShapeName(i))).ToArray();
            foreach (string zone in Enum.GetNames(typeof(ImpactZone))) Assert.That(shapes.Any(s => s.EndsWith("Collision damage " + zone, StringComparison.Ordinal)), zone);
        }

        [Test]
        public void PeopleHaveAllPosesAndHumanSize()
        {
            foreach (string name in ProjectBuilder.People)
            {
                var person = Prefab(name).GetComponent<PersonView>();
                foreach (string pose in new[] { "WalkA", "WalkB", "WalkC", "WalkD", "Sit", "Hail" }) Assert.DoesNotThrow(() => Part.Shape(person.skin, pose), name);
                Assert.That(person.skin.bounds.size.y, Is.InRange(1.4f, 3.2f), name);
            }
        }

        [Test]
        public void T05_SceneWallsAndSignalsMatchTheRouteMap()
        {
            RouteMap map = GameData.Map();
            ContactId[] walls = GameObject.Find("Walls").GetComponentsInChildren<ContactId>();
            Assert.That(walls.Select(w => w.id), Is.EquivalentTo(map.walls.Select(w => w.id)));
            foreach (MapRect w in map.walls)
            {
                Bounds b = walls.First(x => x.id == w.id).GetComponent<BoxCollider>().bounds;
                Assert.That(b.min.x, Is.EqualTo(w.minX).Within(0.01f));
                Assert.That(b.max.z, Is.EqualTo(w.maxZ).Within(0.01f));
            }
            Assert.That(Object.FindObjectsByType<SignalView>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length, Is.EqualTo(GameData.Props().props.Count(p => p.model == "TrafficSignal")));
        }
    }
}
