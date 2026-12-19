using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Runtime map builder for Chapter 5: Floor 4 (The Finale).
/// Builds BOTH:
/// 1) Top-Down Floor 4 Map around y = 0:
///    - Main Lounge (x = -16..24, y = -2.5..2.5) with Stairwell (-15, 0) & Lounge Safe Point (-11, 0)
///    - Room 401 (Old Piano Parlor: -12..-4, 2.5..9.5) + Toilet 401 (-10..-6, 9.5..13.0)
///    - Room 402 (Child Mia's Bedroom: 0..8, 2.5..9.5) + Toilet 402 (2..6, 9.5..13.0)
///    - Room 403 (Parents' Master Suite: 13..23, 2.5..9.5) + Toilet 403 (15..19, 9.5..13.0)
///    All solid walls & closed doors placed on Layer 7 (Wall) for proper FlashlightController raycast blocking.
/// 2) Isolated Horizontal 2D Side-Scroller Boss Domain ("Mario View") at y = -120 (x = 0..72) with
///    destructible hotel furniture, ceiling lights, glowing Room 403 exit door, and Giant Hunched Boss.
/// </summary>
public class Floor4MapBuilder : MonoBehaviour
{
    public class BuiltFloor4
    {
        public Vector3 stairwellSpawn = new Vector3(-15.0f, 0.0f, 0f);
        public Vector3 loungeSafePoint = new Vector3(-11.0f, 0.0f, 0f);
        public Vector3 room403Center = new Vector3(18.0f, 6.0f, 0f);

        public readonly List<Floor4Interactable> interactables = new List<Floor4Interactable>();
        public readonly List<Light2D> loungeFlickerLights = new List<Light2D>();
        public readonly List<GameObject> postBossClawScars = new List<GameObject>();
        public readonly List<Floor4DestructibleProp> domainProps = new List<Floor4DestructibleProp>();
        public readonly List<Light2D> domainCeilingLights = new List<Light2D>();

        public Floor4Interactable door401;
        public Floor4Interactable door402;
        public Floor4Interactable door403;
        public GameObject room403ShadowBarrier;
        public Light2D room403Moonlight;
        public GameObject mirrorGhostSilhouette;
        public Floor4GiantBoss giantBoss;
        public Transform room403GhostStageRoot;
    }

    [Header("Reusable Floor 3 / Hotel Sprites (Optional Inspector Assignments)")]
    public Sprite floorCorridorSprite;
    public Sprite floorRoomSprite;
    public Sprite wallWoodSprite;
    public Sprite doorWoodSprite;
    public Sprite bedSprite;
    public Sprite stairwellSprite;
    public Sprite puddleSprite;
    public Sprite cobwebSprite;

    [Header("URP 2D Materials")]
    public Material spriteLitMaterial;
    public Material spriteUnlitMaterial;

    private const int WallLayer = 7;

    public BuiltFloor4 BuildAll()
    {
        BuiltFloor4 built = new BuiltFloor4();

        GameObject topDownRoot = new GameObject("Floor4_TopDownMap");
        topDownRoot.transform.SetParent(transform, false);

        BuildTopDownFloors(topDownRoot.transform);
        BuildTopDownWallsAndDoors(topDownRoot.transform, built);
        BuildTopDownPropsAndClues(topDownRoot.transform, built);
        BuildTopDownLights(topDownRoot.transform, built);

        GameObject domainRoot = new GameObject("Floor4_BossDomainStage");
        domainRoot.transform.SetParent(transform, false);
        BuildBossDomainStage(domainRoot.transform, built);

        return built;
    }

    // ── 1. Top-Down Floor 4 Construction (y ≈ 0) ──────────────────────────────────

