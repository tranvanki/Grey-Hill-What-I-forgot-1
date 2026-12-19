using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Constructs the connected single-map Floor 3 layout at runtime using PixelHorrorHotel materials,
/// Floor 3 pixel-art sprites, Wall-layer (Layer 7) colliders for real 2D flashlight blocking,
/// and 5 flickering URP 2D corridor bulbs + dim room lighting.
/// </summary>
public class Floor3MapBuilder : MonoBehaviour
{
    private const int WallLayer = 7;

    [Header("PixelHorrorHotel Materials")]
    public Material litSpriteMaterial;
    public Material unlitSpriteMaterial;

    [Header("Floor 3 Tiles & Props")]
    public Sprite floorCorridorSprite;
    public Sprite floorRoomSprite;
    public Sprite wallWoodSprite;
    public Sprite stairwellSprite;
    public Sprite doorWoodSprite;
    public Sprite ironGateClosedSprite;
    public Sprite ironGateOpenSprite;
    public Sprite wardrobeSprite;
    public Sprite bedSprite;
    public Sprite calendarSprite;
    public Sprite wallClockSprite;
    public Sprite safeClosedSprite;
    public Sprite safeOpenSprite;
    public Sprite deskBoardSprite;
    public Sprite evidenceNoteSprite;
    public Sprite puddleSprite;
    public Sprite cobwebSprite;
    public Sprite ghostFamilySprite;
    public Sprite wetFootprintsSprite;
    public Sprite monsterSprite;

    public class BuiltMap
    {
        public Vector3 spawnPosition;
        public List<Floor3Interactable> interactables = new List<Floor3Interactable>();
        public List<Light2D> corridorBulbs = new List<Light2D>();
        public List<Light2D> roomLights = new List<Light2D>();
        public Light2D room303DoorLeakLight;
        public Floor3Interactable door301;
        public Floor3Interactable door303;
        public Floor3Interactable floor4Gate;
        public Floor3Interactable safeLock;
        public GameObject ghostFamilyObject;
        public GameObject wetFootprintsObject;
        public Floor3MonsterAI monsterAI;
        public Vector2[] patrolWaypoints;
    }

