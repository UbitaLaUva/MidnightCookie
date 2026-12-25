using UnityEngine;

public class PushObjects : MonoBehaviour
{
    public float pushForce = 3f;

    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        Rigidbody rb = hit.collider.attachedRigidbody;

        if (rb == null || rb.isKinematic)
            return;

        if (hit.moveDirection.y < -0.3f)
            return;

        Vector3 pushDirection = new Vector3(
            hit.moveDirection.x,
            0,
            hit.moveDirection.z
        );

        rb.AddForce(pushDirection * pushForce * Time.deltaTime, ForceMode.Impulse);
    }
}