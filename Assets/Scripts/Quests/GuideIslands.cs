using UnityEngine;

// W11.1: which piece of land every spot belongs to, baked once in the editor (0 = sea). Lets the
// guide tell "walk there" from "take the ship": two places on different ids need a boat.
[CreateAssetMenu(menuName = "Ahoy/Guide Islands", fileName = "GuideIslands")]
public sealed class GuideIslands : ScriptableObject
{
    public Vector2 origin;      // world XZ of cell (0,0)
    public float cell = 2f;     // metres per cell
    public int width, height;
    public byte[] ids;          // width * height, row-major in X

    // The island at a point; near a shore or a dock it looks a few cells around for land.
    public int IslandAt(Vector3 p)
    {
        int cx = Mathf.FloorToInt((p.x - origin.x) / cell), cz = Mathf.FloorToInt((p.z - origin.y) / cell);
        for (int r = 0; r <= 4; r++)
            for (int dz = -r; dz <= r; dz++)
                for (int dx = -r; dx <= r; dx++)
                {
                    if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != r) continue;   // ring r only
                    int x = cx + dx, z = cz + dz;
                    if (x < 0 || z < 0 || x >= width || z >= height) continue;
                    byte id = ids[z * width + x];
                    if (id != 0) return id;
                }
        return 0;
    }
}
