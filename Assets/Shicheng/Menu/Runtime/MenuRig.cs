using System.Collections;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace FarmSide.Menu
{
    public sealed class MenuRig : MonoBehaviour
    {
        [SerializeField] MenuKuriPresenter kuri;
        [SerializeField] MenuLocalSky sky;
        bool bound;

        public void Configure(MenuKuriPresenter presenter, MenuLocalSky localSky)
        {
            kuri = presenter;
            sky = localSky;
        }

        internal void BindMain(XROrigin origin, SkyController sharedSky, StarField stars)
        {
            var camera = origin != null ? origin.Camera : null;
            if (camera == null || !origin.isActiveAndEnabled) return;

            bound = true;
            kuri.SetLookTarget(camera.transform);
            if (sky != null) sky.BindMain(camera, sharedSky, stars);
            if (sharedSky == null)
                Debug.LogWarning("[Menu] Main must provide a SkyController for local time.", this);
        }

        IEnumerator Start()
        {
            if (!bound) yield return null;
            if (!bound)
            {
                Debug.LogWarning("[Menu] Run Menu with FarmSide > Open Menu Scenes.", this);
                yield break;
            }
            if (EventSystem.current == null || EventSystem.current.GetComponent<XRUIInputModule>() == null)
                Debug.LogWarning("[Menu] Main must provide an active EventSystem with XRUIInputModule.", this);
        }
    }
}