    private void BuildTopDownFloors(Transform parent)
    {
        Sprite hallTile = floorCorridorSprite != null ? floorCorridorSprite : Floor4PixelSpriteFactory.GetWhiteSquare();
        Sprite roomTile = floorRoomSprite != null ? floorRoomSprite : Floor4PixelSpriteFactory.GetWhiteSquare();
        Sprite bathTile = Floor4PixelSpriteFactory.GetBathroomTile();
        Sprite rugTile = Floor4PixelSpriteFactory.GetCrimsonRugTile();

        // Main Lounge: x = -16..24, y = -2.5..2.5
        CreateTiledArea(parent, "LoungeFloor", -16f, -2.5f, 40f, 5f, hallTile, new Color(0.72f, 0.68f, 0.72f, 1f), "Floor", 0);
        // Crimson Lounge Runner Rug
        CreateTiledArea(parent, "LoungeRug", -13.5f, -0.75f, 34f, 1.5f, rugTile, Color.white, "Floor_Details", 1);

        // Room 401 (Piano Parlor): x = -12..-4, y = 2.5..9.5 + Toilet 401: x = -10..-6, y = 9.5..13.0
        CreateTiledArea(parent, "Room401Floor", -12f, 2.5f, 8f, 7f, roomTile, new Color(0.76f, 0.70f, 0.66f, 1f), "Floor", 0);
        CreateTiledArea(parent, "Toilet401Floor", -10f, 9.5f, 4f, 3.5f, bathTile, Color.white, "Floor", 0);

        // Room 402 (Child Mia's Bedroom): x = 0..8, y = 2.5..9.5 + Toilet 402: x = 2..6, y = 9.5..13.0
        CreateTiledArea(parent, "Room402Floor", 0f, 2.5f, 8f, 7f, roomTile, new Color(0.74f, 0.70f, 0.74f, 1f), "Floor", 0);
        CreateTiledArea(parent, "Toilet402Floor", 2f, 9.5f, 4f, 3.5f, bathTile, Color.white, "Floor", 0);

        // Room 403 (Parents' Master Suite): x = 13..23, y = 2.5..9.5 + Toilet 403: x = 15..19, y = 9.5..13.0
        CreateTiledArea(parent, "Room403Floor", 13f, 2.5f, 10f, 7f, roomTile, new Color(0.68f, 0.60f, 0.62f, 1f), "Floor", 0);
        CreateTiledArea(parent, "Toilet403Floor", 15f, 9.5f, 4f, 3.5f, bathTile, new Color(0.92f, 0.88f, 0.88f, 1f), "Floor", 0);
    }

