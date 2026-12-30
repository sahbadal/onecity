using System.Text;
using UnityEngine;

namespace OneCity.Npc
{
    // Words above someone's head. Made of plain scene objects, so it works in VR too.
    internal sealed class SpeechBubble
    {
        private const int LineLength = 26;
        private const int TexturePixels = 32;
        private const int CornerPixels = 14;
        private const float LetterSize = 0.018f;
        private const float Padding = 0.09f;
        private const float NormalDistance = 4f;

        private static Sprite s_sprite;

        private readonly GameObject _root;
        private readonly TextMesh _text;
        private readonly MeshRenderer _textRenderer;
        private readonly SpriteRenderer _back;
        private float _hideAt;
        private float _shownAt;

        public SpeechBubble(Transform parent)
        {
            _root = new GameObject("Speech");
            _root.transform.SetParent(parent, false);
            _back = new GameObject("Back").AddComponent<SpriteRenderer>();
            _back.transform.SetParent(_root.transform, false);
            _back.sprite = GetSprite();
            _back.drawMode = SpriteDrawMode.Sliced;
            _back.color = new Color(1f, 1f, 1f, 0.94f);

            var words = new GameObject("Words");
            words.transform.SetParent(_root.transform, false);
            words.transform.localPosition = new Vector3(0f, 0f, -0.01f);
            // Adding the text also adds its renderer.
            _text = words.AddComponent<TextMesh>();
            _textRenderer = words.GetComponent<MeshRenderer>();
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _text.font = font;
            _textRenderer.sharedMaterial = font.material;
            _text.fontSize = 48;
            _text.characterSize = LetterSize;
            _text.anchor = TextAnchor.MiddleCenter;
            _text.alignment = TextAlignment.Center;
            _text.color = new Color(0.08f, 0.09f, 0.12f);
            _root.SetActive(false);
        }

        public PedestrianBody Body { get; private set; }
        public bool IsFree => Body == null;

        public void Show(PedestrianBody body, string text, float seconds, float now)
        {
            Body = body;
            _text.text = Wrap(text);
            _hideAt = now + seconds;
            _shownAt = now;
        }

        public void Hide()
        {
            Body = null;
            _root.SetActive(false);
        }

        // After all bodies have moved.
        public void Update(Camera viewer, float now)
        {
            if (Body == null)
                return;
            if (now >= _hideAt || viewer == null || !Body.gameObject.activeSelf)
            {
                Hide();
                return;
            }

            _root.SetActive(true);
            Transform view = viewer.transform;
            Vector3 position = Body.SpeechPoint;
            Vector3 away = position - view.position;
            float distance = away.magnitude;
            // Grows a little with the distance, so that it stays readable, and pops up at the start.
            float size = Body.Scale * Mathf.Clamp(distance / (NormalDistance * Body.Scale), 0.7f, 2f) * Mathf.SmoothStep(0.4f, 1f, (now - _shownAt) * 7f);
            _root.transform.localScale = Vector3.one * size;
            // The nearest bubble is on top.
            _back.sortingOrder = 1000 - 2 * Mathf.Min(400, Mathf.RoundToInt(distance * 5f));
            _textRenderer.sortingOrder = _back.sortingOrder + 1;
            Bounds words = _textRenderer.localBounds;
            _back.size = new Vector2(words.size.x + Padding * 2f, words.size.y + Padding * 1.6f);
            position += Vector3.up * (_back.size.y * 0.5f * size);
            // Upright, also when the player looks up or tilts the head.
            _root.transform.SetPositionAndRotation(position, Quaternion.LookRotation(new Vector3(away.x, 0f, away.z)));
        }

        internal static string Wrap(string text)
        {
            var result = new StringBuilder();
            int length = 0;
            foreach (string word in text.Split(' '))
            {
                if (length > 0 && length + word.Length + 1 > LineLength)
                {
                    result.Append('\n');
                    length = 0;
                }
                else if (length > 0)
                {
                    result.Append(' ');
                    length++;
                }
                result.Append(word);
                length += word.Length;
            }
            return result.ToString();
        }

        private static Sprite GetSprite()
        {
            if (s_sprite != null)
                return s_sprite;
            var texture = new Texture2D(TexturePixels, TexturePixels, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.DontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[TexturePixels * TexturePixels];
            for (int y = 0; y < TexturePixels; y++)
            {
                for (int x = 0; x < TexturePixels; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Max(CornerPixels - x - 0.5f, x + 0.5f - (TexturePixels - CornerPixels)));
                    float dy = Mathf.Max(0f, Mathf.Max(CornerPixels - y - 0.5f, y + 0.5f - (TexturePixels - CornerPixels)));
                    float alpha = Mathf.Clamp01(CornerPixels - Mathf.Sqrt(dx * dx + dy * dy));
                    pixels[y * TexturePixels + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            s_sprite = Sprite.Create(texture, new Rect(0f, 0f, TexturePixels, TexturePixels), new Vector2(0.5f, 0.5f), 180f, 0,
                SpriteMeshType.FullRect, Vector4.one * CornerPixels);
            s_sprite.hideFlags = HideFlags.DontSave;
            return s_sprite;
        }
    }
}
