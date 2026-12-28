using UnityEngine;

[DefaultExecutionOrder(20)]
public class RRCustomParallax : MonoBehaviour
{
    public Camera cameraToFollow;
    public float factor, verticalAnchor, width = 30, height = 5;
    public Sprite sprite;
    public Material material;
    public Color tint = Color.white;
    public int order = -50;
    private SpriteRenderer[] tiles;
    private void Awake()
    {
        tiles = new SpriteRenderer[5];
        for(int i=0;i<tiles.Length;i++)
        {
            tiles[i] = new GameObject("Parallax tile").AddComponent<SpriteRenderer>();
            tiles[i].transform.SetParent(transform, false); tiles[i].sprite=sprite;
            tiles[i].sortingOrder=order; tiles[i].color=tint;
            if (material) tiles[i].sharedMaterial = material;
            tiles[i].transform.localScale=new Vector3(width/sprite.bounds.size.x,height/sprite.bounds.size.y,1);
            // Mirrored alternate tiles meet at the same edge even for nonseamless illustration strips.
        }
    }
    private void LateUpdate()
    {
        Vector3 c=cameraToFollow.transform.position;
        float origin = c.x * (1-factor), shift = Mathf.Floor((c.x-origin)/width);
        for(int i=0;i<tiles.Length;i++)
        {
            int tile=(int)shift+i-2;
            tiles[i].flipX=(tile&1)!=0;
            tiles[i].transform.position=new Vector3(origin+tile*width,c.y+verticalAnchor,0);
        }
    }
}
