using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Angkot3D.Tests
{
    /// <summary>
    /// Plays the real scene with real physics. The pictures in Screenshots/ are taken from the running game.
    /// </summary>
    [PrebuildSetup("Angkot3D.Editor.TestScenes, Angkot3D.Editor")]
    public sealed class GameFlowTests
    {
        const uint Seed = 7;
        /// <summary>A stretch of Jalan Pajajaran without stop, crossing or side street.</summary>
        const float Clear = 230f;
        ShiftController game;
        string folder;

        [SetUp]
        public void UseTemporarySave()
        {
            folder = Path.Combine(Application.temporaryCachePath, "angkot-test");
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            Directory.CreateDirectory(folder);
            ShiftController.SaveFolder = folder;
            ShiftController.TestScreen = new Vector2Int(1080, 1920);
        }

        [TearDown]
        public void Restore()
        {
            ShiftController.SaveFolder = null;
            ShiftController.TestScreen = null;
            Time.timeScale = 1f;
        }

        IEnumerator Load()
        {
            yield return SceneManager.LoadSceneAsync("Trayek03", LoadSceneMode.Single);
            yield return null;
            game = Object.FindFirstObjectByType<ShiftController>();
            Assert.IsNotNull(game);
        }

        /// <summary>A quiet street, so that only the tested thing happens.</summary>
        Shift Quiet()
        {
            Shift s = ShiftController.Fresh(Seed);
            s.Traffic.Spawning = s.People.Spawning = s.Passengers.Spawning = false;
            return s;
        }

        void Play(Shift s, Func<Shift, DriverInput> driver)
        {
            game.Autopilot = driver;
            game.Use(s);
            game.Play();
        }

        static IEnumerator Until(Func<bool> condition, float seconds, string what)
        {
            float end = Time.time + seconds;
            while (!condition())
            {
                if (Time.time > end) Assert.Fail("Timed out waiting for " + what);
                yield return null;
            }
        }

        static void Fast()
        {
            Time.timeScale = 8f;
            Time.maximumDeltaTime = 0.4f;
        }

        /// <summary>Renders world and display into one portrait picture.</summary>
        IEnumerator Shoot(string name)
        {
            Vector2Int size = ShiftController.TestScreen.Value;
            Camera camera = Camera.main;
            var target = new RenderTexture(size.x, size.y, 24);
            camera.targetTexture = target;
            game.canvas.renderMode = RenderMode.ScreenSpaceCamera;
            game.canvas.worldCamera = camera;
            game.canvas.planeDistance = 0.1f;
            yield return null;
            yield return null;
            yield return new WaitForEndOfFrame();
            RenderTexture.active = target;
            var image = new Texture2D(size.x, size.y, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, size.x, size.y), 0, 0);
            RenderTexture.active = null;
            Directory.CreateDirectory("Screenshots");
            File.WriteAllBytes("Screenshots/" + name + ".png", image.EncodeToPNG());
            camera.targetTexture = null;
            game.canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            Object.Destroy(target);
            Object.Destroy(image);
        }

        [UnityTest, Timeout(1500000)]
        public IEnumerator T17_WholeTripWithRealPhysics()
        {
            yield return Load();
            Shift s = ShiftController.Fresh(Seed);
            var bot = new BotDriver(s) { WantsFuel = true };
            Play(s, x => bot.Decide());
            Fast();
            yield return Until(() => s.Phase == ShiftPhase.RitDone || s.Phase == ShiftPhase.Towed || s.Phase == ShiftPhase.Incident || s.Car.Z > 330f, 600f, "the first metres");
            Time.timeScale = 1f;
            yield return Shoot("driving-pov");
            game.cameraRig.Use(CameraView.Rear);
            yield return new WaitForSeconds(0.6f);
            yield return Shoot("driving-rear");
            Fast();
            yield return Until(() => s.Phase == ShiftPhase.RitDone || s.Phase == ShiftPhase.Towed || s.Phase == ShiftPhase.Incident, 5400f, "the end of the trip");
            Assert.AreEqual(ShiftPhase.RitDone, s.Phase);
            Assert.AreEqual(s.PassengersServed * s.Rules.fareRp, s.Ledger.Revenue);
            Assert.AreEqual(30000, s.Ledger.Total(EntryType.Fuel));
            yield return Shoot("trip-summary");
        }

        [UnityTest]
        public IEnumerator T02_DriverViewIsTheDefaultAndRearViewFollows()
        {
            PlayerPrefs.DeleteKey("angkot.rearCamera");
            yield return Load();
            Shift quiet = Quiet();
            float start = quiet.Car.Z;
            Play(quiet, s => new DriverInput(0f, 0.6f, 0f));
            yield return new WaitForSeconds(1.5f);
            Transform car = game.player.transform, eye = game.cameraRig.transform;
            Assert.Less(Vector3.Distance(eye.position, game.angkot.Eye), 0.05f);
            Assert.Greater(Vector3.Dot(eye.forward, car.forward), 0.95f);
            game.cameraRig.Toggle();
            yield return new WaitForSeconds(1f);
            float behind = Vector3.Dot(eye.position - car.position, car.forward);
            Assert.That(behind, Is.InRange(-9f, -5f));
            Assert.Greater(game.Shift.Car.Z, start + 1f, "the angkot must have moved");
            Assert.AreEqual(game.Shift.Car.Z, game.player.GetComponent<Rigidbody>().position.z, 0.3f, "rules and physics must agree");
        }

        [UnityTest]
        public IEnumerator T08_HittingACarDentsTheAngkotOnce()
        {
            yield return Load();
            Shift s = Quiet();
            s.Car.Place(-4.15f, Clear, 0f);
            Play(s, x => new DriverInput(0f, 0.8f, 0f));
            s.Traffic.Add("north_left", CarKind.Sedan, s.Traffic.Along("north_left", -4.15f, Clear + 20f), 0f).HeldFor = 60f;
            yield return Until(() => s.Damage.Collisions > 0, 15f, "the contact");
            yield return new WaitForSeconds(1f);
            Assert.AreEqual(1, s.Damage.Collisions);
            Assert.AreEqual(ImpactZone.Front, s.LastImpact);
            Assert.AreEqual(ShiftPhase.MustInspect, s.Phase);
            bool dented = game.angkot.GetComponentsInChildren<SkinnedMeshRenderer>().Any(r => Enumerable.Range(0, r.sharedMesh.blendShapeCount).Any(i => r.sharedMesh.GetBlendShapeName(i).EndsWith("Collision damage Front", StringComparison.Ordinal) && r.GetBlendShapeWeight(i) > 1f));
            Assert.IsTrue(dented, "the dent must be visible");
            Assert.IsTrue(Part.Find(game.angkot.transform, "DamageFront_Scratch").GetComponent<Renderer>().enabled);
            yield return Shoot("after-collision");
        }

        [UnityTest]
        public IEnumerator T03_TenPassengersAreVisibleAndTheEleventhStaysOutside()
        {
            yield return Load();
            Shift s = Quiet();
            s.Passengers.Restore(new Passenger[0], 1);
            s.Passengers.StartOnBoard(9);
            foreach (Passenger p in s.Passengers.All) p.destinationStopId = "END";
            StopZone a = s.Map.Stop("TUGU_KUJANG");
            s.Car.Place(a.x, a.z, 0f);
            s.Passengers.AddWaiting("TUGU_KUJANG", "BALAI_KOTA");
            s.Passengers.AddWaiting("TUGU_KUJANG", "BALAI_KOTA");
            Play(s, x => new DriverInput(0f, 0f, 1f));
            yield return new WaitForSeconds(0.3f);
            Assert.IsTrue(s.ToggleDoor());
            Time.timeScale = 3f;
            yield return Until(() => s.Passengers.OnBoard == 10, 30f, "the tenth passenger");
            yield return new WaitForSeconds(4f);
            Assert.AreEqual(10, s.Passengers.OnBoard);
            Bounds car = game.player.GetComponent<BoxCollider>().bounds;
            car.Expand(new Vector3(0.4f, 1f, 0.4f));
            Assert.AreEqual(10, game.people.GetComponentsInChildren<PersonView>().Count(p => car.Contains(p.transform.position + Vector3.up * 0.2f)));
            Assert.AreEqual(1, s.Passengers.WaitingAt("TUGU_KUJANG"));
        }

        [UnityTest]
        public IEnumerator T07_IndicatorBlinksOutsideAndInside()
        {
            yield return Load();
            Shift s = Quiet();
            Play(s, x => new DriverInput(0f, 0f, 1f));
            var outside = Part.Find(game.angkot.transform, "Lamp_Signal_Right").GetComponent<Renderer>();
            var inside = Part.Find(game.angkot.transform, "Tell_Signal_Right").GetComponent<Renderer>();
            s.PressSignal(TurnSignal.Right);
            int changes = 0;
            bool last = outside.enabled;
            for (float end = Time.time + 3f; Time.time < end;)
            {
                yield return new WaitForEndOfFrame();
                Assert.AreEqual(outside.enabled, inside.enabled);
                if (outside.enabled != last) changes++;
                last = outside.enabled;
            }
            Assert.GreaterOrEqual(changes, 4);
            Assert.IsFalse(Part.Find(game.angkot.transform, "Lamp_Signal_Left").GetComponent<Renderer>().enabled);
        }

        [UnityTest]
        public IEnumerator T15_SaveIsLoadedByTheNextStart()
        {
            yield return Load();
            Shift s = Quiet();
            Play(s, x => new DriverInput(0f, 0.7f, 0f));
            yield return new WaitForSeconds(3f);
            float z = s.Car.Z;
            game.Save();
            yield return Load();
            Assert.AreEqual(z, game.Shift.Car.Z, 0.6f);
            Assert.AreEqual(s.Ledger.Cash, game.Shift.Ledger.Cash);
            Assert.AreEqual(s.Passengers.OnBoard, game.Shift.Passengers.OnBoard);
        }

        [UnityTest]
        public IEnumerator T16_DisplayOnSmallAndLargeScreens()
        {
            foreach (var size in new[] { new Vector2Int(360, 640), new Vector2Int(1080, 1920), new Vector2Int(1920, 1080) })
            {
                ShiftController.TestScreen = size;
                yield return Load();
                yield return Shoot("start-" + size.x);
                Play(Quiet(), x => new DriverInput(0f, 0.5f, 0f));
                yield return new WaitForSeconds(1f);
                yield return Shoot("display-" + size.x);
                Assert.IsTrue(game.Running);
            }
        }
    }
}