    private void BuildTopDownWallsAndDoors(Transform parent, BuiltFloor4 built)
    {
        const float T = 0.55f;

        // Lounge South Wall (x = -16..24, y = -2.5)
        CreateWall(parent, "LoungeWall_S", 4f, -2.5f - T * 0.5f, 41f, T);
        // Lounge West Wall (x = -16, y = -2.5..2.5)
        CreateWall(parent, "LoungeWall_W", -16f - T * 0.5f, 0f, T, 5.6f);
        // Lounge East Wall (x = 24, y = -2.5..2.5)
        CreateWall(parent, "LoungeWall_E", 24f + T * 0.5f, 0f, T, 5.6f);

        // Lounge North Wall with doorways at x = -8 (Room 401), x = 4 (Room 402), x = 18 (Room 403)
        CreateWall(parent, "LoungeWall_N1", -12.5f, 2.5f, 7.0f, T);   // -16 .. -9
        CreateWall(parent, "LoungeWall_N2", -2.0f, 2.5f, 10.0f, T);   // -7 .. 3
        CreateWall(parent, "LoungeWall_N3", 11.0f, 2.5f, 12.0f, T);   // 5 .. 17
        CreateWall(parent, "LoungeWall_N4", 21.5f, 2.5f, 5.0f, T);    // 19 .. 24

        // Room 401 walls (-12..-4, 2.5..9.5) + Toilet 401 (-10..-6, 9.5..13.0) with doorway at x = -8, y = 9.5
        CreateWall(parent, "R401_W", -12f, 6.0f, T, 7.2f);
        CreateWall(parent, "R401_E", -4f, 6.0f, T, 7.2f);
        CreateWall(parent, "R401_NL", -10.5f, 9.5f, 3.0f, T); // -12..-9
        CreateWall(parent, "R401_NR", -5.5f, 9.5f, 3.0f, T);  // -7..-4
        CreateWall(parent, "T401_W", -10f, 11.25f, T, 3.8f);
        CreateWall(parent, "T401_E", -6f, 11.25f, T, 3.8f);
        CreateWall(parent, "T401_N", -8f, 13.0f, 4.6f, T);

        // Room 402 walls (0..8, 2.5..9.5) + Toilet 402 (2..6, 9.5..13.0) with doorway at x = 4, y = 9.5
        CreateWall(parent, "R402_W", 0f, 6.0f, T, 7.2f);
        CreateWall(parent, "R402_E", 8f, 6.0f, T, 7.2f);
        CreateWall(parent, "R402_NL", 1.5f, 9.5f, 3.0f, T);   // 0..3
        CreateWall(parent, "R402_NR", 6.5f, 9.5f, 3.0f, T);   // 5..8
        CreateWall(parent, "T402_W", 2f, 11.25f, T, 3.8f);
        CreateWall(parent, "T402_E", 6f, 11.25f, T, 3.8f);
        CreateWall(parent, "T402_N", 4f, 13.0f, 4.6f, T);

        // Room 403 walls (13..23, 2.5..9.5) + Toilet 403 (15..19, 9.5..13.0) with doorway at x = 17, y = 9.5
        CreateWall(parent, "R403_W", 13f, 6.0f, T, 7.2f);
        CreateWall(parent, "R403_E", 23f, 6.0f, T, 7.2f);
        CreateWall(parent, "R403_NL", 14.5f, 9.5f, 3.0f, T);  // 13..16
        CreateWall(parent, "R403_NR", 20.5f, 9.5f, 5.0f, T);  // 18..23
        CreateWall(parent, "T403_W", 15f, 11.25f, T, 3.8f);
        CreateWall(parent, "T403_E", 19f, 11.25f, T, 3.8f);
        CreateWall(parent, "T403_N", 17f, 13.0f, 4.6f, T);

        // Doors (Layer 7 while closed)
        built.door401 = CreateDoor(parent, "Door_Room401", new Vector3(-8f, 2.5f, 0f), false);
        built.door402 = CreateDoor(parent, "Door_Room402", new Vector3(4f, 2.5f, 0f), false);
        built.door403 = CreateDoor(parent, "Door_Room403", new Vector3(18f, 2.5f, 0f), true);
        built.interactables.Add(built.door401);
        built.interactables.Add(built.door402);
        built.interactables.Add(built.door403);

        // Room 403 Shadow Miasma Barrier (Active pre-boss; cleared after Boss Domain victory)
        GameObject barrier = new GameObject("Room403_ShadowBarrier");
        barrier.transform.SetParent(parent, false);
        barrier.transform.position = new Vector3(18f, 2.2f, 0f);
        barrier.transform.localScale = new Vector3(1.55f, 1.25f, 1f);
        SpriteRenderer bSR = barrier.AddComponent<SpriteRenderer>();
        bSR.sprite = Floor4PixelSpriteFactory.GetShadowMiasmaBarrier();
        if (spriteUnlitMaterial != null) bSR.sharedMaterial = spriteUnlitMaterial;
        bSR.sortingLayerName = "Objects_Above";
        bSR.sortingOrder = 10;
        built.room403ShadowBarrier = barrier;
    }

