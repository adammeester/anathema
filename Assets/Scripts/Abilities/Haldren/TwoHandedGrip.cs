using UnityEngine;

namespace Anathema.Abilities.Haldren
{
    // Both heavy weapons are skinned to the right hand. The left hand is already
    // placed on the haft in each authored rest pose. A rotation around the line joining
    // the shoulders moves both arms as a rigid pair, keeping that grip through a swing.
    [DefaultExecutionOrder(30)] // suppress arm swing after the walk and before the abilities
    public class TwoHandedGrip : MonoBehaviour
    {
        LimbPose arms;

        void Awake()
        {
            arms = new LimbPose(transform.Find("Model"), "UpperArm_L", "UpperArm_R");
        }

        void LateUpdate()
        {
            if (HaldrenWeapons.Of(gameObject) != HaldrenWeapon.TwinAxes) arms.Reset();
        }

        // The caller supplies this frame's pose angle from the existing cast, swing
        // or recovery timer. Single axes can still attack independently.
        public static bool Swing(GameObject owner, LimbPose pose, float degrees)
        {
            if (HaldrenWeapons.Of(owner) == HaldrenWeapon.TwinAxes) return false;
            Transform left = pose.Get("UpperArm_L");
            Transform right = pose.Get("UpperArm_R");
            if (left == null || right == null) return false;

            Vector3 axis = right.position - left.position;
            Transform model = owner.transform.Find("Model");
            if (model != null && Vector3.Dot(axis, model.right) < 0f) axis = -axis;
            pose.Rotate("UpperArm_L", axis, degrees);
            pose.Rotate("UpperArm_R", axis, degrees);
            return true;
        }
    }
}
