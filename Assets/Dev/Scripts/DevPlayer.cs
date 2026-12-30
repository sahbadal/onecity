using OneCity.Npc;
using UnityEngine;
using UnityEngine.InputSystem;

namespace OneCity.Dev
{
    // A simple player to try the crowd with. Games bring their own. Make it larger for a city that is larger than life.
    [RequireComponent(typeof(CharacterController))]
    public sealed class DevPlayer : MonoBehaviour
    {
        private const float EyeHeight = 1.65f;
        private const float Gravity = -20f;
        private const float TurnSpeed = 10f;
        private const float SpeedSmoothing = 0.1f;

        [SerializeField] private float _walkSpeed = 1.6f;
        [SerializeField] private float _runSpeed = 4.2f;
        [SerializeField] private float _mouseSpeed = 0.12f;
        [SerializeField] private float _cameraDistance = 3.6f;

        private readonly RaycastHit[] _hits = new RaycastHit[16];
        private CharacterController _controller;
        private Transform _camera;
        private Renderer[] _body;
        private Animator _animator;
        private PlayerTalk _talk;
        private Vector3 _start;
        private float _size;
        private float _yaw;
        private float _pitch = 12f;
        private float _fall;
        private bool _isFirstPerson;

        private void Start()
        {
            _controller = GetComponent<CharacterController>();
            _talk = GetComponent<PlayerTalk>();
            _animator = GetComponentInChildren<Animator>();
            _body = GetComponentsInChildren<Renderer>();
            _camera = Camera.main.transform;
            _size = transform.localScale.y;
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
                foreach (Renderer part in _body)
                    part.enabled = !_isFirstPerson;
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
            Vector3 direction = Vector3.ClampMagnitude(Quaternion.Euler(0f, _yaw, 0f) * new Vector3(side, 0f, ahead), 1f);

            _fall = _controller.isGrounded ? -2f : _fall + Gravity * _size * Time.deltaTime;
            float speed = keys.leftShiftKey.isPressed ? _runSpeed : _walkSpeed;
            _controller.Move((direction * (speed * _size) + Vector3.up * _fall) * Time.deltaTime);
            Turn(direction);
            if (_animator != null)
                _animator.SetFloat("Speed", direction.magnitude * speed, SpeedSmoothing, Time.deltaTime);

            if (transform.position.y > _start.y - 20f)
                return;
            _controller.enabled = false;
            transform.position = _start;
            _controller.enabled = true;
            _fall = 0f;
        }

        // Where it walks, or towards the person it talks with.
        private void Turn(Vector3 direction)
        {
            if (direction.sqrMagnitude < 0.01f && _talk != null && _talk.IsTalking)
                direction = _talk.PersonPosition - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction), TurnSpeed * Time.deltaTime);
        }

        // Walls stop the camera, people do not. A cast ignores the player's own collider, because it starts inside.
        private float FindRoomBehind(Vector3 eyes, Vector3 back, float distance)
        {
            int count = Physics.SphereCastNonAlloc(eyes, 0.2f, back, _hits, distance);
            for (int i = 0; i < count; i++)
            {
                if (_hits[i].distance > 0f && _hits[i].distance < distance && _hits[i].collider.GetComponentInParent<PedestrianBody>() == null)
                    distance = _hits[i].distance;
            }
            return distance;
        }

        private void LateUpdate()
        {
            Quaternion view = Quaternion.Euler(_pitch, _yaw, 0f);
            Vector3 eyes = transform.position + Vector3.up * (EyeHeight * _size);
            float distance = _isFirstPerson ? 0f : _cameraDistance * _size;
            if (distance > 0f)
                distance = FindRoomBehind(eyes, view * Vector3.back, distance);
            _camera.SetPositionAndRotation(eyes + view * Vector3.back * distance, view);
        }
    }
}
