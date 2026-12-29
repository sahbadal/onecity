using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace OneCity.Npc.Editor
{
    /// <summary>Ready-made events to use as they are or to copy: rain, an explosion and a festival.</summary>
    public static class StarterEvents
    {
        public static List<CrowdEvent> LoadOrCreate(string folder)
        {
            var events = new List<CrowdEvent>
            {
                Get(folder, "Explosion", 30f, 6f, 9, 0.7f, 1f, false,
                    new CrowdEvent.Response { Behaviour = CrowdBehaviour.RunAway, Share = 55f },
                    new CrowdEvent.Response { Behaviour = CrowdBehaviour.StopHere, Share = 20f, Animation = "Scared", MinSeconds = 4f, MaxSeconds = 8f },
                    new CrowdEvent.Response { Behaviour = CrowdBehaviour.StopHere, Share = 25f, Animation = "Hide", MinSeconds = 6f, MaxSeconds = 12f }),
                Get(folder, "Festival", 70f, 0f, 2, 6f, 1f, true,
                    new CrowdEvent.Response { Behaviour = CrowdBehaviour.Gather, Share = 45f, Pace = 1.2f, Animation = "Cheer", MinSeconds = 25f, MaxSeconds = 70f },
                    new CrowdEvent.Response { Behaviour = CrowdBehaviour.Gather, Share = 15f, Pace = 1.2f, Animation = "Photo", MinSeconds = 15f, MaxSeconds = 40f, Props = new[] { new PropMaker($"{folder}/Props").PhoneCamera() } },
                    new CrowdEvent.Response { Behaviour = CrowdBehaviour.CarryOn, Share = 40f }),
                Get(folder, "Rain", 0f, 0f, 1, 4f, 0.7f, false,
                    new CrowdEvent.Response { Behaviour = CrowdBehaviour.CarryOn, Share = 45f, Pace = 1.1f, Props = UmbrellaMaker.LoadOrCreate($"{folder}/Umbrella") },
                    new CrowdEvent.Response { Behaviour = CrowdBehaviour.TakeShelter, Share = 35f, Pace = 2.2f },
                    new CrowdEvent.Response { Behaviour = CrowdBehaviour.CarryOn, Share = 20f, Pace = 1.7f })
            };
            AssetDatabase.SaveAssets();
            return events;
        }

        private static CrowdEvent Get(string folder, string eventName, float radius, float seconds, int importance, float reactionSeconds,
            float crowd, bool allowsTalking, params CrowdEvent.Response[] responses)
        {
            string path = $"{folder}/{eventName}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<CrowdEvent>(path);
            if (existing != null)
                return existing;

            Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
            var created = ScriptableObject.CreateInstance<CrowdEvent>();
            created.Responses.AddRange(responses);
            var data = new SerializedObject(created);
            data.FindProperty("_radius").floatValue = radius;
            data.FindProperty("_seconds").floatValue = seconds;
            data.FindProperty("_importance").intValue = importance;
            data.FindProperty("_reactionSeconds").floatValue = reactionSeconds;
            data.FindProperty("_crowd").floatValue = crowd;
            data.FindProperty("_allowsTalking").boolValue = allowsTalking;
            data.ApplyModifiedPropertiesWithoutUndo();
            data.FindProperty("_extraPeople").intValue = eventName == "Festival" ? 40 : 0;
            data.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.CreateAsset(created, path);
            return created;
        }
    }
}
