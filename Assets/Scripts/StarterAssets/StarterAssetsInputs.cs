using UnityEngine;
using UnityEngine.InputSystem;

namespace StarterAssets
{
    // Reads keyboard/mouse input directly with the Input System (no .inputactions asset needed).
    [DefaultExecutionOrder(-100)]
    public class StarterAssetsInputs : MonoBehaviour
    {
        [Header("Character Input Values")]
        public Vector2 move;
        public Vector2 look;
        public bool jump;
        public bool sprint;
        public bool crouch;
        public bool shoot;
        public bool zoom;

        InputAction moveAction, lookAction, jumpAction, crouchAction, sprintAction, shootAction, zoomAction;

        void Awake()
        {
            moveAction = new InputAction("Move", InputActionType.Value);
            moveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            moveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");

            lookAction = new InputAction("Look", InputActionType.Value, "<Mouse>/delta");
            jumpAction = new InputAction("Jump", InputActionType.Button, "<Keyboard>/space");
            crouchAction = new InputAction("Crouch", InputActionType.Button, "<Keyboard>/leftCtrl");
            crouchAction.AddBinding("<Keyboard>/c");
            sprintAction = new InputAction("Sprint", InputActionType.Button, "<Keyboard>/leftShift");
            shootAction = new InputAction("Shoot", InputActionType.Button, "<Mouse>/leftButton");
            zoomAction = new InputAction("Zoom", InputActionType.Button, "<Mouse>/rightButton");

            shootAction.started += _ => ShootInput(true);
            shootAction.canceled += _ => ShootInput(false);
            zoomAction.started += _ => ZoomInput(true);
            zoomAction.canceled += _ => ZoomInput(false);
        }

        void OnEnable()
        {
            moveAction.Enable(); lookAction.Enable(); jumpAction.Enable();
            sprintAction.Enable(); crouchAction.Enable(); shootAction.Enable(); zoomAction.Enable();
        }

        void OnDisable()
        {
            moveAction.Disable(); lookAction.Disable(); jumpAction.Disable();
            sprintAction.Disable(); crouchAction.Disable(); shootAction.Disable(); zoomAction.Disable();
        }

        void Start()
        {
            SetCursorState(true);
        }

        [System.NonSerialized] public Vector2 touchMove;
        [System.NonSerialized] public bool touchJump, touchSprint;
        Vector2 touchLook;
        bool touch;

        // Phones: the on-screen controls replace the mouse (touches can also show up as mouse clicks).
        public void UseTouch()
        {
            touch = true;
            lookAction.Disable(); shootAction.Disable(); zoomAction.Disable();
        }

        public void AddTouchLook(Vector2 delta) { touchLook += delta; }

        void Update()
        {
            if (touch)
            {
                move = touchMove;
                look = touchLook * 1.3f;
                touchLook = Vector2.zero;
                jump = touchJump;
                sprint = touchSprint;
                return;
            }
            move = moveAction.ReadValue<Vector2>();
            look = lookAction.ReadValue<Vector2>();
            jump = jumpAction.IsPressed();
            sprint = sprintAction.IsPressed();
            crouch = crouchAction.IsPressed();
        }

        public void ShootInput(bool newShootState) { shoot = newShootState; }
        public void ZoomInput(bool newZoomState) { zoom = newZoomState; }

        public void SetCursorState(bool newState)
        {
            if (GameSettings.Touch) return;
            Cursor.lockState = newState ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !newState;
        }

        void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus && this && enabled && FindFirstObjectByType<PlayerHealth>() != null)
                SetCursorState(true);
        }
    }
}
