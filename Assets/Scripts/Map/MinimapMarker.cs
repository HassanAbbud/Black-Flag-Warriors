using UnityEngine;

public enum MarkerType { Player, Ally, Enemy, Neutral, Base, Objective, Boss, Block, Tower, Portal, Dock, PlayerShip, Elder, }

public class MinimapMarker : MonoBehaviour
{
    public MarkerType type = MarkerType.Enemy;
    public Color color = Color.white;

    [Tooltip("Clamp to edge if outside view bounds")]
    public bool clampToEdge = false;

    [Tooltip("Icon rotates with target")]
    public bool rotateWithTarget = false;

    [Header("Guide")]
    [Tooltip("Show this marker in the sequential guide queue")]
    public bool isGuideTarget = false;
    [Tooltip("Order in the guide (smaller = earlier). Only used at registration.")]
    public int guideOrder = 0;

    public bool InBattle { get; private set; }
    public void SetBattle(bool value) => InBattle = value;

    void OnEnable() => MinimapController.Register(this);
    void OnDisable() => MinimapController.Unregister(this);
}