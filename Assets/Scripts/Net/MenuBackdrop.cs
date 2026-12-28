using UnityEngine;

namespace Anathema.Net
{
    // The arena seen behind the menus, with a camera that pans slowly across it.
    public class MenuBackdrop : MonoBehaviour
    {
        // The menus draw their flat background when there is no arena to see.
        public static bool Showing => false;
    }
}
