using UnityEngine;
namespace Aetherlands.Coast
{
    public sealed class CoastalCamera : MonoBehaviour
    {
        public Transform target;
        public Vector3 offset;
        public bool useBounds = false;
        public Vector2 boundsX = new Vector2(-15f, 15f);
        public Vector2 boundsZ = new Vector2(-15f, 15f);

        void LateUpdate()
        {
            if (target == null) return;
            Vector3 pos = target.position;
            if (useBounds)
            {
                pos.x = Mathf.Clamp(pos.x, boundsX.x, boundsX.y);
                pos.z = Mathf.Clamp(pos.z, boundsZ.x, boundsZ.y);
            }
            transform.position = pos + offset;
        }
    }
}
