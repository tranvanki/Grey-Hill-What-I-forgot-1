using UnityEngine;

/// <summary>
/// Crisp pixel-art monster attack slash VFX rendered unlit so it remains vivid during blackouts.
/// Supports optional custom Sprite[] frames or uses built-in cached 4-frame pixel-art crimson slash sprites.
/// </summary>
public class MonsterSlashVFX : MonoBehaviour
{
    private const int TextureSize = 48;
    private const float PixelsPerUnit = 32f;

    private static Sprite[] cachedDefaultFrames;
    private static Material cachedUnlitMaterial;

    private SpriteRenderer spriteRenderer;
    private Sprite[] frames;
    private float duration = 0.22f;
    private float elapsed;
    private Vector3 baseScale;

    public static MonsterSlashVFX Spawn(
        Vector3 attackerPosition,
        Vector3 targetPosition,
        bool flipVertical = false,
        float scale = 1.15f,
        Sprite[] customFrames = null)
    {
        Vector2 dir = (targetPosition - attackerPosition);
        if (dir.sqrMagnitude < 0.0001f)
        {
            dir = Vector2.right;
        }

        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        Vector3 spawnPos = Vector3.Lerp(attackerPosition, targetPosition, 0.72f);
        spawnPos.z = 0f;

        GameObject go = new GameObject("MonsterSlashVFX");
        go.transform.position = spawnPos;
        go.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        go.transform.localScale = Vector3.one * Mathf.Max(0.25f, scale);

        MonsterSlashVFX vfx = go.AddComponent<MonsterSlashVFX>();
        vfx.Initialize(flipVertical, customFrames);
        return vfx;
    }

    private void Initialize(bool flipVertical, Sprite[] customFrames)
    {
        frames = (customFrames != null && customFrames.Length > 0)
            ? customFrames
            : GetOrCreateDefaultFrames();

        spriteRenderer = gameObject.AddComponent<SpriteRenderer>();
        spriteRenderer.sprite = frames[0];
        spriteRenderer.flipY = flipVertical;
        spriteRenderer.sortingLayerName = "Characters";
        spriteRenderer.sortingOrder = 25;

        Material unlitMat = GetOrCreateUnlitMaterial();
        if (unlitMat != null)
        {
            spriteRenderer.sharedMaterial = unlitMat;
        }

        baseScale = transform.localScale;
        elapsed = 0f;
    }

    private void Update()
    {
        if (frames == null || frames.Length == 0)
        {
            Destroy(gameObject);
            return;
        }

        elapsed += Time.deltaTime;
        float progress = elapsed / duration;
        if (progress >= 1f)
        {
            Destroy(gameObject);
            return;
        }

        int frameIndex = Mathf.Clamp(Mathf.FloorToInt(progress * frames.Length), 0, frames.Length - 1);
        spriteRenderer.sprite = frames[frameIndex];

        // Snappy impact punch scale + clean tail fade
        float scaleFactor = Mathf.Lerp(0.85f, 1.16f, Mathf.Sin(progress * Mathf.PI * 0.65f));
        transform.localScale = baseScale * scaleFactor;

        float alpha = progress > 0.65f ? Mathf.InverseLerp(1f, 0.65f, progress) : 1f;
        spriteRenderer.color = new Color(1f, 1f, 1f, alpha);
    }

    private static Material GetOrCreateUnlitMaterial()
    {
        if (cachedUnlitMaterial != null) return cachedUnlitMaterial;

        Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        if (shader == null)
        {
            shader = Shader.Find("Sprites/Default");
        }

        if (shader != null)
        {
            cachedUnlitMaterial = new Material(shader)
            {
                name = "MonsterSlashVFX_UnlitMat"
            };
        }

        return cachedUnlitMaterial;
    }

