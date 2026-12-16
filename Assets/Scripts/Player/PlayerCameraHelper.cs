
using UnityEngine;
using DG.Tweening;

public class PlayerCameraHelper
{
    private Transform helper;
    private Transform player;
    private float maxDistance;
    private float deadZone;

    public PlayerCameraHelper(Transform helper, float maxDistance, Transform player, float deadZone)
    {
        this.helper = helper;
        this.maxDistance = maxDistance;
        this.player = player;
        this.deadZone = deadZone;
    }

    public void Update(Vector2 mousePos)
    {
        Vector2 center = new Vector2(Screen.width, Screen.height) * 0.5f;
        Vector2 input = (mousePos - center) / center.y;

        float strength = Mathf.InverseLerp(deadZone, 1f, input.magnitude);
        Vector2 force = input.normalized * strength;

        helper.position = player.position + new Vector3(force.x, 0f, force.y) * maxDistance;
    }
}

