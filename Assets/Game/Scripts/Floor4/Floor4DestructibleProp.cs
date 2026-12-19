using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Destructible hotel furniture/lamps/bookshelves/wall panels along the Floor 4 Boss Domain.
/// When smashed by the Giant Hunched Boss's claw, swaps to a shattered wreckage sprite and
/// bursts into 12-18 bouncing pixel debris chunks with 2D gravity and a dust cloud.
/// </summary>
public class Floor4DestructibleProp : MonoBehaviour
{
    private struct DebrisPiece
    {
        public Transform tr;
        public SpriteRenderer sr;
        public Vector2 velocity;
        public float angularVel;
        public float lifetime;
        public float maxLifetime;
    }

    public int propVariant;
    public float floorY = -120.4f;
    public bool IsDestroyed { get; private set; }

    private SpriteRenderer spriteRenderer;
    private Sprite intactSprite;
    private Sprite brokenSprite;
    private Material litMaterial;
    private readonly List<DebrisPiece> activeDebris = new List<DebrisPiece>();

    public void Setup(int variant, float domainFloorY, Material worldLitMat)
    {
        propVariant = variant;
        floorY = domainFloorY;
        litMaterial = worldLitMat;

        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer == null) spriteRenderer = gameObject.AddComponent<SpriteRenderer>();

        intactSprite = Floor4PixelSpriteFactory.GetDestructiblePropSprite(variant, false);
        brokenSprite = Floor4PixelSpriteFactory.GetDestructiblePropSprite(variant, true);

        spriteRenderer.sprite = intactSprite;
        if (litMaterial != null) spriteRenderer.sharedMaterial = litMaterial;
        spriteRenderer.sortingLayerName = "Objects_Ground ";
        spriteRenderer.sortingOrder = 4;
        IsDestroyed = false;
    }

    public void ResetProp()
    {
        IsDestroyed = false;
        if (spriteRenderer != null)
        {
            spriteRenderer.sprite = intactSprite;
            spriteRenderer.color = Color.white;
        }
        ClearDebris();
    }

    public void Smash(Vector2 impactOrigin)
    {
        if (IsDestroyed) return;
        IsDestroyed = true;

        if (spriteRenderer != null)
        {
            spriteRenderer.sprite = brokenSprite;
            spriteRenderer.color = new Color(0.82f, 0.76f, 0.74f, 1f);
        }

        SpawnDebrisBurst(impactOrigin);
    }

    private void SpawnDebrisBurst(Vector2 impactOrigin)
    {
        int count = Random.Range(12, 19);
        Sprite chunkSprite = Floor4PixelSpriteFactory.GetDebrisChunkSprite();
        Sprite dustSprite = Floor4PixelSpriteFactory.GetWhiteSquare();
        Vector3 basePos = transform.position + new Vector3(0f, 0.45f, 0f);

        for (int i = 0; i < count; i++)
        {
            bool isDust = i >= count - 4;
            GameObject pieceGO = new GameObject(isDust ? "DebrisDust" : "DebrisChunk");
            pieceGO.transform.SetParent(transform.parent, true);
            pieceGO.transform.position = basePos + new Vector3(Random.Range(-0.45f, 0.45f), Random.Range(0f, 0.65f), 0f);
            float scale = isDust ? Random.Range(1.4f, 2.6f) : Random.Range(0.75f, 1.35f);
            pieceGO.transform.localScale = Vector3.one * scale;

            SpriteRenderer sr = pieceGO.AddComponent<SpriteRenderer>();
            sr.sprite = isDust ? dustSprite : chunkSprite;
            if (litMaterial != null) sr.sharedMaterial = litMaterial;
            sr.sortingLayerName = "Objects_Above";
            sr.sortingOrder = isDust ? 12 : 16;
            sr.color = isDust
                ? new Color(0.55f, 0.45f, 0.42f, 0.55f)
                : new Color(Random.Range(0.72f, 1f), Random.Range(0.65f, 0.9f), Random.Range(0.6f, 0.85f), 1f);

            float dirX = (pieceGO.transform.position.x - impactOrigin.x);
            if (Mathf.Abs(dirX) < 0.15f) dirX = Random.Range(-1f, 1f);
            Vector2 vel = isDust
                ? new Vector2(Random.Range(-1.8f, 1.8f), Random.Range(1.2f, 3.2f))
                : new Vector2(Mathf.Sign(dirX) * Random.Range(1.5f, 5.4f) + Random.Range(-1.5f, 1.5f), Random.Range(3.2f, 7.6f));

            activeDebris.Add(new DebrisPiece
            {
                tr = pieceGO.transform,
                sr = sr,
                velocity = vel,
                angularVel = isDust ? Random.Range(-40f, 40f) : Random.Range(-420f, 420f),
                lifetime = 0f,
                maxLifetime = isDust ? Random.Range(0.55f, 0.9f) : Random.Range(0.95f, 1.55f)
            });
        }
    }

    private void Update()
    {
        if (activeDebris.Count == 0) return;

        float dt = Time.deltaTime;
        for (int i = activeDebris.Count - 1; i >= 0; i--)
        {
            DebrisPiece p = activeDebris[i];
            if (p.tr == null)
            {
                activeDebris.RemoveAt(i);
                continue;
            }

            p.lifetime += dt;
            if (p.lifetime >= p.maxLifetime)
            {
                Destroy(p.tr.gameObject);
                activeDebris.RemoveAt(i);
                continue;
            }

            bool isDust = p.tr.name == "DebrisDust";
            if (isDust)
            {
                p.velocity *= (1f - dt * 2.2f);
                p.tr.position += (Vector3)(p.velocity * dt);
                p.tr.localScale += Vector3.one * (dt * 1.4f);
            }
            else
            {
                p.velocity.y -= 18.5f * dt;
                Vector3 nextPos = p.tr.position + (Vector3)(p.velocity * dt);
                if (nextPos.y < floorY)
                {
                    nextPos.y = floorY;
                    p.velocity.y = Mathf.Abs(p.velocity.y) * 0.36f;
                    p.velocity.x *= 0.65f;
                }
                p.tr.position = nextPos;
            }

            p.tr.Rotate(0f, 0f, p.angularVel * dt);

            float fade = 1f - Mathf.Clamp01((p.lifetime - p.maxLifetime * 0.55f) / (p.maxLifetime * 0.45f));
            Color c = p.sr.color;
            c.a = (isDust ? 0.55f : 1f) * fade;
            p.sr.color = c;

            activeDebris[i] = p;
        }
    }

    private void ClearDebris()
    {
        for (int i = 0; i < activeDebris.Count; i++)
        {
            if (activeDebris[i].tr != null) Destroy(activeDebris[i].tr.gameObject);
        }
        activeDebris.Clear();
    }

    private void OnDestroy()
    {
        ClearDebris();
    }
}
