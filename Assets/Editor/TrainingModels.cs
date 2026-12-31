using Anathema.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Anathema.EditorTools
{
    // Refresh only the hero visuals. Keep arena geometry, training targets, camera references,
    // ability order and serialized gameplay overrides intact.
    public static class TrainingModels
    {
        public static void RefreshBatch()
        {
            if (!Application.isBatchMode) throw new System.InvalidOperationException("Batch only");
            foreach (string name in new[] { "Arena", "Arena_Crucible", "Arena_Hoarfrost" })
            {
                var scene = EditorSceneManager.OpenScene($"Assets/Scenes/{name}.unity");
                var player = GameObject.Find("Player");
                var key = CharacterStats.Identify(player);
                if (!System.Enum.TryParse(key, out ArenaSceneBuilder.Character hero))
                    throw new System.InvalidOperationException("Cannot identify player in " + name);
                var old = player.transform.Find("Model");
                if (old != null) Object.DestroyImmediate(old.gameObject);
                ArenaSceneBuilder.AttachModel(player, hero);
                Debug.Log($"Refreshed {name} with {key}");
                if (!EditorSceneManager.SaveScene(scene)) throw new System.IO.IOException(scene.path);
            }
        }
    }
}