    private void BuildTopDownPropsAndClues(Transform parent, BuiltFloor4 built)
    {
        // Stairwell Entry from Floor 3 (-15, 0)
        CreateStaticSprite(parent, "Stairwell_FromFloor3", new Vector3(-15.0f, 0.0f, 0f),
            stairwellSprite != null ? stairwellSprite : Floor4PixelSpriteFactory.GetWhiteSquare(),
            new Vector3(1.3f, 1.3f, 1f), "Floor_Details", 2, Color.white);

        // Lounge Safe Point Warm Floor Lamp (-11, 1.55)
        GameObject lamp = CreateStaticSprite(parent, "SafePoint_FloorLamp", new Vector3(-11.0f, 1.65f, 0f),
            Floor4PixelSpriteFactory.GetFloorLamp(), new Vector3(1.25f, 1.25f, 1f), "Objects_Ground ", 4, Color.white);
        built.interactables.Add(AddInteractable(lamp, Floor4Interactable.InteractType.LoungeSafePoint, "Warm Lamp", 2.0f));

        // Decorative lounge cobwebs & puddles
        if (cobwebSprite != null)
        {
            CreateStaticSprite(parent, "Cobweb_1", new Vector3(-14.5f, 1.9f, 0f), cobwebSprite, Vector3.one, "Floor_Details", 3, new Color(1, 1, 1, 0.7f));
            CreateStaticSprite(parent, "Cobweb_2", new Vector3(11.5f, 1.9f, 0f), cobwebSprite, Vector3.one, "Floor_Details", 3, new Color(1, 1, 1, 0.7f));
        }
        if (puddleSprite != null)
        {
            CreateStaticSprite(parent, "Puddle_1", new Vector3(-2.5f, -1.2f, 0f), puddleSprite, new Vector3(1.4f, 1.1f, 1f), "Floor_Details", 2, new Color(0.8f, 0.85f, 0.95f, 0.7f));
            CreateStaticSprite(parent, "Puddle_2", new Vector3(10.5f, -1.3f, 0f), puddleSprite, new Vector3(1.5f, 1.1f, 1f), "Floor_Details", 2, new Color(0.8f, 0.85f, 0.95f, 0.7f));
        }

        // Post-boss giant claw gouge scars across Lounge floor (hidden until bossDefeated)
        float[] scarXs = { -7.5f, -2.0f, 3.5f, 9.0f, 14.5f, 17.8f };
        for (int i = 0; i < scarXs.Length; i++)
        {
            GameObject scar = CreateStaticSprite(parent, $"PostBossClawScar_{i}",
                new Vector3(scarXs[i], (i % 2 == 0) ? 0.35f : -0.45f, 0f),
                Floor4PixelSpriteFactory.GetClawGougeDecal(), new Vector3(1.5f, 1.25f, 1f),
                "Floor_Details", 4, Color.white);
            scar.SetActive(false);
            built.postBossClawScars.Add(scar);
        }

        // ── Room 401 (Old Piano Parlor) & Toilet 401 ──
        GameObject piano = CreateStaticSprite(parent, "Room401_UprightPiano", new Vector3(-10.2f, 7.6f, 0f),
            Floor4PixelSpriteFactory.GetUprightPiano(), new Vector3(1.35f, 1.35f, 1f), "Objects_Ground ", 5, Color.white);
        AddSolidBox(piano, new Vector2(1.4f, 0.85f));
        built.interactables.Add(AddInteractable(piano, Floor4Interactable.InteractType.Room401Piano, "Old Piano", 2.1f));

        GameObject tornPhoto = CreateStaticSprite(parent, "Room401_TornPhoto", new Vector3(-5.8f, 5.2f, 0f),
            Floor4PixelSpriteFactory.GetTornPhoto(), new Vector3(1.1f, 1.1f, 1f), "Objects_Ground ", 5, Color.white);
        built.interactables.Add(AddInteractable(tornPhoto, Floor4Interactable.InteractType.Room401TornPhoto, "Torn Photo", 1.85f));

        // Toilet 401 props & Mirror Micro-Scare
        CreateStaticSprite(parent, "Toilet401_Bowl", new Vector3(-9.1f, 11.7f, 0f),
            Floor4PixelSpriteFactory.GetToiletProp(), Vector3.one, "Objects_Ground ", 4, Color.white);
        CreateStaticSprite(parent, "Toilet401_Sink", new Vector3(-7.0f, 12.1f, 0f),
            Floor4PixelSpriteFactory.GetSinkProp(false), Vector3.one, "Objects_Ground ", 4, Color.white);
        GameObject mirror401 = CreateStaticSprite(parent, "Toilet401_Mirror", new Vector3(-7.0f, 12.65f, 0f),
            Floor4PixelSpriteFactory.GetCrackedMirror(), new Vector3(1.15f, 1.15f, 1f), "Walls_Top", 6, Color.white);
        built.interactables.Add(AddInteractable(mirror401, Floor4Interactable.InteractType.Toilet401Mirror, "Cracked Mirror", 2.15f));

        // Unlit Boss silhouette reflection inside Mirror 401 (hidden until micro-scare triggers)
        GameObject mirrorGhost = CreateStaticSprite(parent, "MirrorBossFlash", new Vector3(-7.0f, 12.68f, 0f),
            Floor4PixelSpriteFactory.GetBossGlowingEyes(), new Vector3(1.1f, 1.1f, 1f), "Walls_Top", 8, Color.white, unlit: true);
        mirrorGhost.SetActive(false);
        built.mirrorGhostSilhouette = mirrorGhost;

        // ── Room 402 (Child Mia's Bedroom) & Toilet 402 ──
        CreateStaticSprite(parent, "Room402_ChildBed", new Vector3(1.8f, 7.6f, 0f),
            bedSprite != null ? bedSprite : Floor4PixelSpriteFactory.GetDestructiblePropSprite(0, false),
            new Vector3(1.05f, 1.05f, 1f), "Objects_Ground ", 4, new Color(0.88f, 0.84f, 0.92f, 1f));

        GameObject crayon = CreateStaticSprite(parent, "Room402_CrayonDrawing", new Vector3(5.6f, 5.4f, 0f),
            Floor4PixelSpriteFactory.GetCrayonDrawing(), new Vector3(1.15f, 1.15f, 1f), "Floor_Details", 4, Color.white);
        built.interactables.Add(AddInteractable(crayon, Floor4Interactable.InteractType.Room402CrayonDrawing, "Crayon Drawing", 1.95f));

        // Toilet 402 props & Subtle Yellow Sedative Vial clue
        CreateStaticSprite(parent, "Toilet402_Bowl", new Vector3(2.9f, 11.7f, 0f),
            Floor4PixelSpriteFactory.GetToiletProp(), Vector3.one, "Objects_Ground ", 4, Color.white);
        CreateStaticSprite(parent, "Toilet402_Sink", new Vector3(5.0f, 12.1f, 0f),
            Floor4PixelSpriteFactory.GetSinkProp(false), Vector3.one, "Objects_Ground ", 4, Color.white);
        GameObject vial = CreateStaticSprite(parent, "Toilet402_YellowVial", new Vector3(5.0f, 12.2f, 0f),
            Floor4PixelSpriteFactory.GetYellowSedativeVial(), new Vector3(0.95f, 0.95f, 1f), "Objects_Above", 6, Color.white);
        built.interactables.Add(AddInteractable(vial, Floor4Interactable.InteractType.Toilet402MedicineCabinet, "Medicine Cabinet", 2.15f));

        // ── Room 403 (Parents' Master Suite — Crime Scene) & Toilet 403 ──
        CreateStaticSprite(parent, "Room403_MasterBed", new Vector3(20.8f, 7.5f, 0f),
            bedSprite != null ? bedSprite : Floor4PixelSpriteFactory.GetDestructiblePropSprite(0, false),
            new Vector3(1.45f, 1.35f, 1f), "Objects_Ground ", 4, new Color(0.75f, 0.68f, 0.70f, 1f));

        GameObject bloodStain = CreateStaticSprite(parent, "Room403_CrimeStain", new Vector3(18.0f, 5.5f, 0f),
            Floor4PixelSpriteFactory.GetCrimeBloodStain(), new Vector3(1.55f, 1.55f, 1f), "Floor_Details", 3, Color.white);
        built.interactables.Add(AddInteractable(bloodStain, Floor4Interactable.InteractType.Room403BloodStain, "Crime Scene", 2.1f));

        // The Old Closet & glowing Memory Shard #4 (Primary trigger for Act IV Memory Review)
        GameObject closet = CreateStaticSprite(parent, "Room403_OldCloset", new Vector3(14.3f, 8.25f, 0f),
            Floor4PixelSpriteFactory.GetRoom403Closet(), new Vector3(1.25f, 1.25f, 1f), "Objects_Ground ", 6, Color.white);
        AddSolidBox(closet, new Vector2(1.1f, 0.9f));
        built.interactables.Add(AddInteractable(closet, Floor4Interactable.InteractType.Room403ClosetShard, "Old Closet", 2.3f));

        // Subtle glowing Memory Shard #4 visual floating at the closet crack
        CreateStaticSprite(closet.transform, "MemoryShard4Glow", new Vector3(0f, -0.15f, 0f),
            Floor4PixelSpriteFactory.GetMemoryShard4Icon(), new Vector3(0.65f, 0.65f, 1f), "Objects_Above", 9, Color.white, unlit: true);

        // Toilet 403 props & Surgical Glove / Syringe evidence
        CreateStaticSprite(parent, "Toilet403_Bowl", new Vector3(15.9f, 11.7f, 0f),
            Floor4PixelSpriteFactory.GetToiletProp(), Vector3.one, "Objects_Ground ", 4, Color.white);
        GameObject bloodSink = CreateStaticSprite(parent, "Toilet403_BloodSink", new Vector3(17.9f, 12.1f, 0f),
            Floor4PixelSpriteFactory.GetSinkProp(true), new Vector3(1.05f, 1.05f, 1f), "Objects_Ground ", 5, Color.white);
        built.interactables.Add(AddInteractable(bloodSink, Floor4Interactable.InteractType.Toilet403EvidenceSink, "Blood-Stained Sink", 2.15f));

        // Ghost actor stage root inside Room 403 for Memory Review
        GameObject ghostStage = new GameObject("Room403_GhostStage");
        ghostStage.transform.SetParent(parent, false);
        ghostStage.transform.position = new Vector3(18.0f, 6.2f, 0f);
        built.room403GhostStageRoot = ghostStage.transform;
    }

