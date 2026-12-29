using System.Collections.Generic;
using UnityEngine;

namespace OneCity.Npc
{
    internal sealed class PedestrianBodyPool
    {
        private readonly List<GameObject> _characters = new List<GameObject>();
        private readonly List<Stack<PedestrianBody>> _free = new List<Stack<PedestrianBody>>();
        private readonly Transform _parent;

        public PedestrianBodyPool(IReadOnlyList<GameObject> characters, Transform parent)
        {
            _parent = parent;
            for (int i = 0; i < characters.Count; i++)
            {
                if (characters[i] != null)
                    _characters.Add(characters[i]);
            }

            for (int i = 0; i < Mathf.Max(1, _characters.Count); i++)
                _free.Add(new Stack<PedestrianBody>());
        }

        public int CharacterCount => _free.Count;

        public PedestrianBody Get(int index)
        {
            if (_free[index].Count > 0)
            {
                PedestrianBody reused = _free[index].Pop();
                reused.gameObject.SetActive(true);
                return reused;
            }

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
