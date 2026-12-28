using Anathema.Arena;
using UnityEngine;
using UnityEngine.Rendering;

namespace Anathema.Net
{
    // The arena seen behind the menus and champion select, with a camera that pans slowly round it.
    //
    // Which arena it is, and that nothing but scenery is left of it, is up to MenuSceneBuilder, which builds it into the Menu
    // scene. It is saved switched off: a dedicated server loads that scene too, has no one to show it to, and throws it away.
    public class MenuBackdrop : MonoBehaviour
    {
        [SerializeField] GameObject arena;
        [SerializeField] string arenaScene; // the match scene it was taken from: decides the haze, smoke and embers
        [SerializeField] Light sun;
        [SerializeField] Camera view;

        static MenuBackdrop current;

        // The menus draw their flat background when there is no arena to see.
        public static bool Showing => current != null;

        // The only light of the arena that reaches as far as the stage champion select shows its models on.
        public static Light Sun => current != null ? current.sun : null;

        // Editor (MenuSceneBuilder).
        public void Configure(GameObject arenaRoot, string matchScene, Light arenaSun, Camera menuCamera)
        {
            arena = arenaRoot;
            arenaScene = matchScene;
            sun = arenaSun;
            view = menuCamera;
        }

        static bool AnyoneLooking => !ServerLaunch.Requested(out _) && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;

        void Awake()
        {
            if (AnyoneLooking) return;
            Destroy(arena);
            enabled = false;
        }

        void OnEnable() => current = this;

        void OnDisable()
        {
            if (current == this) current = null;
        }

        // Not in Awake: the haze is a setting of the active scene, and until loading is done that is still the last one.
        void Start()
        {
            arena.SetActive(true);
            ArenaAtmosphere.Over(arenaScene, arena.transform);
            view.backgroundColor = RenderSettings.fogColor; // far away the ground is all haze, so it has no edge against the sky
            view.fieldOfView = FieldOfView;
            Pan();
        }

        void LateUpdate()
        {
            // A long frame (champion select making its portraits) holds the camera up instead of making it jump.
            clock = Mathf.Repeat(clock + Mathf.Min(Time.unscaledDeltaTime, 0.05f), Lap);
            Pan();
        }

        void Pan()
        {
            Pose pose = PoseAt(clock);
            view.transform.SetPositionAndRotation(pose.position, pose.rotation);
        }

        // --- The pan ---------------------------------------------------------------------------------------------------------

        // Once round the arena, inside its wall and above everything that stands on the floor, looking across the middle. A lap
        // has no ends, so the camera never has to stop or turn back.
        public const float Lap = 240f;
        const float FieldOfView = 42f;
        const float Radius = 21f, Height = 5.2f;
        const float StartAngle = -28f; // one of the great crucibles pours beside the title

        // Static: whoever comes back from a match finds the pan where they left it.
        static float clock;

        // Where the camera is, `seconds` into the pan.
        public static Pose PoseAt(float seconds)
        {
            float lap = Mathf.Repeat(seconds, Lap) / Lap * 2f * Mathf.PI;
            float angle = StartAngle * Mathf.Deg2Rad + lap;
            var outward = new Vector3(Mathf.Sin(angle), 0f, -Mathf.Cos(angle));
            var ahead = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            // The arena is much the same from every side, so the camera isn't: three times a lap it sinks to just over the cover and
            // rises again, and it looks ahead and back along its way. Whole numbers of times, so the lap closes.
            Vector3 position = outward * (Radius + 1.5f * Mathf.Cos(2f * lap)) + Vector3.up * (Height + 1.7f * Mathf.Sin(3f * lap));
            Vector3 target = outward * -10f + ahead * (5f * Mathf.Sin(2f * lap)) + Vector3.up * 1.4f;
            return new Pose(position, Quaternion.LookRotation(target - position));
        }
    }
}
