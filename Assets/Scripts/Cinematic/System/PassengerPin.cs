using UnityEngine;

[DefaultExecutionOrder(10000)]
public class PassengerPin : MonoBehaviour
{
    private Transform carrier;
    private Vector3 localPosition;
    private Quaternion localRotation;

    public void Pin(Transform carrier)
    {
        this.carrier = carrier;
        localPosition = carrier.InverseTransformPoint(transform.position);
        localRotation = Quaternion.Inverse(carrier.rotation) * transform.rotation;
        Apply();
    }

    private void LateUpdate() => Apply();

    private void Apply()
    {
        if (carrier == null) return;
        transform.SetPositionAndRotation(carrier.TransformPoint(localPosition), carrier.rotation * localRotation);
    }
}