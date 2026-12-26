using OneCity.Core;
using UnityEngine;

namespace OneCity.Dev
{
    // Temporary stand-in for real NPCs: shows the target population as capsules.
    public sealed class CrowdPreview : MonoBehaviour
    {
        [SerializeField, Min(1)] private int _maxVisible = 500;
        [SerializeField, Min(1f)] private float _areaSize = 40f;

        private GameObject[] _people;
        private int _visible;

        private void Start()
        {
            _people = new GameObject[_maxVisible];
            var random = new System.Random(7);

            for (int i = 0; i < _people.Length; i++)
            {
                GameObject person = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                Destroy(person.GetComponent<Collider>());
                person.transform.SetParent(transform, false);
                float x = ((float)random.NextDouble() - 0.5f) * _areaSize;
                float z = ((float)random.NextDouble() - 0.5f) * _areaSize;
                person.transform.localPosition = new Vector3(x, 0.9f, z);
                person.transform.localScale = new Vector3(0.45f, 0.9f, 0.45f);
                person.SetActive(false);
                _people[i] = person;
            }
        }

        private void Update()
        {
            CityWorld world = CityWorld.Active;
            int target = world == null ? 0 : Mathf.Min(world.TargetPopulation, _people.Length);

            while (_visible < target)
                _people[_visible++].SetActive(true);
            while (_visible > target)
                _people[--_visible].SetActive(false);
        }

        private void OnGUI()
        {
            CityWorld world = CityWorld.Active;
            if (world != null)
                GUI.Box(new Rect(10, 10, 260, 50), $"{world.Clock}\nPeople: {world.TargetPopulation}");
        }
    }
}
