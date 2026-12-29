using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace OneCity.Npc.Editor
{
    internal static class DefaultPlaceTypes
    {
        public static List<PlaceType> LoadOrCreate(string folder)
        {
            var types = new List<PlaceType>
            {
                Get(folder, "Bench", "bench, seat", 20f, 60f, true, "Sit", 3, -0.15f, 0, 0f, 0f, 1f),
                Get(folder, "Stall", "stall, kiosk, vendor", 5f, 12f, false, "Buy", 1, 0.6f, 5, 8f, 22f, 2f, 1, false),
                Get(folder, "Shop", "shop, store, cafe, restaurant, bakery, pizza, supermarket, super market", 8f, 20f, false, "Look", 2, 0.6f, 3, 9f, 21f, 1.5f, 1, true, ShelterKind.GoInside, 8),
                Get(folder, "BusStop", "busstop, bus stop, bus_stop, bus shelter", 15f, 50f, false, "Wait", 4, 0.6f, 0, 6f, 23f, 1f, 0, false, ShelterKind.StandUnder, 8),
                Get(folder, "ATM", "atm, cash machine, cashpoint", 6f, 12f, false, "Look", 1, 0.5f, 3, 0f, 0f, 1f),
                Get(folder, "Office", "office", 5f, 10f, false, "", 1, 0.5f, 0, 9f, 17.5f, 0f, 6, true, ShelterKind.GoInside, 30)
            };
            AssetDatabase.SaveAssets();
            return types;
        }

        private static PlaceType Get(string folder, string typeName, string objectNames, float minSeconds, float maxSeconds, bool isSeat,
            string animation, int maxSpots, float distance, int queue, float open, float close, float popularity,
            int workers = 0, bool workInside = false, ShelterKind shelter = ShelterKind.None, int shelterRoom = 6)
        {
            string path = $"{folder}/Place_{typeName}.asset";
            var type = AssetDatabase.LoadAssetAtPath<PlaceType>(path);
            if (type != null)
                return type;

            Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
            type = ScriptableObject.CreateInstance<PlaceType>();
            var data = new SerializedObject(type);
            data.FindProperty("_objectNames").stringValue = objectNames;
            data.FindProperty("_minSeconds").floatValue = minSeconds;
            data.FindProperty("_maxSeconds").floatValue = maxSeconds;
            data.FindProperty("_isSeat").boolValue = isSeat;
            data.FindProperty("_animation").stringValue = animation;
            data.FindProperty("_maxSpots").intValue = maxSpots;
            data.FindProperty("_distance").floatValue = distance;
            data.FindProperty("_queueLength").intValue = queue;
            data.FindProperty("_openHour").floatValue = open;
            data.FindProperty("_closeHour").floatValue = close;
            data.FindProperty("_popularity").floatValue = popularity;
            data.FindProperty("_workers").intValue = workers;
            data.FindProperty("_workInside").boolValue = workInside;
            data.FindProperty("_shelter").intValue = (int)shelter;
            data.FindProperty("_shelterRoom").intValue = shelterRoom;
            data.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.CreateAsset(type, path);
            return type;
        }
    }
}
