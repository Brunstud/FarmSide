using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarmSide.Menu
{
    /// <summary>
    /// K-B: lets the player walk around the menu (Home / Settings pages) inside a limited circle, so the comfort FOV
    /// restriction can be tested there. Added at runtime by MenuSceneFlow (GetOrAdd on the Menu root); no scene edits.
    ///
    /// Moves the XR Origin ROOT (so FovRestrictor reacts), with its own InputActions (left stick / WASD / arrow keys to walk,
    /// right stick X / Q E to turn). It does not touch XRI locomotion providers: the menu has no gravity provider and the
    /// meadow outside the courtyard has no collider. Ground height: a downward ray, checked against the analytic meadow height
    /// (MenuMeadowShape.Height, the same function that builds the ground mesh); the analytic value is used when the ray finds
    /// nothing plausible (counter tops and the like are ignored).
    ///
    /// Area: a circle around the spawn point. Before Ending A it is <see cref="menuRadius"/>; after Ending A it is large enough
    /// to reach the manor and the windmill (<see cref="EndingARadius"/>). Outside the circle the player is eased back to the
    /// edge, not stopped. Small keep-out discs (stand counter, Kuri, tree, windmill, manor) stop the player walking into models.
    /// Inactive while farm entry, Credits, the ending welcome or any scene transition is running.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MenuMoveBounds : MonoBehaviour
    {
        [Header("Area (metres, horizontal, around the spawn point)")]
        [Tooltip("Walkable radius before Ending A. 4 m covers the stand, the signboard and the Settings sign.")]
        [Min(0.5f)] public float menuRadius = 4f;
        [Tooltip("Extra metres past the manor / windmill that the Ending A radius keeps.")]
        [Min(0f)] public float endingAMargin = 5f;
        [Tooltip("If the ground at a landmark cannot be verified, the Ending A radius stops this far short of it (viewpoint).")]
        [Min(1f)] public float viewpointStandoff = 8f;
        [Tooltip("Overrides the computed Ending A radius when above 0.")]
        [Min(0f)] public float endingARadiusOverride;
        [Tooltip("How fast a player outside the circle is eased back to the edge (1/s).")]
        [Min(0.5f)] public float pushBackSharpness = 4f;

        [Header("Movement")]
        [Min(0.1f)] public float moveSpeed = 1.6f;
        [Min(1f)] public float turnDegreesPerSecond = 70f;
        [Range(0f, 0.9f)] public float stickDeadZone = 0.2f;
        [Tooltip("Steeper ground than this (degrees) is not walkable.")]
        [Range(5f, 80f)] public float maxSlopeDegrees = 30f;

        [Header("Ground")]
        [Tooltip("Ray starts this far above the rig and reaches this far down.")]
        [Min(0.5f)] public float groundRayUp = 1.5f, groundRayDown = 6f;
        [Tooltip("A ray hit this far from the analytic meadow height is treated as furniture, not ground.")]
        [Min(0.05f)] public float groundAgreement = 0.35f;
        [Tooltip("Smoothing of the rig height (1/s).")]
        [Min(1f)] public float heightSharpness = 10f;

        [Header("Keep-out (metres, added to each model's footprint)")]
        [Min(0f)] public float bodyRadius = 0.25f;
        [Min(0f)] public float windmillClearance = 3.2f;
        [Min(0f)] public float manorClearance = 12.5f;
        [Min(0f)] public float treeClearance = 0.6f;

        [Header("Debug")]
        public bool drawGizmos = true;

        struct Disc { public Vector2 centre; public float radius; }

        MenuSceneFlow flow;
        MenuController menu;
        XROrigin origin;
        Transform rigRoot;
        Vector2 centre;       // spawn point, world XZ
        bool haveCentre;
        bool wasActive;
        float cachedEndingARadius = -1f;
        readonly List<Disc> keepOut = new();
        readonly RaycastHit[] hits = new RaycastHit[16];
        InputAction moveStick, moveKeys, turnStick, turnKeys;

        /// <summary>True while the player may walk (Menu mode, Home / Settings page, no transition).</summary>
        public bool Active => wasActive;

        /// <summary>Radius in force right now.</summary>
        public float CurrentRadius => EndingAReached ? EndingARadius : menuRadius;

        bool EndingAReached => flow != null && flow.EndingAUnlocked;

        /// <summary>Radius after Ending A: far enough to reach the windmill and the manor, plus the margin.</summary>
        public float EndingARadius
        {
            get
            {
                if (endingARadiusOverride > 0f) return endingARadiusOverride;
                if (cachedEndingARadius < 0f) cachedEndingARadius = ComputeEndingARadius();
                return cachedEndingARadius;
            }
        }

        /// <summary>Adds the component to the Menu root (no-op when present) and binds it to the flow and rig.</summary>
        internal static MenuMoveBounds GetOrAdd(MenuController menu, MenuSceneFlow flow, XROrigin origin)
        {
            if (!menu.TryGetComponent<MenuMoveBounds>(out var bounds)) bounds = menu.gameObject.AddComponent<MenuMoveBounds>();
            bounds.menu = menu;
            bounds.flow = flow;
            bounds.origin = origin;
            bounds.rigRoot = origin != null ? origin.Origin.transform : null;
            bounds.cachedEndingARadius = -1f;
            bounds.haveCentre = false;
            bounds.BuildKeepOut();
            return bounds;
        }

        void Awake()
        {
            moveStick = new InputAction("Menu Move (stick)", InputActionType.Value, "<XRController>{LeftHand}/primary2DAxis");
            moveKeys = new InputAction("Menu Move (keys)", InputActionType.Value);
            moveKeys.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s").With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            moveKeys.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
            turnStick = new InputAction("Menu Turn (stick)", InputActionType.Value, "<XRController>{RightHand}/primary2DAxis");
            turnKeys = new InputAction("Menu Turn (keys)", InputActionType.Value);
            turnKeys.AddCompositeBinding("1DAxis").With("Negative", "<Keyboard>/q").With("Positive", "<Keyboard>/e");
        }

        void OnDestroy()
        {
            moveStick?.Dispose();
            moveKeys?.Dispose();
            turnStick?.Dispose();
            turnKeys?.Dispose();
        }

        void OnEnable() => SetInput(false);

        void OnDisable() => SetInput(false);

        void SetInput(bool on)
        {
            foreach (var action in new[] { moveStick, moveKeys, turnStick, turnKeys })
            {
                if (action == null) continue;
                if (on && !action.enabled) action.Enable();
                else if (!on && action.enabled) action.Disable();
            }
        }

        bool ShouldRun() =>
            flow != null && menu != null && rigRoot != null && flow.Mode == FarmRunMode.Menu && !flow.IsBusy && menu.AllowsRoaming;

        void Update()
        {
            bool run = ShouldRun();
            if (run != wasActive)
            {
                wasActive = run;
                SetInput(run);
                if (run && !haveCentre)
                {
                    // The spawn point: where ActivateMenu put the rig (Menu root origin).
                    centre = new Vector2(rigRoot.position.x, rigRoot.position.z);
                    haveCentre = true;
                }
            }
            if (!run) return;

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            Turn(dt);
            Walk(dt);
        }

        void Turn(float dt)
        {
            float axis = turnStick.ReadValue<Vector2>().x + turnKeys.ReadValue<float>();
            if (Mathf.Abs(axis) < stickDeadZone) return;
            // Turn around the head, so the player does not swing sideways.
            var head = origin.Camera.transform.position;
            rigRoot.RotateAround(head, Vector3.up, Mathf.Clamp(axis, -1f, 1f) * turnDegreesPerSecond * dt);
        }

        void Walk(float dt)
        {
            var input = moveStick.ReadValue<Vector2>() + moveKeys.ReadValue<Vector2>();
            if (input.magnitude < stickDeadZone) input = Vector2.zero;
            else input = Vector2.ClampMagnitude(input, 1f);

            var here = new Vector2(rigRoot.position.x, rigRoot.position.z);
            var target = here;
            if (input != Vector2.zero)
            {
                // Head-relative, like the XRI default: the stick pushes where the player looks.
                var forward = origin.Camera.transform.forward;
                forward.y = 0f;
                forward = forward.sqrMagnitude > 1e-4f ? forward.normalized : Vector3.forward;
                var right = new Vector3(forward.z, 0f, -forward.x);
                var step = (forward * input.y + right * input.x) * (moveSpeed * dt);
                var candidate = here + new Vector2(step.x, step.z);
                if (Walkable(here, candidate)) target = candidate;
            }

            // Smooth push back to the circle (also when the radius shrank): no hard wall.
            var offset = target - centre;
            float radius = CurrentRadius;
            float distance = offset.magnitude;
            if (distance > radius)
            {
                float eased = Mathf.Lerp(distance, radius, 1f - Mathf.Exp(-pushBackSharpness * dt));
                target = centre + offset / distance * eased;
            }
            target = PushOutOfKeepOut(target);

            float ground = GroundHeight(target);
            float y = Mathf.Lerp(rigRoot.position.y, ground, 1f - Mathf.Exp(-heightSharpness * dt));
            var next = new Vector3(target.x, y, target.y);
            if ((next - rigRoot.position).sqrMagnitude < 1e-10f) return;
            // The rig's CharacterController (if any) would snap the rig back, so move it with the controller off.
            var body = origin.Camera.GetComponentInParent<CharacterController>();
            bool bodyOn = body != null && body.enabled;
            if (bodyOn) body.enabled = false;
            rigRoot.position = next;
            if (bodyOn) body.enabled = true;
            Physics.SyncTransforms();
        }

        bool Walkable(Vector2 from, Vector2 to)
        {
            float run = (to - from).magnitude;
            if (run < 1e-5f) return true;
            float rise = Mathf.Abs(AnalyticHeight(to) - AnalyticHeight(from));
            if (rise / run > Mathf.Tan(maxSlopeDegrees * Mathf.Deg2Rad)) return false;
            // The circle edge (push-back) and the keep-out discs (push-out) are handled after this check.
            return true;
        }

        // ---------- Ground ----------

        float AnalyticHeight(Vector2 world)
        {
            if (menu == null || menu.Config == null) return rigRoot != null ? rigRoot.position.y : 0f;
            var local = transform.InverseTransformPoint(new Vector3(world.x, 0f, world.y));
            var y = MenuMeadowShape.Height(new Vector2(local.x, local.z), menu.Config.MeadowShape);
            return transform.TransformPoint(new Vector3(local.x, y, local.z)).y;
        }

        bool TryRayGround(Vector2 world, out float height)
        {
            height = 0f;
            float top = (rigRoot != null ? rigRoot.position.y : 0f) + groundRayUp;
            int count = Physics.RaycastNonAlloc(new Vector3(world.x, top, world.y), Vector3.down, hits,
                groundRayUp + groundRayDown, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float expected = AnalyticHeight(world);
            bool found = false;
            float best = float.NegativeInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.collider == null || (rigRoot != null && hit.collider.transform.IsChildOf(rigRoot))) continue;
                if (hit.normal.y < 0.5f || Mathf.Abs(hit.point.y - expected) > groundAgreement) continue;
                if (hit.point.y > best) { best = hit.point.y; found = true; }
            }
            if (found) height = best;
            return found;
        }

        /// <summary>Ray ground when one agrees with the meadow, otherwise the analytic meadow height.</summary>
        float GroundHeight(Vector2 world) => TryRayGround(world, out var height) ? height : AnalyticHeight(world);

        /// <summary>True when a floor can be verified at this point (collider, or the meadow shape is available).</summary>
        bool GroundExists(Vector2 world) => TryRayGround(world, out _) || (menu != null && menu.Config != null);

        // ---------- Radius and keep-out ----------

        float ComputeEndingARadius()
        {
            var origin2 = haveCentre ? centre : new Vector2(transform.position.x, transform.position.z);
            float radius = menuRadius;
            foreach (var landmark in Landmarks())
            {
                float distance = (landmark - origin2).magnitude;
                // A landmark on verifiable ground is reachable with margin. Otherwise stop at a viewpoint short of it.
                float reach = GroundExists(landmark) ? distance + endingAMargin : Mathf.Max(menuRadius, distance - viewpointStandoff);
                radius = Mathf.Max(radius, reach);
            }
            return radius;
        }

        IEnumerable<Vector2> Landmarks()
        {
            foreach (var item in new[] { FindLandmark("Windmill", menu?.Config?.windmillPlacement), FindLandmark("Valley Manor", menu?.Config?.manorPlacement) })
                if (item.HasValue) yield return item.Value;
        }

        // The landmark's world XZ from the scene object; the configured polar placement when the object is missing.
        Vector2? FindLandmark(string objectName, Vector2? polar)
        {
            var node = transform.Find("Environment/" + objectName);
            if (node == null)
                foreach (var child in GetComponentsInChildren<Transform>(true))
                    if (child.name == objectName) { node = child; break; }
            if (node != null) return new Vector2(node.position.x, node.position.z);
            if (!polar.HasValue) return null;
            float angle = polar.Value.x * Mathf.Deg2Rad;
            var world = transform.TransformPoint(new Vector3(Mathf.Sin(angle) * polar.Value.y, 0f, Mathf.Cos(angle) * polar.Value.y));
            return new Vector2(world.x, world.z);
        }

        void BuildKeepOut()
        {
            keepOut.Clear();
            var config = menu != null ? menu.Config : null;
            if (config == null) return;

            // The curved counter: discs along the arc (Menu root space, forward = +Z).
            float inner = config.counterRadii.x, outer = config.counterRadii.y;
            float mid = (inner + outer) * 0.5f, half = (outer - inner) * 0.5f + bodyRadius * 0.8f;
            for (float angle = -config.counterHalfAngle; angle <= config.counterHalfAngle + 0.01f; angle += 15f)
            {
                float a = angle * Mathf.Deg2Rad;
                var local = config.standPosition + new Vector3(Mathf.Sin(a) * mid, 0f, Mathf.Cos(a) * mid);
                AddDisc(transform.TransformPoint(local), half);
            }
            // The signboard and its posts stand just beyond the counter's outer edge.
            AddDisc(transform.TransformPoint(config.signboardPosition), config.signboardSize.x * 0.5f + bodyRadius * 0.5f);

            AddLandmarkDisc("Windmill", config.windmillPlacement, windmillClearance);
            AddLandmarkDisc("Valley Manor", config.manorPlacement, manorClearance);
            AddLandmarkDisc("Lone Tree", config.treePlacement, treeClearance);
        }

        void AddLandmarkDisc(string objectName, Vector2 polar, float radius)
        {
            var at = FindLandmark(objectName, polar);
            if (at.HasValue) keepOut.Add(new Disc { centre = at.Value, radius = radius + bodyRadius });
        }

        void AddDisc(Vector3 world, float radius) => keepOut.Add(new Disc { centre = new Vector2(world.x, world.z), radius = radius });

        Vector2 PushOutOfKeepOut(Vector2 point)
        {
            // Kuri moves around slightly; her disc is live.
            if (menu != null && menu.KuriTransform != null)
                point = PushOut(point, new Vector2(menu.KuriTransform.position.x, menu.KuriTransform.position.z), 0.4f + bodyRadius);
            foreach (var disc in keepOut)
                point = PushOut(point, disc.centre, disc.radius);
            return point;
        }

        static Vector2 PushOut(Vector2 point, Vector2 centre, float radius)
        {
            var offset = point - centre;
            float distance = offset.magnitude;
            if (distance >= radius) return point;
            // Exactly on the centre (spawn inside a disc): leave the player where they are.
            if (distance < 1e-4f) return point;
            return centre + offset / distance * radius;
        }

#if UNITY_EDITOR
        void OnDrawGizmosSelected()
        {
            if (!drawGizmos) return;
            var here = haveCentre ? centre : new Vector2(transform.position.x, transform.position.z);
            float y = transform.position.y + 0.05f;
            Ring(here, menuRadius, y, new Color(0.3f, 0.9f, 0.4f));
            if (menu != null && menu.Config != null)
                Ring(here, EndingARadius, y, new Color(1f, 0.7f, 0.2f));
            if (keepOut.Count == 0 && menu != null) BuildKeepOut();
            foreach (var disc in keepOut) Ring(disc.centre, disc.radius, y, new Color(0.95f, 0.3f, 0.3f));
        }

        static void Ring(Vector2 centre, float radius, float y, Color colour)
        {
            Gizmos.color = colour;
            var previous = new Vector3(centre.x + radius, y, centre.y);
            const int segments = 64;
            for (int i = 1; i <= segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                var next = new Vector3(centre.x + Mathf.Cos(a) * radius, y, centre.y + Mathf.Sin(a) * radius);
                Gizmos.DrawLine(previous, next);
                previous = next;
            }
        }
#endif
    }
}
