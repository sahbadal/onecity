using System;
using UnityEditor;
using UnityEngine;

namespace OneCity.Npc.Editor
{
    public sealed class CharacterMakerWindow : EditorWindow
    {
        private const string Help =
            "Make one folder with two folders in it: Models for characters and Animations for animations, for example from Mixamo.\n" +
            "Controllers, Prefabs, Materials and Textures are made next to them.\n\n" +
            "Needed: one or more characters, an Idle and a Walk animation.\n" +
            "Optional: Run, Sit, Talk, Listen, Wave, Buy, Look, Wait, Work, Watch. The file name tells what it is for.";

        private DefaultAsset _folder;
        private PedestrianSettings _settings;
        private string _message;
        private MessageType _messageType;

        [MenuItem("Window/OneCity/Character Maker")]
        private static void Open() => GetWindow<CharacterMakerWindow>("Character Maker");

        private void OnGUI()
        {
            EditorGUILayout.HelpBox(Help, MessageType.Info);
            _folder = (DefaultAsset)EditorGUILayout.ObjectField("Folder", _folder, typeof(DefaultAsset), false);
            _settings = (PedestrianSettings)EditorGUILayout.ObjectField("Pedestrian Settings", _settings, typeof(PedestrianSettings), false);

            string path = _folder != null ? AssetDatabase.GetAssetPath(_folder) : "";
            bool isReady = AssetDatabase.IsValidFolder(path) && _settings != null && !Application.isPlaying;
            using (new EditorGUI.DisabledScope(!isReady))
            {
                if (GUILayout.Button("Make characters", GUILayout.Height(32f)))
                    Make(path);
            }

            if (_message != null)
                EditorGUILayout.HelpBox(_message, _messageType);
        }

        private void Make(string path)
        {
            try
            {
                _message = CharacterMaker.Make(path, _settings);
                _messageType = MessageType.Info;
            }
            catch (InvalidOperationException exception)
            {
                _message = exception.Message;
                _messageType = MessageType.Error;
            }
        }
    }
}
