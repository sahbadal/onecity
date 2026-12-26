using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace OneCity.Npc.Editor
{
    /// <summary>A ready-made mind: people get money, buy food, eat, rest and look around.</summary>
    internal static class StarterMind
    {
        public static NpcMind LoadOrCreate(string folder)
        {
            string path = $"{folder}/Mind_CityPerson.asset";
            var existing = AssetDatabase.LoadAssetAtPath<NpcMind>(path);
            if (existing != null)
                return existing;

            DefaultPlaceTypes.LoadOrCreate(folder);
            PlaceType bench = LoadPlace(folder, "Bench");
            PlaceType stall = LoadPlace(folder, "Stall");
            PlaceType shop = LoadPlace(folder, "Shop");
            PlaceType busStop = LoadPlace(folder, "BusStop");
            PlaceType atm = LoadPlace(folder, "ATM");

            var actions = new[]
            {
                CreateAction(folder, "Get Cash", atm, 0f, 5f, "", "HasMoney", ""),
                CreateAction(folder, "Search Pockets", null, 5f, 150f, "", "HasMoney", ""),
                CreateAction(folder, "Buy Food", stall, 0f, 5f, "HasMoney", "HasFood", "HasMoney"),
                CreateAction(folder, "Eat On Bench", bench, 0f, 5f, "HasFood", "Fed, Rested", "HasFood", ("Hunger", -1f), ("Tiredness", -0.7f)),
                CreateAction(folder, "Eat Standing", null, 8f, 50f, "HasFood", "Fed", "HasFood", ("Hunger", -0.8f)),
                CreateAction(folder, "Rest On Bench", bench, 0f, 5f, "", "Rested", "", ("Tiredness", -1f)),
                CreateAction(folder, "Lean And Rest", null, 12f, 120f, "", "Rested", "", ("Tiredness", -0.6f)),
                CreateAction(folder, "Look At Shop", shop, 0f, 5f, "", "Amused", "", ("Boredom", -1f)),
                CreateAction(folder, "Wait For Bus", busStop, 0f, 25f, "", "Amused", "", ("Boredom", -0.8f))
            };

            var mind = ScriptableObject.CreateInstance<NpcMind>();
            var data = new SerializedObject(mind);

            SerializedProperty needs = data.FindProperty("_needs");
            AddNeed(needs, "Hunger", 8f);
            AddNeed(needs, "Tiredness", 6f);
            AddNeed(needs, "Boredom", 5f);

            SerializedProperty goals = data.FindProperty("_goals");
            AddGoal(goals, "Eat", "Hunger", "Fed", 0.5f, 1.3f);
            AddGoal(goals, "Rest", "Tiredness", "Rested", 0.6f, 1f);
            AddGoal(goals, "Have Fun", "Boredom", "Amused", 0.5f, 0.8f);

            SerializedProperty list = data.FindProperty("_actions");
            foreach (NpcAction action in actions)
                Append(list).objectReferenceValue = action;

            SerializedProperty fact = Append(data.FindProperty("_startFacts"));
            fact.FindPropertyRelative("Fact").stringValue = "HasMoney";
            fact.FindPropertyRelative("Chance").floatValue = 0.6f;

            data.FindProperty("_talkSatisfies").stringValue = "Boredom";
            data.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.CreateAsset(mind, path);
            AssetDatabase.SaveAssets();
            return mind;
        }

        private static PlaceType LoadPlace(string folder, string placeName) =>
            AssetDatabase.LoadAssetAtPath<PlaceType>($"{folder}/Place_{placeName}.asset");

        private static NpcAction CreateAction(string folder, string actionName, PlaceType place, float seconds, float effort,
            string requires, string gives, string usesUp, params (string Need, float Change)[] changes)
        {
            string actionFolder = $"{folder}/Actions";
            string path = $"{actionFolder}/{actionName}.asset";
            var action = AssetDatabase.LoadAssetAtPath<NpcAction>(path);
            if (action != null)
                return action;

            Directory.CreateDirectory(actionFolder);
            AssetDatabase.Refresh();
            action = ScriptableObject.CreateInstance<NpcAction>();
            var data = new SerializedObject(action);
            AddFacts(data.FindProperty("_requires"), requires);
            AddFacts(data.FindProperty("_gives"), gives);
            AddFacts(data.FindProperty("_usesUp"), usesUp);
            data.FindProperty("_place").objectReferenceValue = place;
            data.FindProperty("_minSeconds").floatValue = seconds;
            data.FindProperty("_maxSeconds").floatValue = seconds * 1.5f;
            data.FindProperty("_effort").floatValue = effort;
            foreach ((string need, float change) in changes)
            {
                SerializedProperty entry = Append(data.FindProperty("_needChanges"));
                entry.FindPropertyRelative("Need").stringValue = need;
                entry.FindPropertyRelative("Change").floatValue = change;
            }
            data.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.CreateAsset(action, path);
            return action;
        }

        private static void AddFacts(SerializedProperty list, string facts)
        {
            foreach (string fact in facts.Split(','))
            {
                if (fact.Trim().Length > 0)
                    Append(list).stringValue = fact.Trim();
            }
        }

        private static void AddNeed(SerializedProperty list, string needName, float hours)
        {
            SerializedProperty need = Append(list);
            need.FindPropertyRelative("Name").stringValue = needName;
            need.FindPropertyRelative("HoursToFull").floatValue = hours;
        }

        private static void AddGoal(SerializedProperty list, string goalName, string need, string wants, float startsAt, float importance)
        {
            SerializedProperty goal = Append(list);
            goal.FindPropertyRelative("Name").stringValue = goalName;
            goal.FindPropertyRelative("Need").stringValue = need;
            goal.FindPropertyRelative("Wants").stringValue = wants;
            goal.FindPropertyRelative("StartsAt").floatValue = startsAt;
            goal.FindPropertyRelative("Importance").floatValue = importance;
        }

        private static SerializedProperty Append(SerializedProperty list)
        {
            list.arraySize++;
            return list.GetArrayElementAtIndex(list.arraySize - 1);
        }
    }
}
