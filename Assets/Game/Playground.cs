using UnityEngine;
using UnityEngine.InputSystem;

namespace Mater
{
    public sealed class Playground : MonoBehaviour
    {
        public Camera view;
        public Transform actor;
        IGameServer server;
        CombatView combat;
        InputAction move;
        float yaw;
        float pitch = 38;
        float distance = 10;
        Vector2 orbit = new Vector2(0, 38);
        float targetDistance = 10;
        bool dragging;
        Vector2 cursorStart;

        void Awake()
        {
            move = InputSystem.actions.FindAction("Player/Move", true);
            combat = gameObject.AddComponent<CombatView>();
            ResetFight();
            UpdateCamera();
        }

        void ResetFight()
        {
            server = new LocalGameServer();
            combat.Bind(server, actor, view);
            actor.SetPositionAndRotation(server.Position, Quaternion.identity);
        }

        public static Vector3 RelativeMove(Vector2 axes, float yaw)
        {
            return Quaternion.Euler(0, yaw, 0) * new Vector3(axes.x, 0, axes.y);
        }

        void ReleaseCursor()
        {
            if (!dragging) return;
            dragging = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (Application.isFocused)
                Mouse.current?.WarpCursorPosition(cursorStart);
        }

        void OnDisable() => ReleaseCursor();

        void OnApplicationFocus(bool focused)
        {
            if (!focused) ReleaseCursor();
        }

        void ReadCamera(Mouse mouse, Gamepad pad, float dt)
        {
            if (mouse == null || (!mouse.rightButton.isPressed && !mouse.middleButton.isPressed))
                ReleaseCursor();
            else if (!dragging && (mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame))
            {
                cursorStart = mouse.position.ReadValue();
                dragging = true;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            else if (dragging && Cursor.lockState != CursorLockMode.Locked)
                ReleaseCursor();
            else if (dragging)
                orbit += Vector2.Scale(mouse.delta.ReadValue(), new Vector2(.2f, -.2f));

            if (mouse != null)
                targetDistance -= mouse.scroll.ReadValue().y * .012f;
            if (pad != null)
            {
                orbit += Vector2.Scale(pad.rightStick.ReadValue(), new Vector2(160, -100)) * dt;
                targetDistance += (pad.leftTrigger.ReadValue() - pad.rightTrigger.ReadValue()) * 9 * dt;
            }

            orbit.y = Mathf.Clamp(orbit.y, 18, 75);
            targetDistance = Mathf.Clamp(targetDistance, 4, 18);
            float blend = 1 - Mathf.Exp(-22 * dt);
            yaw = Mathf.Lerp(yaw, orbit.x, blend);
            pitch = Mathf.Lerp(pitch, orbit.y, blend);
            distance = Mathf.Lerp(distance, targetDistance, blend);
        }

        void Update()
        {
            var mouse = Mouse.current;
            ReadCamera(mouse, Gamepad.current, Time.deltaTime);
            var direction = RelativeMove(move.ReadValue<Vector2>(), yaw);
            Vector3? destination = null;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && !dragging)
            {
                var ray = view.ScreenPointToRay(mouse.position.ReadValue());
                if (new Plane(Vector3.up, 0).Raycast(ray, out float depth))
                {
                    var point = ray.GetPoint(depth);
                    if (Mathf.Max(Mathf.Abs(point.x), Mathf.Abs(point.z)) <= LocalGameServer.Limit)
                        destination = new Vector3(point.x, 0, point.z);
                }
            }

            var keys = Keyboard.current;
            var pad = Gamepad.current;
            if (keys?.rKey.wasPressedThisFrame == true || pad?.startButton.wasPressedThisFrame == true)
                ResetFight();

            bool attack = keys?.spaceKey.isPressed == true || pad?.buttonWest.isPressed == true;
            bool dodge = keys?.leftShiftKey.wasPressedThisFrame == true || pad?.buttonEast.wasPressedThisFrame == true;
            server.Step(new Intent(direction, destination, attack, dodge), Time.deltaTime);
            actor.SetPositionAndRotation(server.Position, Quaternion.LookRotation(server.Facing));
            combat.Render();
            UpdateCamera();
        }

        void UpdateCamera()
        {
            var rotation = Quaternion.Euler(pitch, yaw, 0);
            view.transform.SetPositionAndRotation(actor.position + Vector3.up -
                rotation * Vector3.forward * distance, rotation);
        }
    }
}
