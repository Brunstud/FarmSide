using UnityEngine;

namespace FarmSide.Menu
{
    // Editor bookkeeping for the M7 menu builder: identifies generated nodes so a rebuild updates
    // them in place. It has no runtime behaviour.
    [AddComponentMenu("")]
    [DisallowMultipleComponent]
    public sealed class MenuM7Part : MonoBehaviour
    {
        public string id;
    }
}
