using System.Collections.Generic;
using OneCity.Core;
using UnityEngine;

namespace OneCity.Npc
{
    [AddComponentMenu("OneCity/Pedestrian System")]
    [DisallowMultipleComponent]
    public sealed class PedestrianSystem : MonoBehaviour
    {
        private const float CloseToViewer = 6f;
        private const int SpawnAttempts = 8;

        [SerializeField] private PathNetwork _network;
        [SerializeField] private PedestrianSettings _settings;

        [Tooltip("Whose eyes to hide arrivals from. Empty = the main camera.")]
        [SerializeField] private Camera _viewer;

        private readonly List<PedestrianBody> _bodies = new List<PedestrianBody>();
        private readonly Plane[] _viewPlanes = new Plane[6];

        private CityWorld _world;
        private PathGraph _graph;
        private PedestrianSimulation _simulation;
        private PedestrianBodyPool _pool;
        private Camera _activeViewer;
        private float _changeBudget;
        private bool _fillNow;

        public int Count => _simulation?.Count ?? 0;

        private void Start()
        {
            _world = CityWorld.Active;
            string problem = FindProblem();
            if (problem != null)
            {
                Debug.LogError($"[OneCity] '{name}' cannot start: {problem}", this);
                enabled = false;
                return;
            }

            _simulation = new PedestrianSimulation(_graph, _settings.WalkingSide, _settings.MinSpeed, _settings.MaxSpeed,
                _settings.BodyRadius, System.Environment.TickCount);
            _simulation.SetFixedObstacles(_network);
            _pool = new PedestrianBodyPool(_settings.Characters, transform);
            _world.Clock.TimeJumped += OnTimeJumped;
            _fillNow = true;
        }

        private void OnDestroy()
        {
            if (_simulation != null)
                _world.Clock.TimeJumped -= OnTimeJumped;
        }

        private void Update()
        {
            UpdateViewer();
            MatchPopulation();

            _simulation.ClearObstacles();
            IReadOnlyList<CrowdObstacle> obstacles = CrowdObstacle.Active;
            for (int i = 0; i < obstacles.Count; i++)
                _simulation.AddObstacle(obstacles[i].transform.position, obstacles[i].Radius);

            _simulation.Step(Time.deltaTime);

            for (int i = 0; i < _bodies.Count; i++)
                _bodies[i].Show(_simulation[i]);
        }

        private string FindProblem()
        {
            if (_world == null)
                return "there is no City World. Add one from GameObject > OneCity > City World.";
            if (_network == null)
                return "no Path Network is assigned. Add one from GameObject > OneCity > Path Network.";
            if (_settings == null)
                return "no Pedestrian Settings are assigned. Create them from Assets > Create > OneCity.";

            _graph = _network.BuildGraph();
            if (_network.LinkCount == 0)
                return $"'{_network.name}' has no paths. Add an Auto Footpath to it and press Generate, or draw paths in the Scene view.";
            return null;
        }

        private void OnTimeJumped() => _fillNow = true;

        private void MatchPopulation()
        {
            int target = Mathf.Min(_world.TargetPopulation, _settings.MaxPedestrians);

            for (int i = Count - 1; i >= 0; i--)
            {
                ref readonly Pedestrian person = ref _simulation[i];
                if (person.HasLeft || (person.IsLeaving && IsHidden(person.Position)))
                    Remove(i);
            }

            if (_fillNow)
            {
                _fillNow = false;
                while (Count > target)
                    Remove(Random.Range(0, Count));
                for (int i = 0; i < Count; i++)
                    _simulation.CancelLeave(i);
                for (int tries = (target - Count) * 4; Count < target && tries > 0; tries--)
                    Add(Random.Range(0, _graph.NodeCount), true);
                return;
            }

            _changeBudget = Mathf.Min(_changeBudget + _settings.ChangesPerSecond * Time.deltaTime, _settings.ChangesPerSecond);
            while (_changeBudget >= 1f)
            {
                int staying = Count - _simulation.LeavingCount;
                if (staying == target)
                    break;

                _changeBudget -= 1f;
                if (staying > target)
                    _simulation.Leave(Random.Range(0, Count));
                else if (Count < _settings.MaxPedestrians)
                    AddOutOfSight();
            }
        }

        private void AddOutOfSight()
        {
            for (int i = 0; i < SpawnAttempts; i++)
            {
                int node = Random.Range(0, _graph.NodeCount);
                if (IsHidden(_graph.GetPosition(node)) && Add(node, false))
                    return;
            }

            if (_graph.EntranceCount > 0)
                Add(_graph.GetEntrance(Random.Range(0, _graph.EntranceCount)), false);
        }

        private bool Add(int node, bool alongPath)
        {
            if (!(alongPath ? _simulation.TryAddAlongPath(node) : _simulation.TryAddAtNode(node)))
                return false;

            _bodies.Add(_pool.Get());
            return true;
        }

        private void Remove(int index)
        {
            _pool.Release(_bodies[index]);
            int last = _bodies.Count - 1;
            _bodies[index] = _bodies[last];
            _bodies.RemoveAt(last);
            _simulation.RemoveAt(index);
        }

        private void UpdateViewer()
        {
            _activeViewer = _viewer != null ? _viewer : Camera.main;
            if (_activeViewer != null)
                GeometryUtility.CalculateFrustumPlanes(_activeViewer, _viewPlanes);
        }

        private bool IsHidden(Vector3 position)
        {
            if (_activeViewer == null)
                return true;

            float distance = Vector3.Distance(position, _activeViewer.transform.position);
            if (distance > _settings.HiddenDistance)
                return true;

            // Larger than a person, because each VR eye sees a little past the camera's own view.
            var bounds = new Bounds(position + Vector3.up, new Vector3(3f, 3f, 3f));
            return distance > CloseToViewer && !GeometryUtility.TestPlanesAABB(_viewPlanes, bounds);
        }
    }
}