    private static Sprite[] GetOrCreateDefaultFrames()
    {
        if (cachedDefaultFrames != null && cachedDefaultFrames.Length == 4 && cachedDefaultFrames[0] != null)
        {
            return cachedDefaultFrames;
        }

        cachedDefaultFrames = new Sprite[4];
        // Frame 0: initial bite of slash arc
        cachedDefaultFrames[0] = BuildSlashFrame(startDeg: 55f, endDeg: -5f, outerR: 0.78f, innerR: 0.50f, centerOffsetX: -0.10f, sparkSeed: 11, intensity: 0.95f);
        // Frame 1: full razor crescent arc + bright impact core
        cachedDefaultFrames[1] = BuildSlashFrame(startDeg: 78f, endDeg: -72f, outerR: 0.88f, innerR: 0.44f, centerOffsetX: -0.04f, sparkSeed: 23, intensity: 1.0f);
        // Frame 2: stretched follow-through + crimson droplets
        cachedDefaultFrames[2] = BuildSlashFrame(startDeg: 52f, endDeg: -86f, outerR: 0.90f, innerR: 0.64f, centerOffsetX: 0.04f, sparkSeed: 37, intensity: 0.82f);
        // Frame 3: dissipating dark-crimson slash embers
        cachedDefaultFrames[3] = BuildSlashFrame(startDeg: 18f, endDeg: -88f, outerR: 0.90f, innerR: 0.78f, centerOffsetX: 0.10f, sparkSeed: 53, intensity: 0.55f);

        return cachedDefaultFrames;
    }

    private static Sprite BuildSlashFrame(
        float startDeg,
        float endDeg,
        float outerR,
        float innerR,
        float centerOffsetX,
        int sparkSeed,
        float intensity)
    {
        Texture2D tex = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false)
        {
            name = $"MonsterSlashFrame_{sparkSeed}",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };

        Color[] pixels = new Color[TextureSize * TextureSize];
        Color clear = new Color(0f, 0f, 0f, 0f);
        Color darkCrimson = new Color(0.55f, 0.03f, 0.06f, 0.92f * intensity);
        Color brightCrimson = new Color(0.95f, 0.12f, 0.16f, 1f * intensity);
        Color coreWhite = new Color(1f, 0.86f, 0.86f, 1f * intensity);

        float half = (TextureSize - 1) * 0.5f;
        float arcSpan = Mathf.Max(1f, startDeg - endDeg);

        for (int y = 0; y < TextureSize; y++)
        {
            float ny = (y - half) / half;
            for (int x = 0; x < TextureSize; x++)
            {
                float nx = (x - half) / half - centerOffsetX;
                float r = Mathf.Sqrt(nx * nx + ny * ny);
                float deg = Mathf.Atan2(ny, nx) * Mathf.Rad2Deg;

                Color col = clear;

                if (deg <= startDeg && deg >= endDeg)
                {
                    // Taper thickness toward both tips of the crescent
                    float t = (startDeg - deg) / arcSpan; // 0 at top tip, 1 at bottom tip
                    float taper = Mathf.Sin(t * Mathf.PI);
                    float localThickness = (outerR - innerR) * Mathf.Pow(taper, 0.65f);
                    float midR = Mathf.Lerp(innerR, outerR, 0.62f);
                    float halfThick = localThickness * 0.5f;
                    float distFromMid = Mathf.Abs(r - midR);

                    if (distFromMid <= halfThick && halfThick > 0.015f)
                    {
                        float norm = distFromMid / halfThick;
                        // Brighter near leading outer edge and middle of arc
                        if (norm < 0.28f && taper > 0.45f)
                        {
                            col = coreWhite;
                        }
                        else if (norm < 0.68f)
                        {
                            col = brightCrimson;
                        }
                        else
                        {
                            col = darkCrimson;
                        }
                    }
                }

                // Add crisp pixel-art blood slash sparks along the outer arc
                if (col.a <= 0f && r > outerR * 0.78f && r < outerR * 1.06f && deg <= startDeg + 8f && deg >= endDeg - 8f)
                {
                    int hash = ((x * 73856093) ^ (y * 19349663) ^ (sparkSeed * 83492791)) & 0xFF;
                    if (hash < 9)
                    {
                        col = (hash < 3) ? coreWhite : brightCrimson;
                    }
                }

                pixels[y * TextureSize + x] = col;
            }
        }

        tex.SetPixels(pixels);
        tex.Apply(false, true);

        return Sprite.Create(
            tex,
            new Rect(0f, 0f, TextureSize, TextureSize),
            new Vector2(0.5f, 0.5f),
            PixelsPerUnit);
    }
}
