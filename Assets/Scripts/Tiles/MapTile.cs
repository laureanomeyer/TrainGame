using UnityEngine;

public interface TileChange
{
    public void SetUpWithMesh(Transform followTransform);
}

public class MapTile : MonoBehaviour
{
    [SerializeField] private protected bool isMapHead;
    [Tooltip("En el prefab: la punta de atrás del tile. En runtime se reemplaza por el Tail del tile anterior.")]
    [SerializeField] private protected Transform head;
    [SerializeField] private Transform tail;
    [SerializeField] private protected MeshFilter tileMesh;

    private float offset;
    private Vector3 offsetVect;
    private Vector3 followOffsetLocal;

    public Transform Tail => tail;
    public Transform Head => head;
    public bool IsMapHead => isMapHead;

    public float Offset => offset;
    public Vector3 OffsetVect => offsetVect;

    public Vector3 FollowOffset => transform.rotation * followOffsetLocal;

    private void Awake()
    {
        if (tail == null)
        {
            Debug.LogError($"[MapTile] '{name}' no tiene asignado el Tail.", this);
            return;
        }

        offset = Vector3.Distance(transform.position, tail.position);
        offsetVect = new Vector3(offset, 0, 0);
        followOffsetLocal = ComputeLocalFollowOffset();
    }

    public Vector3 ComputeLocalFollowOffset()
    {
        Vector3 backPoint = head != null
            ? head.position
            : transform.position - (tail.position - transform.position);

        return Quaternion.Inverse(transform.rotation) * (transform.position - backPoint);
    }

    public void SetUp(Transform followTransform)
    {
        head = followTransform;
        isMapHead = false;
    }

    public void SetTail()
    {
        isMapHead = true;
        head = null;
    }

    public void Move()
    {
        if (!isMapHead && head != null)
            transform.position = head.position + FollowOffset;
    }

    public void SnapToHead() => Move();

    public void MoveHead(Vector3 target, float speed)
    {
        if (isMapHead)
        {
            Vector3 adjustedTarget = new Vector3(
                target.x - offset * 5,
                target.y,
                target.z
            );
            transform.position = Vector3.MoveTowards(transform.position, adjustedTarget, speed * Time.deltaTime);
        }
    }
}