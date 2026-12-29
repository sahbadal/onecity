using OneCity.Npc;
using UnityEngine;
using UnityEngine.InputSystem;

namespace OneCity.Dev
{
    // Shows how much of the crowd is drawn and what the people nearby are doing.
    public sealed class CrowdView : MonoBehaviour
    {
        private const float LabelDistance = 18f;

        private PedestrianSystem _pedestrians;
        private CrowdAlarm _alarm;
        private DevPlayer _player;
        private bool _hasLabels = true;
        private float _frameTime = 1f / 60f;

        private void Start()
        {
            _pedestrians = FindFirstObjectByType<PedestrianSystem>();
            _alarm = FindFirstObjectByType<CrowdAlarm>();
            _player = FindFirstObjectByType<DevPlayer>();
        }

        private void Update()
        {
            _frameTime = Mathf.Lerp(_frameTime, Time.unscaledDeltaTime, 0.05f);
            Keyboard keys = Keyboard.current;
            if (keys == null || _pedestrians == null)
                return;

            if (keys.lKey.wasPressedThisFrame)
                _hasLabels = !_hasLabels;
            if (keys.digit1Key.wasPressedThisFrame)
                _pedestrians.Platform = CrowdPlatform.Desktop;
            if (keys.digit2Key.wasPressedThisFrame)
                _pedestrians.Platform = CrowdPlatform.Mobile;
            if (keys.fKey.wasPressedThisFrame && _alarm != null)
                SetOffAhead();
        }

        // The alarm goes off just in front of the player, wherever that is, with a ball to show the place.
        private void SetOffAhead()
        {
            Transform view = Camera.main.transform;
            Vector3 ahead = new Vector3(view.forward.x, 0f, view.forward.z).normalized;
            Vector3 player = _player != null ? _player.transform.position : view.position;
            _alarm.transform.position = player + ahead * 6f;
            _alarm.SetOff();

            GameObject ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(ball.GetComponent<Collider>());
            ball.transform.position = _alarm.transform.position + Vector3.up;
            ball.GetComponent<Renderer>().material.color = Color.red;
            Destroy(ball, _alarm.Seconds);
        }

        private int CountReacting()
        {
            int reacting = 0;
            for (int i = 0; i < _pedestrians.Count; i++)
            {
                Pedestrian person = _pedestrians.GetPerson(i, out _);
                if (person.IsFleeing || person.Activity == PedestrianActivity.Watching)
                    reacting++;
            }
            return reacting;
        }

        private void OnGUI()
        {
            if (_pedestrians == null || _pedestrians.Count == 0)
                return;

            GUI.Box(new Rect(10, 85, 260, 150),
                $"Drawn: {_pedestrians.DrawnCount} of {_pedestrians.Count}, full detail: {_pedestrians.FullDetailCount}\n"
                + $"Limits: {_pedestrians.Platform}    {1f / _frameTime:0} fps, using {_pedestrians.DrawnShare:P0}\n"
                + $"Running or watching danger: {CountReacting()}\n\n"
                + "WASD move, Shift run, V camera\nL names, F alarm\n1 PC limits, 2 Quest limits\nEsc mouse free");
            if (_hasLabels && Event.current.type == EventType.Repaint)
                DrawLabels();
        }

        private void DrawLabels()
        {
            Camera view = Camera.main;
            for (int i = 0; i < _pedestrians.Count; i++)
            {
                Pedestrian person = _pedestrians.GetPerson(i, out PedestrianBody body);
                if (body == null || person.IsInside)
                    continue;
                Vector3 point = view.WorldToScreenPoint(person.Position + Vector3.up * 2f);
                if (point.z <= 0f || point.z > LabelDistance)
                    continue;
                GUI.Box(new Rect(point.x - 85f, Screen.height - point.y - 40f, 170f, 38f), $"{person.Resident.Name}\n{person.Describe()}");
            }
        }
    }
}
