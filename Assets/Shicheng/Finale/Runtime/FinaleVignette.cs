using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;

namespace FarmSide.Finale
{
    public sealed class FinaleVignette : MonoBehaviour
    {
        public FinaleConfig config;
        public FinaleAtmosphere atmosphere;

        sealed class Registration
        {
            public LocomotionVignetteProvider provider;
            public bool wasEnabled, overrodeDefaults, wasAdded;
            public VignetteParameters parameters;
        }

        readonly List<Registration> registrations = new();
        TunnelingVignetteController vignette;
        List<LocomotionVignetteProvider> providers;
        GameObject ownedObject;
        MeshRenderer meshRenderer;
        MaterialPropertyBlock savedProperties;
        Vector3 savedPosition;
        bool wasEnabled, wasActive, rendererWasEnabled, suppressed, warned;
        XROrigin currentOrigin;

        void LateUpdate()
        {
            bool inside = !suppressed && atmosphere != null && !atmosphere.Suppressed && atmosphere.CameraInDarkZone();
            var origin = inside ? FinalePlayer.Origin : null;
            if (ReferenceEquals(currentOrigin, origin)) return;
            Restore();
            if (origin != null && config != null)
            {
                Apply(origin);
                currentOrigin = origin;
            }
        }

        public void Suppress()
        {
            suppressed = true;
            Restore();
        }

        void OnDisable() => Restore();

        void Apply(XROrigin origin)
        {
            vignette = origin.GetComponentInChildren<TunnelingVignetteController>(true);
            if (vignette == null && config.tunnelingVignettePrefab != null && origin.Camera != null)
            {
                ownedObject = Instantiate(config.tunnelingVignettePrefab, origin.Camera.transform, false);
                vignette = ownedObject.GetComponentInChildren<TunnelingVignetteController>(true);
            }
            if (vignette == null)
            {
                Restore();
                Warn("No XRI tunneling vignette is available.");
                return;
            }
            if (vignette.transform.parent != null && !vignette.transform.parent.gameObject.activeInHierarchy)
            {
                vignette = null;
                Restore();
                Warn("The existing XRI tunneling vignette has an inactive parent.");
                return;
            }

            wasEnabled = vignette.enabled;
            wasActive = vignette.gameObject.activeSelf;
            savedPosition = vignette.transform.localPosition;
            meshRenderer = vignette.GetComponent<MeshRenderer>();
            if (meshRenderer != null)
            {
                rendererWasEnabled = meshRenderer.enabled;
                savedProperties = new MaterialPropertyBlock();
                meshRenderer.GetPropertyBlock(savedProperties);
                meshRenderer.enabled = true;
            }

            providers = vignette.locomotionVignetteProviders;
            vignette.locomotionVignetteProviders = new List<LocomotionVignetteProvider>(providers);
            foreach (var locomotion in origin.GetComponentsInChildren<LocomotionProvider>(true))
            {
                if (locomotion is ContinuousMoveProvider || locomotion is ContinuousTurnProvider)
                    Register(locomotion);
            }

            vignette.gameObject.SetActive(true);
            vignette.enabled = true;
        }

        void Register(LocomotionProvider locomotion)
        {
            var list = vignette.locomotionVignetteProviders;
            var provider = list.Find(candidate => candidate != null && candidate.locomotionProvider == locomotion);
            bool added = provider == null;
            if (added)
            {
                provider = new LocomotionVignetteProvider { locomotionProvider = locomotion };
                list.Add(provider);
            }
            registrations.Add(new Registration
            {
                provider = provider,
                wasAdded = added,
                wasEnabled = provider.enabled,
                overrodeDefaults = provider.overrideDefaultParameters,
                parameters = provider.overrideParameters
            });

            var parameters = new VignetteParameters();
            parameters.CopyFrom(provider.vignetteParameters ?? vignette.defaultParameters);
            parameters.apertureSize = config.vignetteAperture;
            parameters.featheringEffect = config.vignetteFeathering;
            parameters.easeInTime = config.vignetteEaseIn;
            parameters.easeOutTime = config.vignetteEaseOut;
            provider.overrideParameters = parameters;
            provider.overrideDefaultParameters = true;
            provider.enabled = true;
        }

        void Restore()
        {
            if (ownedObject != null)
            {
                ownedObject.SetActive(false);
                Destroy(ownedObject);
                ownedObject = null;
            }
            else if (vignette != null)
            {
                foreach (var registration in registrations)
                {
                    var provider = registration.provider;
                    if (registration.wasAdded || !registration.wasEnabled || !wasEnabled || !wasActive)
                        vignette.EndTunnelingVignette(provider);
                    provider.enabled = registration.wasEnabled;
                    provider.overrideDefaultParameters = registration.overrodeDefaults;
                    provider.overrideParameters = registration.parameters;
                }
                if (providers != null) vignette.locomotionVignetteProviders = providers;
                vignette.enabled = wasEnabled;
                vignette.gameObject.SetActive(wasActive);
                if (meshRenderer != null)
                {
                    if (!wasEnabled || !wasActive || !rendererWasEnabled)
                    {
                        meshRenderer.SetPropertyBlock(savedProperties);
                        vignette.transform.localPosition = savedPosition;
                    }
                    meshRenderer.enabled = rendererWasEnabled;
                }
            }
            registrations.Clear();
            providers = null;
            vignette = null;
            meshRenderer = null;
            savedProperties = null;
            currentOrigin = null;
        }

        void Warn(string message)
        {
            if (warned) return;
            warned = true;
            Debug.LogWarning("[Finale] " + message, this);
        }
    }
}

