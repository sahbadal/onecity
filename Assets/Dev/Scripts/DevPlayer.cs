using UnityEngine;
using UnityEngine.InputSystem;

namespace OneCity.Dev
{
    // A simple player to try the crowd with. Games bring their own.
    [RequireComponent(typeof(CharacterController))]
    public sealed class DevPlayer : MonoBehaviour
    {
        private const float EyeHeight = 1.65f;
        private const float Gravity = -20f;

        [SerializeField] private float _walkSpeed = 2.5f;
        [SerializeField] private float _runSpeed = 7f;
        [SerializeField] private float _mouseSpeed = 0.12f;
        [SerializeField] private float _cameraDistance = 4f;

        private CharacterController _controller;
        private Transform _camera;
        private Renderer _body;
        private Vector3 _start;
        private float _yaw;
        private float _pitch = 12f;
        private float _fall;
        private bool _isFirstPerson;

        private void Start()
        {
            _controller = GetComponent<CharacterController>();
            _body = GetComponentInChildren<Renderer>();
            _camera = Camera.main.transform;
            _yaw = _camera.eulerAngles.y;
            _start = transform.position;
            Cursor.lockState = CursorLockMode.Locked;
        }

        private void Update()
        {
            Keyboard keys = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (keys == null || mouse == null)
                return;

            if (keys.escapeKey.wasPressedThisFrame)
                Cursor.lockState = CursorLockMode.None;
            else if (mouse.leftButton.wasPressedThisFrame)
                Cursor.lockState = CursorLockMode.Locked;
            if (keys.vKey.wasPressedThisFrame)
            {
                _isFirstPerson = !_isFirstPerson;
                _body.enabled = !_isFirstPerson;
            }

            if (Cursor.lockState == CursorLockMode.Locked)
            {
                Vector2 look = mouse.delta.ReadValue() * _mouseSpeed;
                _yaw += look.x;
                _pitch = Mathf.Clamp(_pitch - look.y, -60f, 75f);
            }
            Move(keys);
        }

        private void Move(Keyboard keys)
        {
            float side = (keys.dKey.isPressed ? 1f : 0f) - (keys.aKey.isPressed ? 1f : 0f);
            float ahead = (keys.wKey.isPressed ? 1f : 0f) - (keys.sKey.isPressed ? 1f : 0f);
            Quaternion facing = Quaternion.Euler(0f, _yaw, 0f);
            Vector3 direction = Vector3.ClampMagnitude(facing * new Vector3(side, 0f, ahead), 1f);

            _fall = _controller.isGrounded ? -2f : _fall + Gravity * Time.deltaTime;
            float speed = keys.leftShiftKey.isPressed ? _runSpeed : _walkSpeed;
            _controller.Move((direction * speed + Vector3.up * _fall) * Time.deltaTime);
            transform.rotation = facing;

            if (transform.position.y > _start.y - 20f)
                return;
            _controller.enabled = false;
            transform.position = _start;
            _controller.enabled = true;
            _fall = 0f;
        }

        private void LateUpdate()
        {
            Quaternion view = Quaternion.Euler(_pitch, _yaw, 0f);
            Vector3 eyes = transform.position + Vector3.up * EyeHeight;
            float distance = _isFirstPerson ? 0f : _cameraDistance;
            // Starts inside the player's own collider, which such a cast ignores.
            if (distance > 0f && Physics.SphereCast(eyes, 0.2f, view * Vector3.back, out RaycastHit hit, distance))
                distance = hit.distance;
            _camera.SetPositionAndRotation(eyes + view * Vector3.back * distance, view);
        }
    }
}
