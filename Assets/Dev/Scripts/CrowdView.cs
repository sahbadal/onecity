using System;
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
        private CityEvent[] _events;
        private string _eventKeys = "";
        private bool _hasLabels;
        private PlayerTalk _talk;
        private float _frameTime = 1f / 60f;

        private void Start()
        {
            _pedestrians = FindFirstObjectByType<PedestrianSystem>();
            _alarm = FindFirstObjectByType<CrowdAlarm>();
            _player = FindFirstObjectByType<DevPlayer>();
            _talk = FindFirstObjectByType<PlayerTalk>();
            _events = FindObjectsByType<CityEvent>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            Array.Sort(_events, (a, b) => string.CompareOrdinal(a.name, b.name));
            for (int i = 0; i < _events.Length; i++)
                _eventKeys += $"\n{i + 3} {_events[i].name}";
        }

        private void Update()
        {
            _frameTime = Mathf.Lerp(_frameTime, Time.unscaledDeltaTime, 0.05f);
            Keyboard keys = Keyboard.current;
            if (keys == null || _pedestrians == null)
                return;

            if (keys.lKey.wasPressedThisFrame)
                _hasLabels = !_hasLabels;
            // During a talk the numbers are questions.
            if (_talk != null && _talk.IsTalking)
                return;
            if (keys.digit1Key.wasPressedThisFrame)
                _pedestrians.Platform = CrowdPlatform.Desktop;
            if (keys.digit2Key.wasPressedThisFrame)
                _pedestrians.Platform = CrowdPlatform.Mobile;
            if (keys.fKey.wasPressedThisFrame && _alarm != null)
                SetOffAhead();

            // The first event is on key 3.
            for (int i = 0; i < _events.Length && i < 7; i++)
            {
                if (keys[Key.Digit3 + i].wasPressedThisFrame)
                    Toggle(_events[i]);
            }
        }

        // The alarm goes off just in front of the player, wherever that is, with a ball to show the place.
        private void SetOffAhead()
        {
            _alarm.transform.position = FindAhead(6f);
            _alarm.SetOff();

            GameObject ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(ball.GetComponent<Collider>());
            ball.transform.position = _alarm.transform.position + Vector3.up;
            ball.GetComponent<Renderer>().material.color = Color.red;
            Destroy(ball, _alarm.Seconds);
        }

        private void Toggle(CityEvent cityEvent)
        {
            if (cityEvent.IsRunning)
            {
                cityEvent.StopEvent();
                return;
            }
            if (cityEvent.Event.IsEverywhere)
                cityEvent.StartEvent();
            else
                cityEvent.StartEventAt(FindAhead(9f));
        }

        private Vector3 FindAhead(float distance)
        {
            Transform view = Camera.main.transform;
            Vector3 ahead = new Vector3(view.forward.x, 0f, view.forward.z).normalized;
            Vector3 player = _player != null ? _player.transform.position : view.position;
            return player + ahead * distance;
        }

        private int CountReacting()
        {
            int reacting = 0;
            for (int i = 0; i < _pedestrians.Count; i++)
            {
                Pedestrian person = _pedestrians.GetPerson(i, out _);
                if (person.IsFleeing || person.Activity == PedestrianActivity.Watching || person.CurrentEvent != null)
                    reacting++;
            }
            return reacting;
        }

        private void OnGUI()
        {
            if (_pedestrians == null)
            {
                GUI.Box(new Rect(10, 85, 330, 45), "This city is empty.\nStop, then use Window > OneCity > Setup.");
                return;
            }

            GUI.Box(new Rect(10, 85, 260, 165 + _events.Length * 16),
                $"Drawn: {_pedestrians.DrawnCount} of {_pedestrians.Count}, full detail: {_pedestrians.FullDetailCount}\n"
                + $"Limits: {_pedestrians.Platform}    {1f / _frameTime:0} fps, using {_pedestrians.DrawnShare:P0}\n"
                + $"Reacting to something: {CountReacting()}\n\n"
                + "WASD move, Shift run, V camera\nL names, F alarm\n1 PC limits, 2 Quest limits\nEsc mouse free\n" + _eventKeys);
            if (_hasLabels && Event.current.type == EventType.Repaint)
                DrawLabels();
        }

        private void DrawLabels()
        {
            Camera view = Camera.main;
            for (int i = 0; i < _pedestrians.Count; i++)
            {
                Pedestrian person = _pedestrians.GetPerson(i, out PedestrianBody body);
                if (body == null || person.IsInside || person.IsWithPlayer)
                    continue;
                Vector3 point = view.WorldToScreenPoint(person.Position + Vector3.up * (2f * _pedestrians.PeopleSize));
                if (point.z <= 0f || point.z > LabelDistance)
                    continue;
                GUI.Box(new Rect(point.x - 85f, Screen.height - point.y - 40f, 170f, 38f), $"{person.Resident.Name}\n{person.Describe()}");
            }
        }
    }
}
