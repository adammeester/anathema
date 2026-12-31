using System.IO;
using System.Reflection;
using Anathema.Arena;
using Anathema.CameraRig;
using Anathema.Net;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Anathema.EditorTools
{
    // Builds everything the online game needs: the networked player prefabs (Resources/Net), the Menu scene (MenuSceneBuilder),
    // the Versus scenes (the online arenas) and Siege's map (SiegeSceneBuilder), then registers the scenes in the build settings.
    // Runs once automatically if any of it is missing; re-run from Anathema > Rebuild Online Setup.
    // The offline training scene (Arena.unity) is left alone.
    [InitializeOnLoad]
    public static class NetSceneBuilder
    {
        const string MenuPath = MenuSceneBuilder.ScenePath;
        const string VersusPath = "Assets/Scenes/Versus.unity";
        const string ShrinePath = "Assets/Scenes/Versus_Shrine.unity";
        const string CruciblePath = "Assets/Scenes/Versus_Crucible.unity";
        const string HoarfrostPath = "Assets/Scenes/Versus_Hoarfrost.unity";
        const string TrainingPath = "Assets/Scenes/Arena.unity";
        const string PrefabDir = "Assets/Resources/Net";
        const string VesperPrefab = PrefabDir + "/Player_Vesper.prefab";
        const string HaldrenPrefab = PrefabDir + "/Player_Haldren.prefab";
        const string MorcantPrefab = PrefabDir + "/Player_Morcant.prefab";
        const string VaelPrefab = PrefabDir + "/Player_Vael.prefab";
        const string RookPrefab = PrefabDir + "/Player_Rook.prefab";
        const string IlyraPrefab = PrefabDir + "/Player_Ilyra.prefab";
        const string NethPrefab = PrefabDir + "/Player_Neth.prefab";
        const string TorvaldPrefab = PrefabDir + "/Player_Torvald.prefab";
        const string SaharPrefab = PrefabDir + "/Player_Sahar.prefab";
        const string CaelithPrefab = PrefabDir + "/Player_Caelith.prefab";
        const string VarkeshPrefab = PrefabDir + "/Player_Varkesh.prefab";

        static NetSceneBuilder()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
                bool missing = !File.Exists(MenuPath) || !File.Exists(VersusPath) || !File.Exists(ShrinePath) || !File.Exists(CruciblePath) || !File.Exists(HoarfrostPath) || !File.Exists(VesperPrefab) || !File.Exists(HaldrenPrefab) || !File.Exists(MorcantPrefab) || !File.Exists(VaelPrefab) || !File.Exists(RookPrefab) || !File.Exists(IlyraPrefab) || !File.Exists(NethPrefab) || !File.Exists(TorvaldPrefab) || !File.Exists(SaharPrefab) || !File.Exists(CaelithPrefab) || !File.Exists(VarkeshPrefab);
                if (missing && File.Exists("Assets/Models/Heroes/VesperClassic.fbx")) BuildAll();
                else if (!File.Exists(SiegeSceneBuilder.ScenePath)) SiegeSceneBuilder.Build();
            };
        }

        [MenuItem("Anathema/Rebuild Online Setup")]
        public static void BuildAll()
        {
            Directory.CreateDirectory(PrefabDir);
            Directory.CreateDirectory(Path.GetDirectoryName(MenuPath));

            if (!LeaveUntitledScene()) return;

            // Build in additive scenes so whatever the user has open is left untouched.
            Scene previous = SceneManager.GetActiveScene();

            BuildHeroes();
            BuildVersusScene(VersusPath, ArenaSceneBuilder.MapColosseum);
            BuildVersusScene(ShrinePath, ArenaSceneBuilder.MapShrine);
            BuildVersusScene(CruciblePath, ArenaSceneBuilder.MapCrucible);
            BuildVersusScene(HoarfrostPath, ArenaSceneBuilder.MapHoarfrost);
            SiegeSceneBuilder.BuildScene();
            MenuSceneBuilder.BuildScene();

            if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);

            RegisterScenes();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Online setup built: Menu, Versus and Siege scenes and player prefabs. Open Assets/Scenes/Menu.unity and press Play.");
        }

        // Puts every scene of the game in the build settings.
        internal static void RegisterScenes()
        {
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(MenuPath, true),
                new EditorBuildSettingsScene(VersusPath, true),
                new EditorBuildSettingsScene(ShrinePath, true),
                new EditorBuildSettingsScene(CruciblePath, true),
                new EditorBuildSettingsScene(HoarfrostPath, true),
                new EditorBuildSettingsScene(SiegeSceneBuilder.ScenePath, true),
                new EditorBuildSettingsScene(TrainingPath, true)
            };
        }

        [MenuItem("Anathema/Rebuild Arena Heroes")]
        public static void BuildHeroes()
        {
            if (!LeaveUntitledScene()) return;
            Scene previous = SceneManager.GetActiveScene();
            foreach (ArenaSceneBuilder.Character hero in System.Enum.GetValues(typeof(ArenaSceneBuilder.Character)))
                BuildPlayerPrefab(hero, $"{PrefabDir}/Player_{hero}.prefab");
            if (previous.IsValid()) SceneManager.SetActiveScene(previous);
            AssetDatabase.SaveAssets();
        }

        // Unity can't make a scene beside an untitled one, which is what it shows after a restart or from the command line.
        // Opens the training scene instead, the one that isn't rebuilt here, once the user has had the chance to save their
        // work. False if they cancelled.
        internal static bool LeaveUntitledScene()
        {
            bool untitled = false;
            for (int i = 0; i < SceneManager.sceneCount; i++) untitled |= string.IsNullOrEmpty(SceneManager.GetSceneAt(i).path);
            if (!untitled) return true;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;
            EditorSceneManager.OpenScene(TrainingPath);
            return true;
        }

        static Scene NewScratchScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            return scene;
        }

        static void BuildPlayerPrefab(ArenaSceneBuilder.Character character, string path)
        {
            Scene scratch = NewScratchScene();

            GameObject root = ArenaSceneBuilder.CreatePlayer(character);
            root.name = Path.GetFileNameWithoutExtension(path);

            // Replicas (other players' characters) use a plain capsule instead of the CharacterController.
            var capsule = root.AddComponent<CapsuleCollider>();
            var cc = root.GetComponent<CharacterController>();
            capsule.height = cc.height;
            capsule.radius = cc.radius;
            capsule.center = cc.center;
            capsule.enabled = false;

            root.AddComponent<NetworkObject>();
            root.AddComponent<NetPlayer>();

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            EditorSceneManager.CloseScene(scratch, true);

            // NetworkObject normally stamps its prefab hash while the asset is validated; make sure it has happened.
            var networkObject = saved.GetComponent<NetworkObject>();
            MethodInfo onValidate = typeof(NetworkObject).GetMethod("OnValidate", BindingFlags.Instance | BindingFlags.NonPublic);
            onValidate?.Invoke(networkObject, null);
            EditorUtility.SetDirty(saved);
            PrefabUtility.SavePrefabAsset(saved);
        }

        static void BuildVersusScene(string path, int map)
        {
            Scene scene = NewScratchScene();

            ArenaSceneBuilder.CreateLight(map);
            ArenaSceneBuilder.CreateArena(map, readyRooms: true);
            new GameObject("Gas Zone").AddComponent<GasZone>();
            new GameObject("Orb Spawner").AddComponent<OrbSpawner>();
            ArenaSceneBuilder.CreateCamera(null, map);

            // Opposite sides of the pit, facing the centre (NetGame turns them towards it).
            CreateSpawn(0, new Vector3(-20f, 0.1f, 0f));
            CreateSpawn(1, new Vector3(20f, 0.1f, 0f));

            EditorSceneManager.SaveScene(scene, path);
            EditorSceneManager.CloseScene(scene, true);
        }

        static void CreateSpawn(int index, Vector3 position)
        {
            var go = new GameObject("SpawnPoint_" + index);
            go.transform.position = position;
        }
    }
}