    private void BuildTopDownLights(Transform parent, BuiltFloor4 built)
    {
        // Warm Lounge Safe Point floor lamp light (#F2C679, intensity 0.85)
        CreatePointLight(parent, "SafePointLight", new Vector3(-11.0f, 1.4f, 0f),
            new Color(0.95f, 0.78f, 0.47f, 1f), 0.95f, 5.2f);

        // Flickering Lounge overhead bulbs
        float[] bulbXs = { -14f, -4f, 4f, 12f, 20f };
        for (int i = 0; i < bulbXs.Length; i++)
        {
            Light2D l = CreatePointLight(parent, $"LoungeBulb_{i}", new Vector3(bulbXs[i], 0.4f, 0f),
                new Color(0.76f, 0.72f, 0.66f, 1f), 0.55f, 4.8f);
            built.loungeFlickerLights.Add(l);
        }

        // Subtle cool room/bathroom ambience
        CreatePointLight(parent, "Room401Light", new Vector3(-8f, 6.5f, 0f), new Color(0.55f, 0.62f, 0.80f, 1f), 0.48f, 5.5f);
        CreatePointLight(parent, "Room402Light", new Vector3(4f, 6.5f, 0f), new Color(0.62f, 0.58f, 0.75f, 1f), 0.45f, 5.5f);

        // Room 403 Pale Moonlight (brightens post-boss when Room 403 opens)
        built.room403Moonlight = CreatePointLight(parent, "Room403Moonlight", new Vector3(18f, 6.5f, 0f),
            new Color(0.68f, 0.78f, 0.96f, 1f), 0.25f, 7.5f);

        // Warm crimson glow on Room 403 Closet Memory Shard #4
        CreatePointLight(parent, "ClosetShardLight", new Vector3(14.3f, 8.0f, 0f),
            new Color(0.92f, 0.26f, 0.30f, 1f), 0.75f, 2.8f);
    }

