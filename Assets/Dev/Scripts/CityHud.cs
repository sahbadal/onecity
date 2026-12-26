using OneCity.Core;
using OneCity.Npc;
using UnityEngine;

namespace OneCity.Dev
{
    public sealed class CityHud : MonoBehaviour
    {
        private PedestrianSystem _pedestrians;

        private void Start() => _pedestrians = FindFirstObjectByType<PedestrianSystem>();

        private void OnGUI()
        {
            CityWorld world = CityWorld.Active;
            if (world != null && _pedestrians != null)
                GUI.Box(new Rect(10, 10, 260, 65), 
                    $"{world.Clock}\nPeople: {_pedestrians.Count} (wanted out: {world.TargetPopulation})\nAt work: {_pedestrians.WorkingCount}");
        }
    }
}