    public BuiltMap BuildFloor3(Floor3Controller controller)
    {
        BuiltMap map = new BuiltMap();
        GameObject mapRoot = new GameObject("Floor3_Map");
        mapRoot.transform.SetParent(transform, false);

        Material lit = litSpriteMaterial != null ? litSpriteMaterial : new Material(Shader.Find("Universal Render Pipeline/2D/Sprite-Lit-Default") ?? Shader.Find("Sprites/Default"));
        Material unlit = unlitSpriteMaterial != null ? unlitSpriteMaterial : new Material(Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default") ?? Shader.Find("Sprites/Default"));

        // ── 1. FLOOR SURFACES ────────────────────────────────────────────────
        // Corridor: x = -14..24 (width 38), y = -2..2 (height 4)
        CreateTiledArea("CorridorFloor", mapRoot.transform, floorCorridorSprite, lit, new Vector2(5f, 0f), new Vector2(38f, 4f), "Floor", 0);
        // Room 301 (North): x = -7..3 (width 10), y = 2..10 (height 8)
        CreateTiledArea("Room301Floor", mapRoot.transform, floorRoomSprite, lit, new Vector2(-2f, 6f), new Vector2(10f, 8f), "Floor", 0);
        // Room 303 (South): x = 4..14 (width 10), y = -10..-2 (height 8)
        CreateTiledArea("Room303Floor", mapRoot.transform, floorRoomSprite, lit, new Vector2(9f, -6f), new Vector2(10f, 8f), "Floor", 0);

        // ── 2. SOLID WALLS (Layer 7 = Wall -> blocks Mia AND real FlashlightController cone!) ──
        // Corridor outer left (stairwell back) & outer right (behind Floor 4 gate)
        CreateWall("Wall_West", mapRoot.transform, lit, new Vector2(-14.5f, 0f), new Vector2(1f, 5f));
        CreateWall("Wall_East", mapRoot.transform, lit, new Vector2(24.5f, 0f), new Vector2(1f, 5f));

        // Corridor North wall (gap at x = -2.8..-1.2 for Room 301 doorway)
        CreateWall("Wall_CorrNorth_W", mapRoot.transform, lit, new Vector2(-8.65f, 2.5f), new Vector2(11.7f, 1f));
        CreateWall("Wall_CorrNorth_E", mapRoot.transform, lit, new Vector2(11.65f, 2.5f), new Vector2(25.7f, 1f));

        // Corridor South wall (gap at x = 8.2..9.8 for Room 303 doorway)
        CreateWall("Wall_CorrSouth_W", mapRoot.transform, lit, new Vector2(-2.9f, -2.5f), new Vector2(22.2f, 1f));
        CreateWall("Wall_CorrSouth_E", mapRoot.transform, lit, new Vector2(17.15f, -2.5f), new Vector2(14.7f, 1f));

        // Room 301 outer walls (x = -7..3, y = 2..10)
        CreateWall("Wall_301_West", mapRoot.transform, lit, new Vector2(-7.5f, 6.5f), new Vector2(1f, 9f));
        CreateWall("Wall_301_East", mapRoot.transform, lit, new Vector2(3.5f, 6.5f), new Vector2(1f, 9f));
        CreateWall("Wall_301_North", mapRoot.transform, lit, new Vector2(-2f, 10.5f), new Vector2(12f, 1f));

        // Room 303 outer walls (x = 4..14, y = -10..-2)
        CreateWall("Wall_303_West", mapRoot.transform, lit, new Vector2(3.5f, -6.5f), new Vector2(1f, 9f));
        CreateWall("Wall_303_East", mapRoot.transform, lit, new Vector2(14.5f, -6.5f), new Vector2(1f, 9f));
        CreateWall("Wall_303_South", mapRoot.transform, lit, new Vector2(9f, -10.5f), new Vector2(12f, 1f));

        // ── 3. STAIRWELL SPAWN & ATMOSPHERIC DECALS ──────────────────────────
        map.spawnPosition = new Vector3(-12.0f, 0f, 0f);
        CreatePropSprite("Stairwell_Floor2Entry", mapRoot.transform, stairwellSprite, lit, new Vector2(-12.6f, 0f), new Vector2(1.4f, 1.6f), "Floor_Details", 2);

        // Rain puddles & ceiling drips
        Vector2[] puddlePositions = { new Vector2(-8.2f, -0.7f), new Vector2(1.5f, 0.8f), new Vector2(12.8f, -0.5f), new Vector2(19.0f, 0.6f), new Vector2(-4.5f, 5.2f) };
        for (int i = 0; i < puddlePositions.Length; i++)
        {
            GameObject pObj = CreatePropSprite($"RainPuddle_{i}", mapRoot.transform, puddleSprite, lit, puddlePositions[i], Vector2.one * 1.15f, "Floor_Details", 2);
            pObj.AddComponent<Floor3PuddleRipple>();
        }

        // Cobwebs in dusty corners
        Vector2[] webPositions = { new Vector2(-13.4f, 1.5f), new Vector2(-6.5f, 9.5f), new Vector2(2.5f, 9.5f), new Vector2(4.5f, -9.5f), new Vector2(13.5f, -9.5f), new Vector2(23.2f, 1.5f) };
        for (int i = 0; i < webPositions.Length; i++)
        {
            CreatePropSprite($"Cobweb_{i}", mapRoot.transform, cobwebSprite, lit, webPositions[i], Vector2.one * 1.1f, "Objects_Above", 4);
        }

        // ── 4. DOORS & IRON STAIRWELL GATE ───────────────────────────────────
        map.door301 = CreateDoor("Door_Room301", mapRoot.transform, doorWoodSprite, null, lit, new Vector2(-2.0f, 2.35f), new Vector2(1.6f, 0.9f), Floor3InteractType.Door301);
        map.door301.SetDoorState(false);
        map.interactables.Add(map.door301);

        map.door303 = CreateDoor("Door_Room303", mapRoot.transform, doorWoodSprite, null, lit, new Vector2(9.0f, -2.35f), new Vector2(1.6f, 0.9f), Floor3InteractType.Door303);
        map.door303.SetDoorState(false);
        map.interactables.Add(map.door303);

        map.floor4Gate = CreateDoor("Floor4_IronGate", mapRoot.transform, ironGateClosedSprite, ironGateOpenSprite, lit, new Vector2(22.6f, 0f), new Vector2(0.8f, 3.6f), Floor3InteractType.Floor4Gate);
        map.floor4Gate.interactRange = 2.2f;
        map.floor4Gate.SetDoorState(false);
        map.interactables.Add(map.floor4Gate);

        // ── 5. ROOM 301 PROPS (Hide Spots + Safe Puzzle Clues) ───────────────
        // Wardrobe (Hide Spot #1 + Hidden Wardrobe Note inside)
        GameObject wardObj = CreatePropSprite("Room301_Wardrobe", mapRoot.transform, wardrobeSprite, lit, new Vector2(-5.4f, 8.8f), new Vector2(1.25f, 1.25f), "Objects_Ground ", 5);
        AddSolidObstacle(wardObj, new Vector2(1.3f, 1.2f));
        Floor3Interactable wardInt = wardObj.AddComponent<Floor3Interactable>();
        wardInt.interactType = Floor3InteractType.HideWardrobe;
        wardInt.interactRange = 2.0f;
        wardInt.hideAnchor = CreateAnchor(wardObj.transform, "HideAnchor", new Vector2(0f, -0.1f));
        wardInt.exitAnchor = CreateAnchor(wardObj.transform, "ExitAnchor", new Vector2(0f, -1.35f));
        map.interactables.Add(wardInt);

        // Under the Bed (Hide Spot #2)
        GameObject bedObj = CreatePropSprite("Room301_Bed", mapRoot.transform, bedSprite, lit, new Vector2(1.1f, 8.4f), new Vector2(1.3f, 1.3f), "Objects_Ground ", 5);
        AddSolidObstacle(bedObj, new Vector2(1.9f, 1.2f));
        Floor3Interactable bedInt = bedObj.AddComponent<Floor3Interactable>();
        bedInt.interactType = Floor3InteractType.HideUnderBed;
        bedInt.interactRange = 2.1f;
        bedInt.hideAnchor = CreateAnchor(bedObj.transform, "HideAnchor", new Vector2(0f, -0.05f));
        bedInt.exitAnchor = CreateAnchor(bedObj.transform, "ExitAnchor", new Vector2(-1.45f, -0.5f));
        map.interactables.Add(bedInt);

        // Clue 1: Water-stained Desk Calendar ("14")
        GameObject calObj = CreatePropSprite("Room301_Calendar", mapRoot.transform, calendarSprite, lit, new Vector2(-5.9f, 4.6f), Vector2.one * 1.15f, "Objects_Ground ", 6);
        Floor3Interactable calInt = calObj.AddComponent<Floor3Interactable>();
        calInt.interactType = Floor3InteractType.CalendarClue;
        map.interactables.Add(calInt);

        // Clue 2: Shattered Wall Clock ("02" — revealed clearly in flashlight!)
        GameObject clkObj = CreatePropSprite("Room301_WallClock", mapRoot.transform, wallClockSprite, lit, new Vector2(-2.0f, 9.65f), Vector2.one * 1.15f, "Objects_Ground ", 6);
        Floor3Interactable clkInt = clkObj.AddComponent<Floor3Interactable>();
        clkInt.interactType = Floor3InteractType.ClockClue;
        clkInt.flashlightRevealOverlay = CreateGlowRing(clkObj.transform, unlit, new Color(0.95f, 0.85f, 0.55f, 0f), 1.0f);
        map.interactables.Add(clkInt);

        // 4-Digit Safe Lock
        GameObject safeObj = CreatePropSprite("Room301_Safe", mapRoot.transform, safeClosedSprite, lit, new Vector2(2.1f, 4.4f), Vector2.one * 1.25f, "Objects_Ground ", 6);
        AddSolidObstacle(safeObj, new Vector2(1.0f, 1.0f));
        Floor3Interactable safeInt = safeObj.AddComponent<Floor3Interactable>();
        safeInt.interactType = Floor3InteractType.SafeLock;
        safeInt.spriteRenderer = safeObj.GetComponent<SpriteRenderer>();
        safeInt.closedSprite = safeClosedSprite;
        safeInt.openSprite = safeOpenSprite;
        map.safeLock = safeInt;
        map.interactables.Add(safeInt);

        // ── 6. ROOM 303 PROPS (4 Evidence Notes + Memory Timeline Board Desk) ─
        Vector2[] notePositions =
        {
            new Vector2(5.4f, -4.1f),   // Card I (23:50)
            new Vector2(12.6f, -4.3f),  // Card II (02:00)
            new Vector2(5.6f, -8.5f),   // Card III (02:02)
            new Vector2(12.4f, -8.4f),  // Card IV (02:15)
        };
        for (int i = 0; i < 4; i++)
        {
            GameObject nObj = CreatePropSprite($"Room303_EvidenceNote_{i + 1}", mapRoot.transform, evidenceNoteSprite, lit, notePositions[i], Vector2.one * 1.1f, "Floor_Details", 6);
            Floor3Interactable nInt = nObj.AddComponent<Floor3Interactable>();
            nInt.interactType = Floor3InteractType.EvidenceNote;
            nInt.evidenceIndex = i;
            nInt.flashlightRevealOverlay = CreateGlowRing(nObj.transform, unlit, new Color(0.75f, 0.92f, 1f, 0f), 0.85f);
            map.interactables.Add(nInt);
        }

        // Wooden Study Desk with 4-Slot Memory Timeline Board & hidden drawer
        GameObject deskObj = CreatePropSprite("Room303_TimelineDesk", mapRoot.transform, deskBoardSprite, lit, new Vector2(9.0f, -7.2f), new Vector2(1.45f, 1.45f), "Objects_Ground ", 6);
        AddSolidObstacle(deskObj, new Vector2(2.4f, 1.2f));
        Floor3Interactable deskInt = deskObj.AddComponent<Floor3Interactable>();
        deskInt.interactType = Floor3InteractType.TimelineBoard;
        deskInt.interactRange = 2.2f;
        map.interactables.Add(deskInt);

        // ── 7. SCRIPTED GHOST PHANTOM & WET FOOTPRINTS (Trigger 1) ───────────
        map.ghostFamilyObject = CreatePropSprite("Trigger1_GhostFamily", mapRoot.transform, ghostFamilySprite, unlit, new Vector2(12.5f, 0.2f), Vector2.one * 1.45f, "Characters", 12);
        map.ghostFamilyObject.SetActive(false);

        map.wetFootprintsObject = CreatePropSprite("Trigger1_WetFootprints", mapRoot.transform, wetFootprintsSprite, lit, new Vector2(14.5f, -0.35f), Vector2.one * 1.5f, "Floor_Details", 4);
        map.wetFootprintsObject.SetActive(false);

        // ── 8. REAL 2D URP LIGHTING (5 Flickering Corridor Bulbs + Dim Rooms) ─
        float[] bulbXs = { -10f, -3f, 4f, 11f, 18.5f };
        for (int i = 0; i < bulbXs.Length; i++)
        {
            Light2D bulb = CreatePointLight($"CorridorBulb_{i}", mapRoot.transform, new Vector2(bulbXs[i], 1.15f), new Color(0.95f, 0.84f, 0.62f, 1f), 0.72f, 0.6f, 4.8f);
            map.corridorBulbs.Add(bulb);
        }

        map.roomLights.Add(CreatePointLight("Room301_DimLight", mapRoot.transform, new Vector2(-2f, 6.4f), new Color(0.68f, 0.72f, 0.84f, 1f), 0.34f, 0.4f, 6.2f));
        map.roomLights.Add(CreatePointLight("Room303_DimLight", mapRoot.transform, new Vector2(9f, -6.2f), new Color(0.82f, 0.74f, 0.58f, 1f), 0.42f, 0.4f, 6.5f));
        map.room303DoorLeakLight = CreatePointLight("Room303_DoorLeakLight", mapRoot.transform, new Vector2(9.0f, -1.7f), new Color(0.96f, 0.80f, 0.48f, 1f), 0f, 0.2f, 2.8f);

        // ── 9. FLOOR 3 SHADOWY MONSTER ───────────────────────────────────────
        GameObject monObj = new GameObject("Floor3_Monster");
        monObj.transform.SetParent(mapRoot.transform, false);
        monObj.transform.position = new Vector3(19.5f, 0f, 0f);
        SpriteRenderer msr = monObj.AddComponent<SpriteRenderer>();
        msr.sprite = monsterSprite != null ? monsterSprite : ghostFamilySprite;
        msr.color = new Color(0.16f, 0.10f, 0.13f, 0.96f);
        msr.sharedMaterial = lit;
        msr.sortingLayerName = "Characters";
        msr.sortingOrder = 8;

        // Subtle glowing crimson eyes on the shadowy monster (unlit so they gleam in darkness!)
        GameObject eyes = new GameObject("GlowingEyes");
        eyes.transform.SetParent(monObj.transform, false);
        eyes.transform.localPosition = new Vector3(0f, 0.14f, 0f);
        SpriteRenderer eyeSr = eyes.AddComponent<SpriteRenderer>();
        eyeSr.sprite = CreateEyesSprite();
        eyeSr.sharedMaterial = unlit;
        eyeSr.sortingLayerName = "Characters";
        eyeSr.sortingOrder = 9;

        map.patrolWaypoints = new Vector2[]
        {
            new Vector2(18.5f, 0.1f),
            new Vector2(8.0f, 0.2f),
            new Vector2(-2.0f, 0.3f),
            new Vector2(-2.0f, 4.8f),  // Periodically searches Room 301!
            new Vector2(-4.4f, 6.2f),
            new Vector2(-2.0f, 4.0f),
            new Vector2(-2.0f, 0.2f),
            new Vector2(-9.5f, -0.2f),
            new Vector2(3.0f, 0.0f),
        };

        map.monsterAI = monObj.AddComponent<Floor3MonsterAI>();
        map.monsterAI.spriteRenderer = msr;
        map.monsterAI.Initialize(controller, map.patrolWaypoints);

        return map;
    }

    private static GameObject CreateTiledArea(string name, Transform parent, Sprite sprite, Material mat, Vector2 center, Vector2 size, string sortingLayer, int order)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(center.x, center.y, 0f);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.drawMode = SpriteDrawMode.Tiled;
        sr.size = size;
        sr.sharedMaterial = mat;
        sr.sortingLayerName = sortingLayer;
        sr.sortingOrder = order;
        return go;
    }