    // ── 2. Horizontal 2D Side-Scroller Boss Domain Stage (y = -120, x = 0..72) ────

    private void BuildBossDomainStage(Transform parent, BuiltFloor4 built)
    {
        float y = Floor4BossDomainController.DomainFloorY;

        // Parallax nightmare hotel wallpaper backdrop (x = -4..76, y = -121.2 .. -112.5)
        Sprite wallBg = Floor4PixelSpriteFactory.GetDomainWallpaperTile();
        CreateTiledArea(parent, "DomainWallpaper", -4f, y - 0.6f, 80f, 8.6f, wallBg,
            new Color(0.85f, 0.72f, 0.76f, 1f), "Background  ", 0);

        // Side-view wooden floorboard strip (x = -4..76, y = -121.3 .. -120.3)
        Sprite floorStrip = Floor4PixelSpriteFactory.GetDomainFloorboardTile();
        CreateTiledArea(parent, "DomainFloorboards", -4f, y - 1.35f, 80f, 1.0f, floorStrip,
            Color.white, "Floor", 2);

        // Dark ceiling beams overhead (y = -113.5)
        CreateTiledArea(parent, "DomainCeilingBeam", -4f, y + 6.5f, 80f, 1.5f,
            Floor4PixelSpriteFactory.GetWhiteSquare(), new Color(0.05f, 0.03f, 0.04f, 1f), "Walls_Top", 5);

        // Destructible hotel furniture props spaced every ~3.4 units along x = 7..66
        int idx = 0;
        for (float px = 7.5f; px <= 66.0f; px += 3.35f)
        {
            GameObject propGO = new GameObject($"DomainProp_{idx}");
            propGO.transform.SetParent(parent, false);
            propGO.transform.position = new Vector3(px, y - 0.35f, 0f);
            propGO.transform.localScale = new Vector3(1.25f, 1.25f, 1f);
            Floor4DestructibleProp prop = propGO.AddComponent<Floor4DestructibleProp>();
            prop.Setup(idx % 4, y - 0.35f, spriteLitMaterial);
            built.domainProps.Add(prop);
            idx++;
        }

        // Nightmare ceiling lights every 8 units
        for (float lx = 4f; lx <= 68f; lx += 8f)
        {
            Color col = lx >= 48f ? new Color(0.95f, 0.20f, 0.22f, 1f) : new Color(0.90f, 0.56f, 0.42f, 1f);
            Light2D l = CreatePointLight(parent, $"DomainLamp_{lx:0}", new Vector3(lx, y + 4.8f, 0f), col, 0.95f, 7.8f);
            built.domainCeilingLights.Add(l);
        }

        // Glowing White Room 403 Escape Doorway at x = 70.8
        CreateStaticSprite(parent, "Domain_EscapePortalDoor", new Vector3(70.8f, y - 0.35f, 0f),
            Floor4PixelSpriteFactory.GetGlowingPortalDoor(), new Vector3(1.55f, 1.65f, 1f),
            "Objects_Ground ", 6, Color.white, unlit: true);
        CreatePointLight(parent, "DomainPortalLight", new Vector3(70.2f, y + 1.5f, 0f),
            new Color(1.0f, 0.96f, 0.90f, 1f), 2.1f, 8.5f);

        // Giant Hunched Boss
        GameObject bossGO = new GameObject("Floor4_GiantHunchedBoss");
        bossGO.transform.SetParent(parent, false);
        Floor4GiantBoss boss = bossGO.AddComponent<Floor4GiantBoss>();
        boss.BuildRig(spriteLitMaterial, spriteUnlitMaterial);
        built.giantBoss = boss;
    }

