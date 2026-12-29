using UnityEngine;

namespace OneCity.Npc
{
    /// <summary>Stays above the main camera. Rain needs to fall only around the player.</summary>
    [AddComponentMenu("OneCity/Follow Camera")]
    public sealed class FollowCamera : MonoBehaviour
    {
        [SerializeField] private float _height = 10f;

        private void LateUpdate()
        {
            Camera view = Camera.main;
            if (view != null)
                transform.position = view.transform.position + Vector3.up * _height;
        }
    }
}