    private GameObject CreateWall(string name, Transform parent, Material mat, Vector2 center, Vector2 size)
    {
        GameObject go = new GameObject(name);
        go.layer = WallLayer;
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(center.x, center.y, 0f);

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = wallWoodSprite;
        sr.drawMode = SpriteDrawMode.Tiled;
        sr.size = size;
        sr.sharedMaterial = mat;
        sr.sortingLayerName = "Walls_Bottom";
        sr.sortingOrder = 3;

        BoxCollider2D col = go.AddComponent<BoxCollider2D>();
        col.size = size;
        return go;
    }

    private static Floor3Interactable CreateDoor(string name, Transform parent, Sprite closedSpr, Sprite openSpr, Material mat, Vector2 pos, Vector2 colliderSize, Floor3InteractType type)
    {
        GameObject go = new GameObject(name);
        go.layer = WallLayer;
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(pos.x, pos.y, 0f);

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = closedSpr;
        sr.sharedMaterial = mat;
        sr.sortingLayerName = "Objects_Ground ";
        sr.sortingOrder = 5;
        if (type == Floor3InteractType.Floor4Gate)
        {
            go.transform.localScale = new Vector3(1.25f, 1.55f, 1f);
        }
        else
        {
            go.transform.localScale = new Vector3(1.55f, 0.72f, 1f);
        }

        BoxCollider2D col = go.AddComponent<BoxCollider2D>();
        col.size = new Vector2(colliderSize.x / go.transform.localScale.x, colliderSize.y / go.transform.localScale.y);

        Floor3Interactable inter = go.AddComponent<Floor3Interactable>();
        inter.interactType = type;
        inter.spriteRenderer = sr;
        inter.solidWallCollider = col;
        inter.closedSprite = closedSpr;
        inter.openSprite = openSpr;
        return inter;
    }