    // ── Helper Builders ───────────────────────────────────────────────────────────

    private void CreateTiledArea(Transform parent, string label, float x0, float y0, float width, float height,
        Sprite sprite, Color tint, string sortingLayer, int sortingOrder)
    {
        GameObject go = new GameObject(label);
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(x0 + width * 0.5f, y0 + height * 0.5f, 0f);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.drawMode = SpriteDrawMode.Tiled;
        sr.size = new Vector2(width, height);
        sr.color = tint;
        if (spriteLitMaterial != null) sr.sharedMaterial = spriteLitMaterial;
        sr.sortingLayerName = sortingLayer;
        sr.sortingOrder = sortingOrder;
    }

    private void CreateWall(Transform parent, string label, float cx, float cy, float w, float h)
    {
        GameObject go = new GameObject(label);
        go.layer = WallLayer;
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(cx, cy, 0f);

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = wallWoodSprite != null ? wallWoodSprite : Floor4PixelSpriteFactory.GetWhiteSquare();
        sr.drawMode = SpriteDrawMode.Tiled;
        sr.size = new Vector2(w, h);
        sr.color = new Color(0.32f, 0.24f, 0.22f, 1f);
        if (spriteLitMaterial != null) sr.sharedMaterial = spriteLitMaterial;
        sr.sortingLayerName = "Walls_Bottom";
        sr.sortingOrder = 2;

        BoxCollider2D col = go.AddComponent<BoxCollider2D>();
        col.size = new Vector2(w, h);
    }

