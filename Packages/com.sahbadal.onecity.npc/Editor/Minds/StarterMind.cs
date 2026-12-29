using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace OneCity.Npc.Editor
{
    /// <summary>Ready-made minds: people eat, drink, rest, shop, take photos and look at their phones.</summary>
    internal static class StarterMind
    {
        /// <summary>Four kinds of people who live differently: office workers, students, tourists and seniors.</summary>
        public static List<NpcMind> LoadOrCreateKinds(string folder) => new List<NpcMind>
        {
            LoadOrCreate(folder, new Kind
            {
                Name = "OfficeWorker", Share = 35f, Pace = 1.12f, Sociability = 0.8f, Groups = 0.1f, CanWork = true, Wake = -0.5f, Bed = -0.5f,
                Hunger = 8f, Tiredness = 8f, Boredom = 8f, Thirst = 5f, News = 2.5f, Never = new[] { "Take Photo" }
            }),
            LoadOrCreate(folder, new Kind
            {
                Name = "Student", Share = 25f, Pace = 1.05f, Sociability = 1.8f, Groups = 0.5f, Wake = 1f, Bed = 1.5f,
                Hunger = 6f, Tiredness = 7f, Boredom = 3f, Thirst = 6f, News = 2f, Never = new string[0]
            }),
            LoadOrCreate(folder, new Kind
            {
                Name = "Tourist", Share = 20f, Pace = 0.82f, Sociability = 1f, Groups = 0.55f, Wake = 0.5f, Bed = 0f,
                Hunger = 7f, Tiredness = 4f, Boredom = 1.5f, Thirst = 5f, News = 9f, Never = new[] { "Make A Call", "Wait For Bus" }
            }),
            LoadOrCreate(folder, new Kind
            {
                Name = "Senior", Share = 20f, Pace = 0.7f, Sociability = 1.6f, Groups = 0.3f, Wake = -1.5f, Bed = -2f,
                Hunger = 8f, Tiredness = 2.5f, Boredom = 5f, Thirst = 6f, News = 12f, Never = new[] { "Take Photo", "Text While Walking" }
            })
        };

        private sealed class Kind
        {
            public string Name;
            public float Share;
            public float Pace;
            public float Sociability;
            public float Groups;
            public bool CanWork;
            public float Wake;
            public float Bed;
            public float Hunger;
            public float Tiredness;
            public float Boredom;
            public float Thirst;
            public float News;
            public string[] Never;
        }

        private static NpcMind LoadOrCreate(string folder, Kind kind)
        {
            string path = $"{folder}/Mind_{kind.Name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<NpcMind>(path);
            if (existing != null)
                return existing;

            DefaultPlaceTypes.LoadOrCreate(folder);
            PlaceType bench = LoadPlace(folder, "Bench");
            PlaceType stall = LoadPlace(folder, "Stall");
            PlaceType shop = LoadPlace(folder, "Shop");
            PlaceType busStop = LoadPlace(folder, "BusStop");
            PlaceType atm = LoadPlace(folder, "ATM");

            var make = new PropMaker($"{folder}/Props");
            GameObject phone = make.Phone();
            GameObject phoneAtEar = make.PhoneAtEar();
            GameObject cup = make.Cup();
            GameObject snack = make.Snack();

            var actions = new[]
            {
                CreateAction(folder, "Get Cash", atm, 0f, 5f, "", "HasMoney", ""),
                CreateAction(folder, "Search Pockets", null, 5f, 150f, "", "HasMoney", ""),
                CreateAction(folder, "Buy Food", stall, 0f, 5f, "HasMoney", "HasFood", "HasMoney"),
                CreateAction(folder, "Eat On Bench", bench, 0f, 5f, "HasFood", "Fed, Rested", "HasFood", ("Hunger", -1f), ("Tiredness", -0.7f)),
                CreateAction(folder, "Eat Standing", null, 8f, 50f, "HasFood", "Fed", "HasFood", ("Hunger", -0.8f)),
                CreateAction(folder, "Rest On Bench", bench, 0f, 5f, "", "Rested", "", ("Tiredness", -1f)),
                CreateAction(folder, "Lean And Rest", null, 12f, 120f, "", "Rested", "", ("Tiredness", -0.6f)),
                CreateAction(folder, "Look At Shop", shop, 0f, 25f, "", "Amused", "", ("Boredom", -1f)),
                CreateAction(folder, "Wait For Bus", busStop, 0f, 25f, "", "Amused", "", ("Boredom", -0.8f)),
                CreateAction(folder, "Go Shopping", shop, 0f, 5f, "HasMoney", "Amused, HasBag", "HasMoney", ("Boredom", -1f)),
                CreateAction(folder, "Take Photo", null, 6f, 45f, "", "Amused", "", ("Boredom", -0.5f)),
                CreateAction(folder, "Buy Drink", stall, 0f, 5f, "HasMoney", "HasDrink", "HasMoney"),
                CreateAction(folder, "Drink", null, 9f, 5f, "HasDrink", "Refreshed", "HasDrink", ("Thirst", -1f)),
                CreateAction(folder, "Check Phone", null, 12f, 20f, "", "UpToDate", "", ("News", -1f)),
                CreateAction(folder, "Text While Walking", null, 10f, 20f, "", "UpToDate", "", ("News", -1f)),
                CreateAction(folder, "Make A Call", null, 18f, 26f, "", "UpToDate", "", ("News", -1f))
            };
            Equip(actions, "Eat On Bench", "", false, snack);
            Equip(actions, "Eat Standing", "Eat", false, snack);
            Equip(actions, "Drink", "Drink", false, cup);
            Equip(actions, "Take Photo", "Photo", false, make.PhoneCamera());
            Equip(actions, "Check Phone", "Phone", false, phone);
            Equip(actions, "Text While Walking", "", true, phone);
            Equip(actions, "Make A Call", "Call", false, phoneAtEar);

            var mind = ScriptableObject.CreateInstance<NpcMind>();
            var data = new SerializedObject(mind);

            SerializedProperty needs = data.FindProperty("_needs");
            AddNeed(needs, "Hunger", kind.Hunger);
            AddNeed(needs, "Tiredness", kind.Tiredness);
            AddNeed(needs, "Boredom", kind.Boredom);
            AddNeed(needs, "Thirst", kind.Thirst);
            AddNeed(needs, "News", kind.News);

            SerializedProperty goals = data.FindProperty("_goals");
            AddGoal(goals, "Eat", "Hunger", "Fed", 0.5f, 1.3f);
            AddGoal(goals, "Rest", "Tiredness", "Rested", 0.6f, 1f);
            AddGoal(goals, "Have Fun", "Boredom", "Amused", 0.5f, 0.8f);
            AddGoal(goals, "Drink", "Thirst", "Refreshed", 0.6f, 1.1f);
            AddGoal(goals, "Stay Up To Date", "News", "UpToDate", 0.5f, 0.75f);

            SerializedProperty list = data.FindProperty("_actions");
            foreach (NpcAction action in actions)
            {
                if (System.Array.IndexOf(kind.Never, action.name) < 0)
                    Append(list).objectReferenceValue = action;
            }

            data.FindProperty("_share").floatValue = kind.Share;
            data.FindProperty("_pace").floatValue = kind.Pace;
            data.FindProperty("_sociability").floatValue = kind.Sociability;
            data.FindProperty("_groupChance").floatValue = kind.Groups;
            data.FindProperty("_canWork").boolValue = kind.CanWork;
            data.FindProperty("_wakeShift").floatValue = kind.Wake;
            data.FindProperty("_bedShift").floatValue = kind.Bed;

            SerializedProperty fact = Append(data.FindProperty("_startFacts"));
            fact.FindPropertyRelative("Fact").stringValue = "HasMoney";
            fact.FindPropertyRelative("Chance").floatValue = 0.8f;

            SerializedProperty held = data.FindProperty("_heldItems");
            AddHeldItem(held, "HasFood", snack);
            AddHeldItem(held, "HasDrink", cup);
            AddHeldItem(held, "HasBag", make.Bags());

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

        // What the person holds and how it looks while doing it.
        private static void Equip(NpcAction[] actions, string actionName, string animation, bool whileWalking, params GameObject[] props)
        {
            var data = new SerializedObject(System.Array.Find(actions, action => action.name == actionName));
            SetProps(data.FindProperty("_props"), props);
            data.FindProperty("_animation").stringValue = animation;
            data.FindProperty("_whileWalking").boolValue = whileWalking;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AddHeldItem(SerializedProperty list, string fact, params GameObject[] props)
        {
            SerializedProperty item = Append(list);
            item.FindPropertyRelative("Fact").stringValue = fact;
            SetProps(item.FindPropertyRelative("Props"), props);
        }

        private static void SetProps(SerializedProperty list, GameObject[] props)
        {
            list.arraySize = props.Length;
            for (int i = 0; i < props.Length; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue = props[i];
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
