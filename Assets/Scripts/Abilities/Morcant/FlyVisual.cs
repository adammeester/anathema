using UnityEngine;

namespace Anathema.Abilities.Morcant
{
    // The swarm, projectiles and flight form all use the same tiny rig. Translation belongs
    // to the caller. The clip only animates the fly within its independent visual pivot.
    public class FlyVisual : MonoBehaviour
    {
        const string Path = "HeroEffects/Knellfly";
        static GameObject asset;
        static AnimationClip flight;
        GameObject mesh;
        float phase;

        public static FlyVisual Create(Transform parent, bool ex, float scale)
        {
            var go = new GameObject("Knellfly");
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * scale;
            var visual = go.AddComponent<FlyVisual>();
            if (asset == null)
            {
                asset = Resources.Load<GameObject>(Path);
                foreach (var take in Resources.LoadAll<AnimationClip>(Path))
                    if (!take.name.StartsWith("__preview__")) { flight = take; break; }
            }
            visual.mesh = Instantiate(asset, go.transform, false);
            Anathema.Player.ArenaIdle.Prepare(visual.mesh);
            visual.phase = Mathf.Repeat(go.GetEntityId().GetHashCode() * 0.618f, 1f);
            if (ex)
            {
                var amber = new MaterialPropertyBlock();
                foreach (var renderer in visual.mesh.GetComponentsInChildren<Renderer>())
                {
                    var materials = renderer.sharedMaterials;
                    for (int i = 0; i < materials.Length; i++)
                    {
                        if (materials[i] == null || !materials[i].name.Contains("Carapace")) continue;
                        amber.SetColor("_Color", new Color(1f, 0.56f, 0.07f));
                        renderer.SetPropertyBlock(amber, i);
                    }
                }
            }
            return visual;
        }

        void LateUpdate()
        {
            if (flight != null && flight.length > 0f)
                flight.SampleAnimation(mesh, Mathf.Repeat(Time.time + phase, flight.length));
        }
    }
}
