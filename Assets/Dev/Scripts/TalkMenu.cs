using System.Text;
using OneCity.Npc;
using UnityEngine;
using UnityEngine.InputSystem;

namespace OneCity.Dev
{
    // Keys and a simple menu for talking with people. A game shows its own.
    public sealed class TalkMenu : MonoBehaviour
    {
        private const float Width = 420f;
        private const float LineHeight = 26f;

        private PlayerTalk _talk;
        private GUIStyle _style;

        private void Start() => _talk = FindFirstObjectByType<PlayerTalk>();

        private void Update()
        {
            Keyboard keys = Keyboard.current;
            if (keys == null || _talk == null)
                return;
            if (keys.eKey.wasPressedThisFrame)
            {
                if (_talk.IsTalking)
                    _talk.End();
                else
                    _talk.Begin();
                return;
            }
            for (int i = 0; _talk.IsTalking && i < _talk.Questions.Count && i < 9; i++)
            {
                if (keys[Key.Digit1 + i].wasPressedThisFrame)
                    _talk.Ask(i);
            }
        }

        private void OnGUI()
        {
            if (_talk == null)
                return;
            _style ??= new GUIStyle(GUI.skin.box) { fontSize = 18, alignment = TextAnchor.MiddleCenter, richText = true };
            _style.normal.textColor = Color.white;
            string text = Write(out int lines);
            if (lines == 0)
                return;
            float height = lines * LineHeight + 14f;
            GUI.Box(new Rect((Screen.width - Width) * 0.5f, Screen.height - height - 30f, Width, height), text, _style);
        }

        private string Write(out int lines)
        {
            lines = 0;
            if (!_talk.IsTalking)
            {
                if (_talk.Nearest == null)
                    return "";
                lines = 1;
                return "<b>E</b>  Baat karo";
            }

            var text = new StringBuilder($"<b>{_talk.Current.Person?.Name}</b>");
            for (int i = 0; i < _talk.Questions.Count && i < 9; i++)
                text.Append($"\n<b>{i + 1}</b>  {_talk.Questions[i].Text}");
            text.Append("\n<b>E</b>  Bye");
            lines = _talk.Questions.Count + 2;
            return text.ToString();
        }
    }
}