    private static GameObject CreatePropSprite(string name, Transform parent, Sprite sprite, Material mat, Vector2 pos, Vector2 scale, string sortingLayer, int order)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(pos.x, pos.y, 0f);
        go.transform.localScale = new Vector3(scale.x, scale.y, 1f);

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sharedMaterial = mat;
        sr.sortingLayerName = sortingLayer;
        sr.sortingOrder = order;
        return go;
    }

    private static void AddSolidObstacle(GameObject go, Vector2 size)
    {
        BoxCollider2D col = go.AddComponent<BoxCollider2D>();
        col.size = new Vector2(size.x / go.transform.localScale.x, size.y / go.transform.localScale.y);
    }

    private static Transform CreateAnchor(Transform parent, string name, Vector2 localOffset)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(localOffset.x, localOffset.y, 0f);
        return go.transform;
    }

    private static SpriteRenderer CreateGlowRing(Transform parent, Material unlitMat, Color color, float scale)
    {
        GameObject go = new GameObject("FlashlightRevealGlow");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localScale = Vector3.one * scale;

        Texture2D tex = new Texture2D(32, 32, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
        Color[] px = new Color[32 * 32];
        for (int y = 0; y < 32; y++)
        {
            for (int x = 0; x < 32; x++)
            {
                float dx = (x - 15.5f) / 15.5f;
                float dy = (y - 15.5f) / 15.5f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float ring = Mathf.Clamp01(1f - Mathf.Abs(r - 0.72f) * 3.8f);
                px[y * 32 + x] = new Color(1f, 1f, 1f, ring);
            }
        }
        tex.SetPixels(px);
        tex.Apply(false, true);

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = Sprite.Create(tex, new Rect(0, 0, 32, 32), new Vector2(0.5f, 0.5f), 32f);
        sr.sharedMaterial = unlitMat;
        sr.color = color;
        sr.sortingLayerName = "Objects_Above";
        sr.sortingOrder = 10;
        return sr;
    }

    private static Sprite CreateEyesSprite()
    {
        Texture2D tex = new Texture2D(16, 8, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        Color[] px = new Color[16 * 8];
        Color eyeCol = new Color(0.98f, 0.18f, 0.20f, 1f);
        for (int y = 3; y <= 4; y++)
        {
            px[y * 16 + 4] = eyeCol;
            px[y * 16 + 5] = eyeCol;
            px[y * 16 + 10] = eyeCol;
            px[y * 16 + 11] = eyeCol;
        }
        tex.SetPixels(px);
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, 16, 8), new Vector2(0.5f, 0.5f), 32f);
    }

    private static Light2D CreatePointLight(string name, Transform parent, Vector2 pos, Color color, float intensity, float innerRadius, float outerRadius)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(pos.x, pos.y, 0f);
        Light2D light = go.AddComponent<Light2D>();
        light.lightType = Light2D.LightType.Point;
        light.color = color;
        light.intensity = intensity;
        light.pointLightInnerRadius = innerRadius;
        light.pointLightOuterRadius = outerRadius;
        light.falloffIntensity = 0.65f;
        return light;
    }
}

/// <summary>
/// Subtle breathing ripple animation for ceiling rain puddles.
/// </summary>
public class Floor3PuddleRipple : MonoBehaviour
{
    private Vector3 baseScale;
    private float phase;

    private void Start()
    {
        baseScale = transform.localScale;
        phase = Random.Range(0f, 6.28f);
    }

    private void Update()
    {
        float pulse = 1f + 0.03f * Mathf.Sin(Time.time * 2.2f + phase);
        transform.localScale = new Vector3(baseScale.x * pulse, baseScale.y * (2f - pulse), 1f);
    }
}
