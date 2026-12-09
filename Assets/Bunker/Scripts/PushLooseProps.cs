using UnityEngine;

namespace Sever
{
    public sealed class PushLooseProps : MonoBehaviour
    {
        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            var body=hit.rigidbody;
            if (!body || body.isKinematic || hit.moveDirection.y < -.35f) return;
            var impulse=Vector3.ProjectOnPlane(hit.moveDirection,Vector3.up)*2.1f;
            body.AddForceAtPosition(impulse,hit.point,ForceMode.Force);
        }
    }
}
