using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// Desktop stand-in for the XR player in test scenes: WASD to walk (Shift = faster), hold the right mouse
    /// button to look around. Needs a CharacterController on this object (feet at the root) and the Main Camera
    /// as a child at eye height, matching what the NPC scripts expect from the XR rig.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class DesktopTestPlayer : MonoBehaviour
    {
        public Transform head;
        public float moveSpeed = 2.5f;
        public float sprintMultiplier = 2f;
        [Tooltip("Degrees per pixel of mouse movement.")]
        public float lookSensitivity = 0.15f;
        public float gravity = -9.81f;

        CharacterController controller;
        float yaw, pitch, verticalSpeed;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            if (head == null && Camera.main != null && Camera.main.transform.IsChildOf(transform)) head = Camera.main.transform;
            yaw = transform.eulerAngles.y;
            if (head != null) pitch = NormalizePitch(head.localEulerAngles.x);
        }

        static float NormalizePitch(float x) => x > 180f ? x - 360f : x;

        /// <summary>P3a (debug F11): move the player (feet) to position, facing yawDegrees.</summary>
        public void Teleport(Vector3 position, float yawDegrees)
        {
            if (controller == null) controller = GetComponent<CharacterController>();
            bool was = controller.enabled;
            controller.enabled = false;   // a CharacterController overrides direct transform writes
            yaw = yawDegrees;
            verticalSpeed = 0f;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            controller.enabled = was;
        }

        void Update()
        {
            Vector2 move = Vector2.zero;
            Vector2 look = Vector2.zero;
            bool sprint = false;

#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.wKey.isPressed) move.y += 1f;
                if (kb.sKey.isPressed) move.y -= 1f;
                if (kb.dKey.isPressed) move.x += 1f;
                if (kb.aKey.isPressed) move.x -= 1f;
                sprint = kb.leftShiftKey.isPressed;
            }
            var mouse = Mouse.current;
            if (mouse != null && mouse.rightButton.isPressed) look = mouse.delta.ReadValue() * lookSensitivity;
#elif ENABLE_LEGACY_INPUT_MANAGER
            move = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            sprint = Input.GetKey(KeyCode.LeftShift);
            if (Input.GetMouseButton(1)) look = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * 3f;
#endif

            yaw += look.x;
            pitch = Mathf.Clamp(pitch - look.y, -80f, 80f);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (head != null) head.localRotation = Quaternion.Euler(pitch, 0f, 0f);

            if (move.sqrMagnitude > 1f) move.Normalize();
            float speed = moveSpeed * (sprint ? sprintMultiplier : 1f);
            Vector3 velocity = (transform.forward * move.y + transform.right * move.x) * speed;

            verticalSpeed = controller.isGrounded ? -1f : verticalSpeed + gravity * Time.deltaTime;
            velocity.y = verticalSpeed;
            controller.Move(velocity * Time.deltaTime);
        }
    }
}
