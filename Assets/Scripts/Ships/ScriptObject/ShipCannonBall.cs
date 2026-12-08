using UnityEngine;

[CreateAssetMenu(fileName = "ShipCannonBall", menuName = "Scriptable Objects/ShipCannonBall")]
public class ShipCannonBall : ScriptableObject
{
    public int damage = 10;
    public int lifetime = 5;
    public float addedForce = 5f;
    [Tooltip("Height of the sea surface (the Water object's Y). A ball that falls below it splashes and is gone.")]
    public float seaLevel = 50f;

}
