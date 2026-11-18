using System;
using UnityEngine;
using UniVRM10;

namespace DeskSide.Avatar
{
    /// <summary>
    /// FarmSide stand-in for DeskSide's AvatarLoader. In DeskSide it loaded VRM files at runtime; in FarmSide the
    /// VRM is already part of the NPC prefab, so this only hands that model to ExpressionController,
    /// BlinkController and LipSyncDriver (copied unchanged from DeskSide, they expect this class).
    /// Put it on the NPC root. Call SetAvatar() if the model is ever swapped (e.g. a different outfit).
    /// </summary>
    public sealed class AvatarLoader : MonoBehaviour
    {
        [Tooltip("The VRM 1.0 model. Found in the children automatically if empty.")]
        [SerializeField] private Vrm10Instance instance;

        /// <summary>Raised when the model is replaced.</summary>
        public event Action<Vrm10Instance> AvatarChanged;

        /// <summary>The current model (looked up lazily, so it works whatever the component order is).</summary>
        public Vrm10Instance Current
        {
            get
            {
                if (instance == null) instance = GetComponentInChildren<Vrm10Instance>(true);
                return instance;
            }
        }

        /// <summary>Swap to another VRM model already in the scene.</summary>
        public void SetAvatar(Vrm10Instance model)
        {
            instance = model;
            AvatarChanged?.Invoke(model);
        }
    }
}