    private Floor4Interactable CreateDoor(Transform parent, string label, Vector3 pos, bool locked)
    {
        GameObject go = new GameObject(label);
        go.layer = WallLayer;
        go.transform.SetParent(parent, false);
        go.transform.position = pos;

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = doorWoodSprite != null ? doorWoodSprite : Floor4PixelSpriteFactory.GetWhiteSquare();
        sr.drawMode = SpriteDrawMode.Sliced;
        sr.size = new Vector2(2.0f, 0.55f);
        sr.color = locked ? new Color(0.55f, 0.36f, 0.34f, 1f) : new Color(0.82f, 0.68f, 0.56f, 1f);
        if (spriteLitMaterial != null) sr.sharedMaterial = spriteLitMaterial;
        sr.sortingLayerName = "Walls_Bottom";
        sr.sortingOrder = 5;

        BoxCollider2D col = go.AddComponent<BoxCollider2D>();
        col.size = new Vector2(2.0f, 0.55f);

        Floor4Interactable inter = go.AddComponent<Floor4Interactable>();
        inter.interactType = Floor4Interactable.InteractType.Door;
        inter.promptLabel = "Open Door";
        inter.interactRange = 2.0f;
        inter.isLocked = locked;
        inter.isOpen = false;
        inter.doorCollider = col;
        inter.doorSpriteRenderer = sr;
        return inter;
    }

    private GameObject CreateStaticSprite(Transform parent, string label, Vector3 pos, Sprite sprite,
        Vector3 scale, string sortingLayer, int sortingOrder, Color tint, bool unlit = false)
    {
        GameObject go = new GameObject(label);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = tint;
        Material mat = unlit ? spriteUnlitMaterial : spriteLitMaterial;
        if (mat != null) sr.sharedMaterial = mat;
        sr.sortingLayerName = sortingLayer;
        sr.sortingOrder = sortingOrder;
        return go;
    }

    private static void AddSolidBox(GameObject go, Vector2 size)
    {
        BoxCollider2D col = go.AddComponent<BoxCollider2D>();
        col.size = size;
    }

    private static Floor4Interactable AddInteractable(GameObject go, Floor4Interactable.InteractType type, string label, float range)
    {
        Floor4Interactable inter = go.AddComponent<Floor4Interactable>();
        inter.interactType = type;
        inter.promptLabel = label;
        inter.interactRange = range;
        return inter;
    }

    private static Light2D CreatePointLight(Transform parent, string label, Vector3 pos, Color color, float intensity, float outerRadius)
    {
        GameObject go = new GameObject(label);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        Light2D l = go.AddComponent<Light2D>();
        l.lightType = Light2D.LightType.Point;
        l.color = color;
        l.intensity = intensity;
        l.pointLightOuterRadius = outerRadius;
        l.pointLightInnerRadius = outerRadius * 0.22f;
        return l;
    }
}
