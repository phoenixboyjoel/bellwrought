// Bellwrought.Tests.EditMode.Hub — assertions about the generated Scenes/Hub.unity as a file: the eight §14.2 stations
// are really in it, the Practice Effigy and the player are prefab INSTANCES of the shipped prefabs (not copies), every
// renderer is on a material authored under Assets/ (no URP default Lit.mat reaches the cloister, D-016 / §28.2), and
// every station's reach point is exactly where CloisterLayout puts it — the generator is the single source of layout.
// The scene is opened additively and closed again, so the test never disturbs whatever scene the runner had open.
using System.Collections.Generic;
using System.IO;
using Bellwrought.Core;
using Bellwrought.Hub;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Bellwrought.Tests.EditMode.Hub
{
    [TestFixture]
    [Category("F2")]
    [Category("Hub")]
    public sealed class HubSceneAssetTests
    {
        private const string EffigyPrefabPath = "Assets/Bellwrought/Prefabs/Bosses/PracticeEffigy.prefab";
        private const string PlayerPrefabPath = "Assets/Bellwrought/Prefabs/Player/TheUnfinished.prefab";

        private Scene _scene;
        private bool _opened;

        [SetUp]
        public void SetUp()
        {
            string full = Path.Combine(Path.GetDirectoryName(Application.dataPath), ScenePaths.Hub.Replace('/', Path.DirectorySeparatorChar));
            Assert.IsTrue(File.Exists(full), ScenePaths.Hub + " has not been generated; run Tools\\regenerate_unity_content.ps1 -Only HubScene");
            _scene = EditorSceneManager.OpenScene(ScenePaths.Hub, OpenSceneMode.Additive);
            _opened = _scene.IsValid();
            Assert.IsTrue(_opened, "could not open " + ScenePaths.Hub);
        }

        [TearDown]
        public void TearDown()
        {
            if (_opened && _scene.IsValid()) EditorSceneManager.CloseScene(_scene, true);
            _opened = false;
        }

        private List<T> All<T>() where T : Component
        {
            List<T> found = new List<T>();
            GameObject[] roots = _scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++) found.AddRange(roots[i].GetComponentsInChildren<T>(true));
            return found;
        }

        [Test]
        public void TheCloisterHasExactlyOneCompositionRoot()
        {
            Assert.AreEqual(1, All<HubSceneRoot>().Count, "one HubSceneRoot binds the scene to the Bootstrap driver");
            Assert.AreEqual(1, All<HubProgressionService>().Count, "one owner of which wardens are down");
            Assert.AreEqual(1, All<HubInteractor>().Count, "one interactor arbitrates the prompts");
        }

        [Test]
        public void AllEightStationsAreInTheScene()
        {
            List<HubStation> stations = All<HubStation>();
            Dictionary<StationKind, int> counts = new Dictionary<StationKind, int>();
            for (int i = 0; i < stations.Count; i++)
            {
                StationKind k = stations[i].Kind;
                counts[k] = counts.ContainsKey(k) ? counts[k] + 1 : 1;
            }
            foreach (StationKind kind in System.Enum.GetValues(typeof(StationKind)))
                Assert.IsTrue(counts.ContainsKey(kind), "§14.2 requires a " + kind + " in the cloister; the scene has none");
            Assert.AreEqual(1, counts[StationKind.SilentBell]);
            Assert.AreEqual(3, counts[StationKind.Reliquaries], "the Three Reliquaries");
            Assert.AreEqual(WardenTable.Count, counts[StationKind.WardenDoor], "six Warden Doors");
            Assert.AreEqual(1, counts[StationKind.EchoLedger]);
            Assert.AreEqual(1, counts[StationKind.VowTable]);
            Assert.AreEqual(1, counts[StationKind.SettingsAlcove]);
            Assert.AreEqual(1, counts[StationKind.ReturnPlinth]);
            Assert.AreEqual(2, counts[StationKind.PracticeEffigy], "the effigy itself and the rehearsal arch beside it");
        }

        [Test]
        public void EveryWardenHasExactlyOneDoor()
        {
            List<WardenDoor> doors = All<WardenDoor>();
            HashSet<WardenId> seen = new HashSet<WardenId>();
            for (int i = 0; i < doors.Count; i++)
                Assert.IsTrue(seen.Add(doors[i].Warden), "two doors for " + doors[i].Warden);
            for (int i = 0; i < WardenTable.Count; i++)
                Assert.IsTrue(seen.Contains(WardenTable.At(i).Id), WardenTable.At(i).SceneId + " has no door in the cloister");
        }

        [Test]
        public void EveryStationStandsWhereCloisterLayoutSaysItDoes()
        {
            StationPlacement[] placements = CloisterLayout.BuildAll();
            List<HubStation> stations = All<HubStation>();
            Assert.AreEqual(placements.Length, stations.Count, "the generator places exactly the layout's stations");
            for (int i = 0; i < stations.Count; i++)
            {
                bool matched = false;
                for (int j = 0; j < placements.Length && !matched; j++)
                {
                    if (placements[j].Kind != stations[i].Kind) continue;
                    if (Vector3.Distance(placements[j].Reach, stations[i].ReachPoint) > 0.01f) continue;
                    Assert.AreEqual(placements[j].Radius, stations[i].InteractRadius, 0.001f,
                        stations[i].name + " prompt radius differs from CloisterLayout");
                    matched = true;
                }
                Assert.IsTrue(matched, stations[i].name + " (" + stations[i].Kind + ") sits at " + stations[i].ReachPoint
                    + ", which is not a CloisterLayout placement; the generator and the layout have diverged");
            }
        }

        [Test]
        public void EveryStationCarriesAnInscription()
        {
            List<HubStation> stations = All<HubStation>();
            for (int i = 0; i < stations.Count; i++)
            {
                StationPlaque plaque = stations[i].GetComponentInChildren<StationPlaque>(true);
                Assert.IsNotNull(plaque, stations[i].name + " has no StationPlaque; the player could not read what it is");
                Assert.AreSame(stations[i], plaque.Station, stations[i].name + "'s plaque points at another station");
                Assert.AreEqual(3, plaque.GetComponentsInChildren<TMPro.TextMeshPro>(true).Length,
                    stations[i].name + " inscription needs a title, a status line and a prompt line");
            }
        }

        [Test]
        public void NoRendererUsesAPackageOrBuiltInMaterial()
        {
            // D-016 / §28.2: no URP default Lit.mat may reach the scene. TMP text renderers carry the font's own
            // material, which is an authored asset under Assets/ too, so the same rule covers them.
            List<Renderer> renderers = All<Renderer>();
            Assert.Greater(renderers.Count, 40, "the cloister is built, not an empty disc");
            List<string> bad = new List<string>();
            HashSet<string> used = new HashSet<string>();
            for (int i = 0; i < renderers.Count; i++)
            {
                Material[] mats = renderers[i].sharedMaterials;
                for (int m = 0; m < mats.Length; m++)
                {
                    Material mat = mats[m];
                    if (mat == null) { bad.Add(renderers[i].name + ": no material"); continue; }
                    string path = AssetDatabase.GetAssetPath(mat);
                    if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets/"))
                        bad.Add(renderers[i].name + ": " + mat.name + " at '" + path + "'");
                    else used.Add(path);
                }
            }
            if (bad.Count > 0) Assert.Fail("renderers on package/built-in materials:\n" + string.Join("\n", bad.ToArray()));
            Assert.Greater(used.Count, 4, "the cloister uses its authored palette, not one grey");
        }

        [Test]
        public void ThePracticeEffigyAndPlayerArePrefabInstances()
        {
            Bellwrought.Bosses.PracticeEffigy[] effigies = Object.FindObjectsByType<Bellwrought.Bosses.PracticeEffigy>(FindObjectsSortMode.None);
            List<Bellwrought.Bosses.PracticeEffigy> mine = new List<Bellwrought.Bosses.PracticeEffigy>();
            for (int i = 0; i < effigies.Length; i++) if (effigies[i].gameObject.scene == _scene) mine.Add(effigies[i]);
            Assert.AreEqual(1, mine.Count, "exactly one Practice Effigy in the cloister — the real one, not a copy");
            AssertPrefabInstance(mine[0].gameObject, EffigyPrefabPath, "the Practice Effigy");

            Bellwrought.Player.PlayerController[] players = Object.FindObjectsByType<Bellwrought.Player.PlayerController>(FindObjectsSortMode.None);
            List<Bellwrought.Player.PlayerController> minePlayers = new List<Bellwrought.Player.PlayerController>();
            for (int i = 0; i < players.Length; i++) if (players[i].gameObject.scene == _scene) minePlayers.Add(players[i]);
            Assert.AreEqual(1, minePlayers.Count, "one player in the cloister");
            AssertPrefabInstance(minePlayers[0].gameObject, PlayerPrefabPath, "the player");
        }

        private static void AssertPrefabInstance(GameObject instance, string prefabPath, string what)
        {
            Assert.IsTrue(PrefabUtility.IsPartOfPrefabInstance(instance), what + " is not a prefab instance; the hub holds a hand-made copy");
            GameObject source = PrefabUtility.GetCorrespondingObjectFromSource(instance);
            Assert.IsNotNull(source, what + " has no prefab source");
            Assert.AreEqual(prefabPath, AssetDatabase.GetAssetPath(source), what + " comes from a different prefab than " + prefabPath);
        }

        [Test]
        public void TheFloorIsTwentyEightMetresAcrossAndLit()
        {
            GameObject[] roots = _scene.GetRootGameObjects();
            Transform floor = null;
            for (int i = 0; i < roots.Length && floor == null; i++)
            {
                Transform cloister = roots[i].name == "Cloister" ? roots[i].transform : null;
                if (cloister != null) floor = cloister.Find("Floor");
            }
            Assert.IsNotNull(floor, "the cloister has a Floor");
            Assert.AreEqual(CloisterLayout.Diameter, floor.localScale.x, 0.01f, "§14.2: approximately 28 metres across");
            Assert.AreEqual(CloisterLayout.Diameter, floor.localScale.z, 0.01f);

            List<Light> lights = All<Light>();
            int directional = 0;
            for (int i = 0; i < lights.Count; i++) if (lights[i].type == LightType.Directional) directional++;
            Assert.AreEqual(3, directional, "D-016 rig: warm key, cool fill, cool rim — a lit disc in a void is not acceptable");
        }
    }
}
