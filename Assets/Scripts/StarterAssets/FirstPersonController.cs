using UnityEngine;

namespace StarterAssets
{
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(StarterAssetsInputs))]
    public class FirstPersonController : MonoBehaviour
    {
        [Header("Player")]
        public float MoveSpeed = 6f;
        public float SprintSpeed = 9.5f;
        public float CrouchSpeed = 3f;
        public float RotationSpeed = 1f;
        public float GroundAccel = 55f;     // how fast you reach full speed on the ground
        public float GroundFriction = 12f;  // how fast you stop
        public float AirAccel = 14f;        // air control
        public float JumpHeight = 1.3f;
        public float Gravity = -24f;
        public float CoyoteTime = 0.12f;
        public float JumpBuffer = 0.12f;
        public float PushPower = 2.5f;      // force applied to loose boxes you walk into

        [Header("Camera")]
        public Transform CameraRoot;
        public float TopClamp = 85f;
        public float BottomClamp = -85f;
        public float MouseSensitivity = 0.12f;
        public float StandEye = 1.6f;
        public float CrouchEye = 1.0f;

        CharacterController controller;
        StarterAssetsInputs input;
        float pitch;
        Vector3 velocity;        // horizontal (x,z) velocity
        float verticalVelocity;
        float coyote, jumpBuffer;
        float height = 2f;
        float bobTime, landDip, lastFallSpeed;
        bool wasGrounded;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            input = GetComponent<StarterAssetsInputs>();
            controller.slopeLimit = 50f;
            controller.stepOffset = 0.35f;
            controller.skinWidth = 0.05f;
        }

        void Update()
        {
            Move();
            Look();
        }

        public float Pitch => pitch;
        public bool Crouching { get; private set; }

        void OnEnable() { NetTargets.Add(transform); }
        void OnDisable() { NetTargets.Remove(transform); }

        public void ChangeRotationSpeed(float amount)
        {
            RotationSpeed = amount;
        }

        void Look()
        {
            if (!GameSettings.Touch && Cursor.lockState != CursorLockMode.Locked) return;

            float sensitivity = MouseSensitivity * RotationSpeed * GameSettings.Sensitivity;
            float yaw = input.look.x * sensitivity;
            pitch -= input.look.y * sensitivity;
            pitch = Mathf.Clamp(pitch, BottomClamp, TopClamp);

            CameraRoot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            transform.Rotate(Vector3.up * yaw);
        }

        void UpdateCrouch()
        {
            bool want = input.crouch;
            if (!want && Crouching)
            {
                // only stand up if there is room above
                Vector3 p = transform.position + Vector3.up * 1.0f;
                if (Physics.SphereCast(p, controller.radius * 0.9f, Vector3.up, out _, 0.9f, ~0, QueryTriggerInteraction.Ignore)) want = true;
            }
            Crouching = want;

            float targetH = Crouching ? 1.2f : 2f;
            float newH = Mathf.MoveTowards(height, targetH, 8f * Time.deltaTime);
            if (!Mathf.Approximately(newH, height))
            {
                height = newH;
                controller.height = height;
                controller.center = new Vector3(0, height * 0.5f, 0);
            }
        }

        void Move()
        {
            UpdateCrouch();

            bool grounded = controller.isGrounded;
            if (grounded) { coyote = CoyoteTime; if (!wasGrounded && lastFallSpeed < -6f) landDip = Mathf.Clamp(-lastFallSpeed * 0.02f, 0.05f, 0.3f); }
            else coyote -= Time.deltaTime;
            wasGrounded = grounded;

            if (input.jump) jumpBuffer = JumpBuffer; else jumpBuffer -= Time.deltaTime;

            // horizontal: accelerate toward wish velocity, apply friction when no input
            float maxSpeed = Crouching ? CrouchSpeed : (input.sprint ? SprintSpeed : MoveSpeed);
            Vector3 wish = transform.right * input.move.x + transform.forward * input.move.y;
            if (wish.sqrMagnitude > 1f) wish.Normalize();

            if (wish.sqrMagnitude > 0.001f)
            {
                float a = grounded ? GroundAccel : AirAccel;
                velocity = Vector3.MoveTowards(velocity, wish * maxSpeed, a * Time.deltaTime);
            }
            else if (grounded)
            {
                velocity = Vector3.MoveTowards(velocity, Vector3.zero, GroundFriction * Time.deltaTime * Mathf.Max(velocity.magnitude, 3f) / 3f);
            }
            // slow down if crouching/over the limit on the ground
            if (grounded && velocity.magnitude > maxSpeed)
                velocity = Vector3.MoveTowards(velocity, velocity.normalized * maxSpeed, 30f * Time.deltaTime);

            // vertical
            if (grounded && verticalVelocity < 0f) verticalVelocity = -3f;
            if (jumpBuffer > 0f && coyote > 0f && !Crouching)
            {
                verticalVelocity = Mathf.Sqrt(JumpHeight * -2f * Gravity);
                jumpBuffer = 0f; coyote = 0f;
            }
            verticalVelocity += Gravity * Time.deltaTime;
            if (verticalVelocity > 0f && (controller.collisionFlags & CollisionFlags.Above) != 0) verticalVelocity = 0f;
            lastFallSpeed = verticalVelocity;

            Vector3 before = transform.position;
            controller.Move((velocity + Vector3.up * verticalVelocity) * Time.deltaTime);

            // walls remove the velocity that pushed into them
            Vector3 moved = transform.position - before; moved.y = 0;
            Vector3 intended = velocity * Time.deltaTime;
            if (intended.sqrMagnitude > 1e-8f && moved.sqrMagnitude < intended.sqrMagnitude * 0.25f) velocity = moved / Time.deltaTime;

            // camera height, head bob and landing dip
            landDip = Mathf.MoveTowards(landDip, 0f, 1.2f * Time.deltaTime);
            float hs = new Vector3(velocity.x, 0, velocity.z).magnitude;
            if (grounded && hs > 0.5f) bobTime += Time.deltaTime * hs * 1.4f;
            float bob = grounded ? Mathf.Sin(bobTime) * 0.025f * Mathf.Clamp01(hs / MoveSpeed) : 0f;
            float eye = Crouching ? CrouchEye : StandEye;
            Vector3 lp = CameraRoot.localPosition;
            lp.y = Mathf.Lerp(lp.y, eye + bob - landDip, 14f * Time.deltaTime);
            CameraRoot.localPosition = lp;
        }

        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            Rigidbody rb = hit.collider.attachedRigidbody;
            if (!rb || rb.isKinematic || hit.moveDirection.y < -0.3f) return;
            Vector3 push = new Vector3(hit.moveDirection.x, 0, hit.moveDirection.z);
            rb.AddForceAtPosition(push * (PushPower * Mathf.Max(velocity.magnitude, 1f)), hit.point, ForceMode.Impulse);
        }
    }
}
