using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace OneCity.Npc.Editor
{
    /// <summary>Makes simple phones, cups, snacks and bags, so that activities work without any models. Swap them for your own later.</summary>
    internal sealed class PropMaker
    {
        private readonly string _folder;

        public PropMaker(string folder) => _folder = folder;

        // Poses are where a palm is in natural animations of the same thing.
        public GameObject Phone() => Get("Phone", BuildPhone, "Prop Black", prop =>
            SetHold(prop, HoldStyle.InHand, new Vector3(0.1f, 1.2f, 0.27f), new Vector3(-0.75f, 0.2f, 0.6f), new Vector3(0.61f, 0.46f, 0.61f), isLookedAt: true));

        public GameObject PhoneAtEar() => Get("Phone At Ear", BuildPhone, "Prop Black", prop =>
            SetHold(prop, HoldStyle.InHand, new Vector3(0.17f, 1.45f, 0.12f), new Vector3(-0.35f, 0.92f, -0.1f), new Vector3(0.12f, -0.05f, -0.95f)));

        public GameObject PhoneCamera() => Get("Phone Camera", BuildPhone, "Prop Black", prop =>
            SetHold(prop, HoldStyle.InHand, new Vector3(0.06f, 1.55f, 0.4f), new Vector3(-0.15f, 1f, 0.1f), new Vector3(1f, 0.15f, 0f)));

        public GameObject Cup() => Get("Cup", BuildCup, "Prop White", prop =>
            SetHold(prop, HoldStyle.InHand, new Vector3(-0.12f, 1.17f, 0.24f), new Vector3(0.7f, 0f, 0.7f), Vector3.up, isLeftHand: true, biteSeconds: 3.5f,
                mouth: new Vector3(-0.03f, 1.49f, 0.2f)));

        public GameObject Snack() => Get("Snack", BuildSnack, "Prop Bread", prop =>
            SetHold(prop, HoldStyle.InHand, new Vector3(0.12f, 1.2f, 0.28f), new Vector3(-0.85f, 0.4f, 0.3f), new Vector3(0.3f, 0.85f, -0.3f), biteSeconds: 2.6f,
                mouth: new Vector3(0.03f, 1.49f, 0.18f)));

        public GameObject[] Bags() => new[]
        {
            Get("Bag Brown", BuildBag, "Prop Paper", prop => SetHold(prop, HoldStyle.Hanging, Vector3.zero, Vector3.forward, Vector3.up)),
            Get("Bag Green", BuildBag, "Prop Green", prop => SetHold(prop, HoldStyle.Hanging, Vector3.zero, Vector3.forward, Vector3.up))
        };

        private static void SetHold(SerializedObject prop, HoldStyle style, Vector3 hold, Vector3 fingers, Vector3 thumb, bool isLeftHand = false,
            bool isLookedAt = false, float biteSeconds = 0f, Vector3 mouth = default)
        {
            prop.FindProperty("_style").intValue = (int)style;
            prop.FindProperty("_leftHand").boolValue = isLeftHand;
            prop.FindProperty("_hold").vector3Value = hold;
            prop.FindProperty("_fingers").vector3Value = fingers;
            prop.FindProperty("_thumb").vector3Value = thumb;
            prop.FindProperty("_isLookedAt").boolValue = isLookedAt;
            prop.FindProperty("_biteSeconds").floatValue = biteSeconds;
            if (biteSeconds > 0f)
                prop.FindProperty("_mouth").vector3Value = mouth;
        }

        private GameObject Get(string propName, Action<MeshParts> build, string materialName, Action<SerializedObject> setUp)
        {
            string path = $"{_folder}/{propName}.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null)
                return existing;

            Directory.CreateDirectory(_folder);
            AssetDatabase.Refresh();
            var created = new GameObject(propName, typeof(MeshFilter), typeof(MeshRenderer), typeof(CarriedProp));
            try
            {
                created.GetComponent<MeshFilter>().sharedMesh = GetMesh(build);
                created.GetComponent<MeshRenderer>().sharedMaterial = GetMaterial(materialName);
                var prop = new SerializedObject(created.GetComponent<CarriedProp>());
                setUp(prop);
                prop.ApplyModifiedPropertiesWithoutUndo();
                return PrefabUtility.SaveAsPrefabAsset(created, path);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(created);
            }
        }

        // Things of the same shape share one mesh.
        private Mesh GetMesh(Action<MeshParts> build)
        {
            string meshName = build.Method.Name.Substring("Build".Length);
            string path = $"{_folder}/{meshName} Mesh.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null)
                return mesh;
            var parts = new MeshParts();
            build(parts);
            mesh = parts.ToMesh(meshName);
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        private Material GetMaterial(string materialName)
        {
            string path = $"{_folder}/{materialName}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null)
                return material;
            material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = GetColour(materialName), enableInstancing = true };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static Color GetColour(string materialName)
        {
            switch (materialName)
            {
                case "Prop Black": return new Color(0.05f, 0.05f, 0.06f);
                case "Prop White": return new Color(0.92f, 0.9f, 0.86f);
                case "Prop Bread": return new Color(0.78f, 0.5f, 0.2f);
                case "Prop Green": return new Color(0.2f, 0.5f, 0.3f);
                default: return new Color(0.62f, 0.45f, 0.28f);
            }
        }

        // Z is along the fingers, Y to the thumb and X away from the right palm.
        private static void BuildPhone(MeshParts parts) => parts.AddBox(new Vector3(-0.004f, 0f, 0.03f), new Vector3(0.009f, 0.072f, 0.15f));

        private static void BuildCup(MeshParts parts) => parts.AddTube(new Vector3(0f, -0.05f, 0f), new Vector3(0f, 0.06f, 0f), 0.03f, 0.04f);

        private static void BuildSnack(MeshParts parts) => parts.AddTube(new Vector3(0f, -0.03f, 0.02f), new Vector3(0f, 0.09f, 0.02f), 0.022f, 0.034f);

        private static void BuildBag(MeshParts parts)
        {
            parts.AddBox(new Vector3(0f, -0.31f, 0f), new Vector3(0.12f, 0.32f, 0.26f));
            parts.AddBox(new Vector3(0f, -0.075f, 0.07f), new Vector3(0.01f, 0.16f, 0.012f));
            parts.AddBox(new Vector3(0f, -0.075f, -0.07f), new Vector3(0.01f, 0.16f, 0.012f));
            parts.AddBox(new Vector3(0f, 0f, 0f), new Vector3(0.01f, 0.012f, 0.15f));
        }

        private sealed class MeshParts
        {
            private const int Sides = 10;

            private readonly List<Vector3> _vertices = new List<Vector3>();
            private readonly List<int> _triangles = new List<int>();

            public void AddBox(Vector3 centre, Vector3 size)
            {
                AddSide(centre, size, Vector3.right, Vector3.up, Vector3.forward);
                AddSide(centre, size, Vector3.up, Vector3.forward, Vector3.right);
                AddSide(centre, size, Vector3.forward, Vector3.right, Vector3.up);
            }

            public void AddTube(Vector3 bottom, Vector3 top, float bottomRadius, float topRadius)
            {
                for (int i = 0; i < Sides; i++)
                {
                    Vector3 a = OnCircle(i);
                    Vector3 b = OnCircle(i + 1);
                    AddFace(bottom + b * bottomRadius, top + b * topRadius, top + a * topRadius, bottom + a * bottomRadius);
                    AddFace(top, top + a * topRadius, top + b * topRadius);
                    AddFace(bottom, bottom + b * bottomRadius, bottom + a * bottomRadius);
                }
            }

            public Mesh ToMesh(string meshName)
            {
                var mesh = new Mesh { name = meshName };
                mesh.SetVertices(_vertices);
                mesh.SetTriangles(_triangles, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }

            private static Vector3 OnCircle(int index)
            {
                float angle = index * Mathf.PI * 2f / Sides;
                return new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            }

            private void AddSide(Vector3 centre, Vector3 size, Vector3 u, Vector3 v, Vector3 normal)
            {
                Vector3 halfU = Vector3.Scale(size, u) * 0.5f;
                Vector3 halfV = Vector3.Scale(size, v) * 0.5f;
                Vector3 halfN = Vector3.Scale(size, normal) * 0.5f;
                AddFacing(normal, centre + halfN - halfU - halfV, centre + halfN + halfU - halfV, centre + halfN + halfU + halfV, centre + halfN - halfU + halfV);
                AddFacing(-normal, centre - halfN - halfU - halfV, centre - halfN + halfU - halfV, centre - halfN + halfU + halfV, centre - halfN - halfU + halfV);
            }

            private void AddFacing(Vector3 normal, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), normal) > 0f)
                    AddFace(a, b, c, d);
                else
                    AddFace(d, c, b, a);
            }

            private void AddFace(params Vector3[] corners)
            {
                int first = _vertices.Count;
                _vertices.AddRange(corners);
                for (int i = 2; i < corners.Length; i++)
                {
                    _triangles.Add(first);
                    _triangles.Add(first + i - 1);
                    _triangles.Add(first + i);
                }
            }
        }
    }
}
