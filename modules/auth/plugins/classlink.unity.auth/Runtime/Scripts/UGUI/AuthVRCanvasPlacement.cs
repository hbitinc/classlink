using UnityEngine;
using UnityEngine.XR;

namespace ClassLink.Unity.Auth.UGUI
{
    // Anchor once after tracking starts; keep the panel in the world instead of locking it to the head.
    [AddComponentMenu(""), RequireComponent(typeof(Canvas)), DefaultExecutionOrder(10000)]
    public sealed class AuthVRCanvasPlacement : MonoBehaviour
    {
        private bool placed;

        private void LateUpdate()
        {
            if (placed || !XRSettings.isDeviceActive) return;
            var camera = GetComponent<Canvas>().worldCamera;
            var head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            if (camera == null || !head.TryGetFeatureValue(CommonUsages.isTracked, out var tracked) || !tracked) return;
            var forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up);
            if (forward.sqrMagnitude < .001f) return;
            forward.Normalize();
            transform.SetPositionAndRotation(camera.transform.position + forward * 3, Quaternion.LookRotation(forward, Vector3.up));
            placed = true;
        }
    }
}
