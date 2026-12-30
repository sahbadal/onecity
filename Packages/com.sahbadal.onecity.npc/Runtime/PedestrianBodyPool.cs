using System.Collections.Generic;
using UnityEngine;

namespace OneCity.Npc
{
    internal sealed class PedestrianBodyPool
    {
        private readonly List<GameObject> _characters = new List<GameObject>();
        private readonly List<Stack<PedestrianBody>> _free = new List<Stack<PedestrianBody>>();
        private readonly Transform _parent;
        private readonly int[] _made;

        public PedestrianBodyPool(PedestrianSettings settings, Transform parent)
        {
            _parent = parent;
            foreach (GameObject character in settings.Characters)
            {
                if (character != null)
                    _characters.Add(character);
            }
            CommonCount = Mathf.Max(1, _characters.Count);
            // Characters that only some kinds of people use come after those for everybody.
            foreach (NpcMind mind in settings.Minds)
            {
                if (mind == null)
                    continue;
                foreach (GameObject character in mind.Characters)
                {
                    if (character != null && !_characters.Contains(character))
                        _characters.Add(character);
                }
            }

            for (int i = 0; i < Mathf.Max(1, _characters.Count); i++)
                _free.Add(new Stack<PedestrianBody>());
            _made = new int[_free.Count];
        }

        /// <summary>The first so many characters are for everybody.</summary>
        public int CommonCount { get; }
        public IReadOnlyList<GameObject> Characters => _characters;

        public bool HasFree(int index) => _free[index].Count > 0;

        /// <summary>Makes one body for later, so that nobody has to be made while the player looks. Does nothing once there are enough.</summary>
        public void PrepareOne(int maxVisible)
        {
            const float reserve = 0.5f;
            int wanted = Mathf.CeilToInt(maxVisible * reserve / _free.Count);
            for (int i = 0; i < _free.Count; i++)
            {
                if (_made[i] >= wanted)
                    continue;
                PedestrianBody body = Create(i);
                body.gameObject.SetActive(false);
                _free[i].Push(body);
                return;
            }
        }

        public PedestrianBody Get(int index)
        {
            if (_free[index].Count > 0)
            {
                PedestrianBody reused = _free[index].Pop();
                reused.gameObject.SetActive(true);
                return reused;
            }
            return Create(index);
        }

        private PedestrianBody Create(int index)
        {
            _made[index]++;
            GameObject created = _characters.Count > 0 ? Object.Instantiate(_characters[index], _parent) : CreateCapsule();
            if (!created.TryGetComponent(out PedestrianBody body))
                body = created.AddComponent<PedestrianBody>();
            body.CharacterIndex = index;
            return body;
        }

        public void Release(PedestrianBody body)
        {
            body.ResetAttention();
            body.Rest();
            body.gameObject.SetActive(false);
            _free[body.CharacterIndex].Push(body);
        }

        private GameObject CreateCapsule()
        {
            var root = new GameObject("Pedestrian");
            root.transform.SetParent(_parent, false);
            AddShape(root, PrimitiveType.Capsule, new Vector3(0f, 0.85f, 0f), new Vector3(0.45f, 0.85f, 0.45f));

            // The nose hangs on a head that can turn.
            var head = new GameObject("Head");
            head.transform.SetParent(root.transform, false);
            head.transform.localPosition = new Vector3(0f, 1.45f, 0f);
            AddShape(head, PrimitiveType.Cube, new Vector3(0f, 0f, 0.22f), new Vector3(0.12f, 0.1f, 0.16f));
            return root;
        }

        private static void AddShape(GameObject root, PrimitiveType type, Vector3 position, Vector3 scale)
        {
            GameObject shape = GameObject.CreatePrimitive(type);
            Object.Destroy(shape.GetComponent<Collider>());
            shape.transform.SetParent(root.transform, false);
            shape.transform.localPosition = position;
            shape.transform.localScale = scale;
        }
    }
}
