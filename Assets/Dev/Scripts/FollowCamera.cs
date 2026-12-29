using UnityEngine;

namespace OneCity.Dev
{
    // Keeps the rain above the player.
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
