using System.Collections.Generic;
using Pelican;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.UI;
using static Pelican.Grade;
using static Pelican.SizeClass;
using static Pelican.RigGroup;
using static Pelican.Habitat;

/// 상단 메뉴 [Pelican] 에서 실행.
/// - 데이터 생성: 이미 있는 에셋은 건드리지 않음 (수정한 값 유지)
/// - 씬 생성: Game / MainMenu 씬을 새로 만듦 (기존 씬을 덮어씀)
public static class PelicanProjectBuilder
{
    const string Root = "Assets/Pelican";
    const string DataDir = Root + "/Data";
    const string MatDir = Root + "/Materials";
    const string SceneDir = Root + "/Scenes";

    static Font font;
    static readonly Color Navy = new Color(0.106f, 0.227f, 0.294f);
    static readonly Color Cream = new Color(1f, 0.965f, 0.878f);
    static readonly Color Gray = new Color(0.35f, 0.42f, 0.46f);
    static readonly Color Dim = new Color(0.04f, 0.11f, 0.15f, 0.65f);
    static readonly Color PanelDark = new Color(0.055f, 0.15f, 0.2f, 0.6f);
    static readonly Color Pink = new Color(1f, 0.85f, 0.82f);

    [MenuItem("Pelican/1. 전체 생성 (데이터 + 씬)", priority = 0)]
    public static void BuildAll()
    {
        BuildData();
        BuildMenuScene();
        BuildGameScene();
        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(SceneDir + "/MainMenu.unity", true),
            new EditorBuildSettingsScene(SceneDir + "/Game.unity", true),
        };
        Debug.Log("[Pelican] 게임 틀 생성 완료. MainMenu 씬에서 Play 하세요.");
    }

    // =====================================================================
    // 데이터
    // =====================================================================
    struct Row
    {
        public string n; public Grade g; public SizeClass s; public RigGroup r; public Habitat h; public int hits; public bool thief;
        public Row(string n, Grade g, SizeClass s, RigGroup r = StandardFish, Habitat h = Water, int hits = 0, bool thief = false)
        { this.n = n; this.g = g; this.s = s; this.r = r; this.h = h; this.hits = hits; this.thief = thief; }
    }

    static List<Row> CreatureTable()
    {
        return new List<Row>
        {
            new Row("피래미", Common, S), new Row("멸치", Common, S), new Row("송사리", Common, S), new Row("붕어", Common, L),
            new Row("빙어", Common, S), new Row("갈겨니", Common, S), new Row("버들치", Common, S), new Row("꺽지", Common, M),
            new Row("모래무지", Common, M), new Row("미꾸라지", Common, S), new Row("망둥이", Common, M), new Row("정어리", Common, M),
            new Row("전갱이", Common, L), new Row("청어", Common, L), new Row("꽁치", Common, M), new Row("학꽁치", Common, M),
            new Row("가재", Common, M, Crustacean, Land), new Row("개구리", Common, M, Frog, Land),

            new Row("고등어", Uncommon, M), new Row("메기", Uncommon, L), new Row("배스", Uncommon, M), new Row("잉어", Uncommon, L),
            new Row("블루길", Uncommon, S), new Row("쏘가리", Uncommon, M), new Row("숭어", Uncommon, L), new Row("우럭", Uncommon, M),
            new Row("노래미", Uncommon, S), new Row("볼락", Uncommon, S), new Row("삼치", Uncommon, L), new Row("갈치", Uncommon, L, Eel),
            new Row("장어", Uncommon, M, Eel), new Row("오징어", Uncommon, M, Cephalopod), new Row("꽃게", Uncommon, S, Crustacean, Land),

            new Row("가물치", Rare, L, StandardFish, Water, 14), new Row("연어", Rare, L), new Row("무지개송어", Rare, M), new Row("참돔", Rare, M),
            new Row("방어", Rare, L), new Row("광어", Rare, M), new Row("복어", Rare, S, StandardFish, Water, 18), new Row("피라냐", Rare, S, StandardFish, Water, 15),
            new Row("곰치", Rare, M, Eel, Water, 12), new Row("가오리", Rare, L, Flat), new Row("거북이", Rare, M, Turtle),
            new Row("수달", Rare, M, Quadruped, Water, 0, true), new Row("뉴트리아", Rare, M, Quadruped),

            new Row("상어", Epic, L, StandardFish, Water, 5), new Row("참치", Epic, L), new Row("철갑상어", Epic, L), new Row("아귀", Epic, M),
            new Row("황새치", Epic, L, StandardFish, Water, 6), new Row("전기뱀장어", Epic, M, Eel, Water, 5), new Row("만타가오리", Epic, L, Flat),
            new Row("바다거북", Epic, M, Turtle), new Row("돌고래", Epic, M, Whale), new Row("악어", Epic, L, Quadruped, Water, 4),
            new Row("독수리", Epic, S, Bird, Sky, 6),

            new Row("백상아리", Legendary, L, StandardFish, Water, 1), new Row("망치상어", Legendary, M, StandardFish, Water, 2), new Row("돛새치", Legendary, M),
            new Row("개복치", Legendary, L), new Row("아라파이마", Legendary, S), new Row("자이언트 그루퍼", Legendary, M),
            new Row("범고래", Legendary, L, Whale, Water, 1), new Row("대왕오징어", Legendary, M, Cephalopod, Water, 2), new Row("대왕문어", Legendary, S, Cephalopod, Water, 2),

            new Row("고래", Mythic, L, Whale), new Row("고래상어", Mythic, L), new Row("일각고래", Mythic, S, Whale),
            new Row("실러캔스", Mythic, S), new Row("산갈치", Mythic, M, Eel),
        };
    }

    [MenuItem("Pelican/2. 데이터만 생성 (기존 값 유지)", priority = 1)]
    public static void BuildData()
    {
        EnsureFolder(DataDir + "/Creatures");
        EnsureFolder(DataDir + "/ShopItems");
        var balance = LoadOrCreate<GameBalance>(DataDir + "/GameBalance.asset");
        var db = LoadOrCreate<CreatureDatabase>(DataDir + "/PelicanDatabase.asset");
        db.creatures.Clear();
        db.shopItems.Clear();

        float[] gradeLen = { 0.35f, 0.6f, 0.9f, 1.6f, 2.6f, 4.5f };
        float[] classLen = { 0.75f, 1f, 1.3f };
        int idx = 0;
        foreach (var r in CreatureTable())
        {
            string path = DataDir + "/Creatures/" + idx.ToString("00") + "_" + r.n + ".asset";
            idx++;
            var d = AssetDatabase.LoadAssetAtPath<CreatureData>(path);
            if (d == null)
            {
                d = ScriptableObject.CreateInstance<CreatureData>();
                d.displayName = r.n; d.grade = r.g; d.sizeClass = r.s; d.rig = r.r; d.habitat = r.h;
                d.hitsToKillAt1x = r.hits; d.aggressive = r.hits > 0 && r.h != Sky; d.isThief = r.thief;
                d.visualLength = gradeLen[(int)r.g] * classLen[(int)r.s];
                AssetDatabase.CreateAsset(d, path);
            }
            db.creatures.Add(d);
        }

        var shop = new[]
        {
            new { n = "섬 업그레이드", k = ItemKind.IslandUpgrade, p = 20f, lim = 1, always = true },
            new { n = "의료키트", k = ItemKind.Medkit, p = 15f, lim = 1, always = false },
            new { n = "붕대", k = ItemKind.Bandage, p = 5f, lim = 5, always = false },
            new { n = "통조림", k = ItemKind.Canned, p = 10f, lim = 3, always = false },
            new { n = "권총", k = ItemKind.Pistol, p = 50f, lim = 1, always = false },
            new { n = "샷건", k = ItemKind.Shotgun, p = 70f, lim = 1, always = false },
            new { n = "스나이퍼", k = ItemKind.Sniper, p = 200f, lim = 1, always = false },
        };
        for (int i = 0; i < shop.Length; i++)
        {
            string path = DataDir + "/ShopItems/" + i.ToString("00") + "_" + shop[i].n + ".asset";
            var s = AssetDatabase.LoadAssetAtPath<ShopItemData>(path);
            if (s == null)
            {
                s = ScriptableObject.CreateInstance<ShopItemData>();
                s.displayName = shop[i].n; s.kind = shop[i].k; s.priceRareUnits = shop[i].p;
                s.limitPerVisit = shop[i].lim; s.alwaysListed = shop[i].always; s.listChance = 1f;
                AssetDatabase.CreateAsset(s, path);
            }
            db.shopItems.Add(s);
        }

        EditorUtility.SetDirty(db);
        EditorUtility.SetDirty(balance);
        AssetDatabase.SaveAssets();
    }

    // =====================================================================
    // 게임 씬
    // =====================================================================
    [MenuItem("Pelican/3. 게임 씬 다시 만들기", priority = 2)]
    public static void BuildGameScene()
    {
        var balance = AssetDatabase.LoadAssetAtPath<GameBalance>(DataDir + "/GameBalance.asset");
        if (balance == null) { BuildData(); balance = AssetDatabase.LoadAssetAtPath<GameBalance>(DataDir + "/GameBalance.asset"); }
        var db = AssetDatabase.LoadAssetAtPath<CreatureDatabase>(DataDir + "/PelicanDatabase.asset");
        EnsureFolder(SceneDir);
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        var sun = Object.FindFirstObjectByType<Light>();
        sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        var cam = Camera.main;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.75f, 0.88f, 0.95f);
        RenderSettings.fogStartDistance = 45f;
        RenderSettings.fogEndDistance = 120f;

        // ---------- 월드 (임시 에셋) ----------
        var world = new GameObject("World (임시 에셋 - 교체용)").transform;
        Part("Water (수면 y=0)", PrimitiveType.Plane, world, Vector3.zero, new Vector3(16, 1, 16), Mat("Water", new Color(0.25f, 0.62f, 0.85f, 0.55f), true));
        Part("Seabed", PrimitiveType.Plane, world, new Vector3(0, -6f, 0), new Vector3(16, 1, 16), Mat("Seabed", new Color(0.45f, 0.42f, 0.32f)));
        var island = Part("Island (섬, 반경 12)", PrimitiveType.Cylinder, world, Vector3.zero, new Vector3(24, 0.5f, 24), Mat("Sand", new Color(0.95f, 0.83f, 0.57f)));
        island.AddComponent<MeshCollider>().sharedMesh = island.GetComponent<MeshFilter>().sharedMesh;

        // 연못
        var pond = new GameObject("Pond (연못)").transform;
        pond.SetParent(world, false);
        pond.localPosition = new Vector3(-3.5f, 0.5f, 1.5f);
        Part("Water Surface", PrimitiveType.Cylinder, pond, new Vector3(0, 0.01f, 0), new Vector3(3.4f, 0.01f, 3.4f), Mat("PondWater", new Color(0.24f, 0.49f, 0.69f)));
        var trig = new GameObject("Trigger (넣는 곳)");
        trig.transform.SetParent(pond, false);
        var bc = trig.AddComponent<BoxCollider>();
        bc.isTrigger = true; bc.center = new Vector3(0, 0.8f, 0); bc.size = new Vector3(3.2f, 1.6f, 3.2f);
        trig.AddComponent<Pond>();

        // 야자나무 (오아시스)
        var palm = new GameObject("Palm Tree (야자나무)").transform;
        palm.SetParent(world, false);
        palm.localPosition = new Vector3(0, 0.5f, -2.5f);
        Part("Trunk", PrimitiveType.Cylinder, palm, new Vector3(0, 1.6f, 0), new Vector3(0.35f, 1.6f, 0.35f), Mat("Trunk", new Color(0.55f, 0.37f, 0.24f)), true);
        var leaf = Mat("Leaf", new Color(0.23f, 0.65f, 0.36f));
        for (int i = 0; i < 3; i++)
            Part("Leaf", PrimitiveType.Sphere, palm, new Vector3(0, 3.3f, 0), new Vector3(2.4f, 0.25f, 0.7f), leaf, false, new Vector3(0, i * 60f, 0));

        // 모닥불
        var fire = new GameObject("Campfire (모닥불)").transform;
        fire.SetParent(world, false);
        fire.localPosition = new Vector3(3f, 0.5f, 1.5f);
        var logMat = Mat("Log", new Color(0.4f, 0.26f, 0.15f));
        Part("Log", PrimitiveType.Cube, fire, new Vector3(0, 0.08f, 0), new Vector3(1f, 0.15f, 0.2f), logMat, false, new Vector3(0, 35, 0));
        Part("Log", PrimitiveType.Cube, fire, new Vector3(0, 0.08f, 0), new Vector3(1f, 0.15f, 0.2f), logMat, false, new Vector3(0, -35, 0));
        var flame = Part("Flame", PrimitiveType.Sphere, fire, new Vector3(0, 0.35f, 0), new Vector3(0.45f, 0.6f, 0.45f), Mat("Flame", new Color(1f, 0.48f, 0.24f)));
        var fl = new GameObject("Fire Light").AddComponent<Light>();
        fl.transform.SetParent(fire, false); fl.transform.localPosition = new Vector3(0, 0.8f, 0);
        fl.type = LightType.Point; fl.color = new Color(1f, 0.6f, 0.3f); fl.range = 6f; fl.intensity = 2f;
        fire.gameObject.AddComponent<Campfire>();

        // 상자 (위가 뚫린 상자)
        var chest = new GameObject("Chest (상자)").transform;
        chest.SetParent(world, false);
        chest.localPosition = new Vector3(3.5f, 0.5f, -2.5f);
        var wood = Mat("Wood", new Color(0.61f, 0.42f, 0.25f));
        Part("Bottom", PrimitiveType.Cube, chest, new Vector3(0, 0.05f, 0), new Vector3(1.6f, 0.1f, 1.1f), wood, true);
        Part("Wall F", PrimitiveType.Cube, chest, new Vector3(0, 0.4f, 0.5f), new Vector3(1.6f, 0.7f, 0.1f), wood, true);
        Part("Wall B", PrimitiveType.Cube, chest, new Vector3(0, 0.4f, -0.5f), new Vector3(1.6f, 0.7f, 0.1f), wood, true);
        Part("Wall L", PrimitiveType.Cube, chest, new Vector3(-0.75f, 0.4f, 0), new Vector3(0.1f, 0.7f, 1.1f), wood, true);
        Part("Wall R", PrimitiveType.Cube, chest, new Vector3(0.75f, 0.4f, 0), new Vector3(0.1f, 0.7f, 1.1f), wood, true);

        var spawn = new GameObject("Spawn Point (리스폰)");
        spawn.transform.position = new Vector3(0, 0.6f, 5f);

        // ---------- 매니저 ----------
        var mgr = new GameObject("Managers");
        var gm = mgr.AddComponent<GameManager>();
        gm.balance = balance; gm.database = db;
        mgr.AddComponent<Spawner>();
        mgr.AddComponent<WeatherSystem>().sun = sun;

        var shipRoot = new GameObject("MerchantShip (상인 배)");
        var ms = shipRoot.AddComponent<MerchantShip>();
        var shipVis = new GameObject("Ship Visual (임시 - 교체용)").transform;
        shipVis.SetParent(shipRoot.transform, false);
        shipVis.position = ms.dockPosition;
        Part("Hull", PrimitiveType.Cube, shipVis, new Vector3(0, 0.3f, 0), new Vector3(3f, 1.2f, 7f), Mat("ShipHull", new Color(0.55f, 0.37f, 0.24f)), true);
        Part("Mast", PrimitiveType.Cylinder, shipVis, new Vector3(0, 2.6f, 0), new Vector3(0.2f, 2.2f, 0.2f), Mat("ShipMast", new Color(0.36f, 0.23f, 0.12f)));
        Part("Sail", PrimitiveType.Cube, shipVis, new Vector3(0, 3.2f, 0.2f), new Vector3(2.6f, 2f, 0.08f), Mat("Sail", Cream));
        ms.shipVisual = shipVis;

        // ---------- 펠리컨 ----------
        var pel = new GameObject("Pelican (플레이어)");
        pel.transform.position = spawn.transform.position;
        var cc = pel.AddComponent<CharacterController>();
        cc.center = new Vector3(0, 0.55f, 0); cc.radius = 0.4f; cc.height = 1.1f; cc.stepOffset = 0.55f;
        var vis = new GameObject("Visual (임시 - 교체용)").transform;
        vis.SetParent(pel.transform, false);
        var white = Mat("PelicanWhite", Color.white);
        var orange = Mat("PelicanBeak", new Color(1f, 0.65f, 0.17f));
        var eye = Mat("PelicanEye", Navy);
        Part("Body", PrimitiveType.Sphere, vis, new Vector3(0, 0.5f, 0), new Vector3(0.8f, 0.7f, 1f), white);
        Part("Neck", PrimitiveType.Cylinder, vis, new Vector3(0, 1f, 0.3f), new Vector3(0.18f, 0.3f, 0.18f), white);
        Part("Head", PrimitiveType.Sphere, vis, new Vector3(0, 1.35f, 0.35f), Vector3.one * 0.35f, white);
        Part("Beak", PrimitiveType.Cube, vis, new Vector3(0, 1.3f, 0.75f), new Vector3(0.12f, 0.07f, 0.6f), orange);
        Part("Pouch", PrimitiveType.Sphere, vis, new Vector3(0, 1.2f, 0.72f), new Vector3(0.14f, 0.14f, 0.45f), Mat("PelicanPouch", new Color(1f, 0.78f, 0.42f)));
        Part("Eye L", PrimitiveType.Sphere, vis, new Vector3(-0.12f, 1.42f, 0.46f), Vector3.one * 0.06f, eye);
        Part("Eye R", PrimitiveType.Sphere, vis, new Vector3(0.12f, 1.42f, 0.46f), Vector3.one * 0.06f, eye);
        var beak = new GameObject("BeakPoint (무는 위치)").transform;
        beak.SetParent(pel.transform, false);
        beak.localPosition = new Vector3(0, 1.25f, 1.15f);

        var stats = pel.AddComponent<PelicanStats>();
        var ctrl = pel.AddComponent<PelicanController>();
        pel.AddComponent<PelicanInventory>();
        var inter = pel.AddComponent<PelicanInteractor>();
        stats.spawnPoint = spawn.transform;
        ctrl.cam = cam.transform;
        inter.beak = beak; inter.cam = cam;
        cam.gameObject.AddComponent<ThirdPersonCamera>().target = pel.transform;

        // ---------- UI ----------
        var canvas = NewCanvas("UI");
        NewEventSystem();
        BuildHUD(canvas.transform);
        var col = BuildCollection(canvas.transform);
        var shopUI = BuildShop(canvas.transform);
        BuildPause(canvas.transform, col, shopUI);

        EditorSceneManager.SaveScene(scene, SceneDir + "/Game.unity");
    }

    // =====================================================================
    // 메인 메뉴 씬
    // =====================================================================
    [MenuItem("Pelican/4. 메인 메뉴 씬 다시 만들기", priority = 3)]
    public static void BuildMenuScene()
    {
        EnsureFolder(SceneDir);
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        var cam = Camera.main;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.49f, 0.78f, 0.94f);

        var canvas = NewCanvas("UI");
        NewEventSystem();
        var root = RT("MainMenu", canvas.transform); Stretch(root);
        var mm = root.gameObject.AddComponent<MainMenu>();

        var bg = Img("Background (교체용)", root, new Color(0.49f, 0.78f, 0.94f)); Stretch(bg.rectTransform);
        var river = Img("River (교체용)", root, new Color(0.25f, 0.65f, 0.84f));
        river.rectTransform.anchorMin = Vector2.zero; river.rectTransform.anchorMax = new Vector2(1f, 0.39f);
        river.rectTransform.offsetMin = river.rectTransform.offsetMax = Vector2.zero;

        var title = Txt("Title", root, "펠리컨 섬", 140, Color.white);
        var to = title.gameObject.AddComponent<Outline>(); to.effectColor = Navy; to.effectDistance = new Vector2(6, -6);
        Place(title.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(160, -150), new Vector2(900, 170));
        var sub = Txt("Subtitle", root, "(가제) 생물 71종을 모두 모아라!", 30, Navy);
        Place(sub.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(166, -320), new Vector2(800, 44));

        var col = RT("Buttons", root);
        Place(col, new Vector2(0, 1), new Vector2(0, 1), new Vector2(160, -400), new Vector2(440, 470));
        VLayout(col, 26, new RectOffset(0, 0, 0, 0), TextAnchor.UpperLeft);
        mm.singleButton = Btn("Single (싱글플레이)", col, "싱글플레이", new Vector2(440, 96), Color.white);
        mm.multiButton = Btn("Multi (멀티플레이)", col, "멀티플레이", new Vector2(440, 96), Color.white);
        mm.settingsButton = Btn("Settings (설정)", col, "설정", new Vector2(440, 96), Color.white);
        mm.quitButton = Btn("Quit (게임종료)", col, "게임종료", new Vector2(440, 96), Pink);

        mm.noticeText = Txt("Notice", root, "", 24, Navy);
        Place(mm.noticeText.rectTransform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(160, 90), new Vector2(900, 40));
        var ver = Txt("Version", root, "v0.1 프로토타입", 20, Navy);
        Place(ver.rectTransform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(40, 24), new Vector2(300, 30));

        var set = Img("Settings Panel (설정 - 준비 중)", root, Dim); Stretch(set.rectTransform);
        mm.settingsPanel = set.gameObject;
        var sp = Panel("Panel", set.transform, new Vector2(600, 360));
        var st = Txt("Title", sp, "설정", 48, Navy, TextAnchor.MiddleCenter);
        Place(st.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -30), new Vector2(400, 60));
        var sb = Txt("Body", sp, "감도, 볼륨, 해상도 등은 준비 중이에요", 22, Gray, TextAnchor.MiddleCenter);
        Place(sb.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 10), new Vector2(520, 40));
        mm.settingsCloseButton = Btn("Close", sp, "닫기", new Vector2(240, 80), Color.white);
        Place((RectTransform)mm.settingsCloseButton.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 30), new Vector2(240, 80));

        EditorSceneManager.SaveScene(scene, SceneDir + "/MainMenu.unity");
    }

    // =====================================================================
    // UI 빌드
    // =====================================================================
    static void BuildHUD(Transform canvas)
    {
        var root = RT("HUD", canvas); Stretch(root);
        var hud = root.gameObject.AddComponent<HUD>();

        // 왼쪽 아래: 체력·배고픔
        var st = Img("Status (체력·배고픔)", root, PanelDark).rectTransform;
        Place(st, Vector2.zero, Vector2.zero, new Vector2(40, 36), new Vector2(560, 150));
        Place(Txt("HP Label", st, "체력", 26, Color.white).rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -16), new Vector2(90, 36));
        Place(Bar("HP Bar", st, new Color(0.9f, 0.28f, 0.3f), out hud.hpFill), new Vector2(0, 1), new Vector2(0, 1), new Vector2(110, -20), new Vector2(320, 28));
        hud.hpText = Txt("HP Value", st, "100 / 100", 22, Color.white);
        Place(hud.hpText.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(442, -16), new Vector2(110, 36));
        Place(Txt("Hunger Label", st, "배고픔", 26, Color.white).rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -58), new Vector2(90, 36));
        Place(Bar("Hunger Bar", st, new Color(1f, 0.65f, 0.17f), out hud.hungerFill), new Vector2(0, 1), new Vector2(0, 1), new Vector2(110, -62), new Vector2(320, 28));
        hud.hungerText = Txt("Hunger Value", st, "100 / 100", 22, Color.white);
        Place(hud.hungerText.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(442, -58), new Vector2(110, 36));
        hud.sizeText = Txt("Size Info", st, "크기 1.00배", 20, new Color(0.81f, 0.9f, 0.95f));
        Place(hud.sizeText.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -104), new Vector2(520, 30));

        var hint = Txt("Controls (조작 안내)", root,
            "WASD  이동\nSpace  점프\n마우스  화면 회전\n좌클릭(누르고 있기)  잡기 · 흔들기\nE  상호작용\nG  토하기 (최근에 먹은 것)\nQ  들고 있는 아이템 던지기\n1~9  인벤토리\nESC  메뉴 (컬렉션 · 옵션 · 게임종료)",
            18, Color.white, TextAnchor.LowerLeft);
        Place(hint.rectTransform, Vector2.zero, Vector2.zero, new Vector2(40, 206), new Vector2(460, 230));

        // 오른쪽 위: 코인·섬·컬렉션
        var info = Img("Info (코인·섬·컬렉션)", root, PanelDark).rectTransform;
        Place(info, Vector2.one, Vector2.one, new Vector2(-40, -36), new Vector2(320, 140));
        hud.coinText = Txt("Coins", info, "0", 36, new Color(1f, 0.89f, 0.48f), TextAnchor.MiddleRight);
        Place(hud.coinText.rectTransform, Vector2.one, Vector2.one, new Vector2(-22, -12), new Vector2(280, 46));
        hud.levelText = Txt("Island Level", info, "섬 Lv.1", 22, Color.white, TextAnchor.MiddleRight);
        Place(hud.levelText.rectTransform, Vector2.one, Vector2.one, new Vector2(-22, -62), new Vector2(280, 30));
        hud.collectionText = Txt("Collection", info, "컬렉션 0 / 71", 22, Color.white, TextAnchor.MiddleRight);
        Place(hud.collectionText.rectTransform, Vector2.one, Vector2.one, new Vector2(-22, -96), new Vector2(280, 30));

        // 위 가운데: 알림
        var toast = Img("Toast (알림)", root, new Color(0.9f, 0.28f, 0.3f, 0.92f));
        Place(toast.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -40), new Vector2(900, 56));
        hud.toastRoot = toast.gameObject;
        hud.toastText = Txt("Text", toast.transform, "알림", 24, Color.white, TextAnchor.MiddleCenter);
        Stretch(hud.toastText.rectTransform);

        // 가운데: 조준점 / 잡은 생물 체력 / 상호작용 안내
        var ch = Img("Crosshair (총 들었을 때만)", root, Color.white);
        Place(ch.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10, 10));
        hud.crosshair = ch.gameObject;
        ch.gameObject.SetActive(false);
        var grab = Img("Grab HP (잡은 생물 체력 - 잡았을 때만)", root, PanelDark);
        Place(grab.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -80), new Vector2(260, 34));
        hud.grabRoot = grab.gameObject;
        Place(Bar("Bar", grab.transform, new Color(0.9f, 0.28f, 0.3f), out hud.grabFill), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(240, 16));
        var pr = Img("Prompt (상호작용 안내)", root, PanelDark);
        Place(pr.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -130), new Vector2(640, 44));
        hud.promptRoot = pr.gameObject;
        hud.promptText = Txt("Text", pr.transform, "[E] 먹기", 22, Color.white, TextAnchor.MiddleCenter);
        Stretch(hud.promptText.rectTransform);

        // 아래 가운데: 인벤토리
        var inv = RT("Inventory (인벤토리)", root);
        Place(inv, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 36), new Vector2(0, 104));
        var hl = inv.gameObject.AddComponent<HorizontalLayoutGroup>();
        hl.spacing = 12; hl.childAlignment = TextAnchor.MiddleCenter;
        hl.childControlWidth = hl.childControlHeight = false;
        hl.childForceExpandWidth = hl.childForceExpandHeight = false;
        inv.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        hud.slotRoots = new GameObject[PelicanInventory.Max];
        hud.slotItemTexts = new Text[PelicanInventory.Max];
        for (int i = 0; i < PelicanInventory.Max; i++)
        {
            var s = Img("Slot " + (i + 1) + (i >= 5 ? " (성장 시 표시)" : ""), inv, new Color(Cream.r, Cream.g, Cream.b, 0.9f));
            s.rectTransform.sizeDelta = new Vector2(96, 96);
            var ol = s.gameObject.AddComponent<Outline>(); ol.effectColor = Navy; ol.effectDistance = new Vector2(3, -3);
            Place(Txt("Key", s.transform, (i + 1).ToString(), 20, Navy, TextAnchor.UpperLeft).rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(8, -4), new Vector2(30, 26));
            var it = Txt("Item", s.transform, "", 15, Navy, TextAnchor.MiddleCenter);
            it.horizontalOverflow = HorizontalWrapMode.Wrap;
            Place(it.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 8), new Vector2(88, 50));
            hud.slotRoots[i] = s.gameObject;
            hud.slotItemTexts[i] = it;
            if (i >= 5) s.gameObject.SetActive(false);
        }
    }

    static CollectionUI BuildCollection(Transform canvas)
    {
        var root = Img("Collection (컬렉션 창)", canvas, Dim); Stretch(root.rectTransform);
        var ui = root.gameObject.AddComponent<CollectionUI>();
        ui.root = root.gameObject;
        var win = Panel("Panel", root.transform, new Vector2(1400, 900));

        Place(Txt("Title", win, "컬렉션", 52, Navy).rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(50, -28), new Vector2(240, 66));
        ui.progressText = Txt("Progress", win, "0 / 71 발견", 26, Gray);
        Place(ui.progressText.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(240, -44), new Vector2(400, 40));
        ui.closeButton = Btn("Close", win, "X", new Vector2(56, 56), Pink);
        Place((RectTransform)ui.closeButton.transform, Vector2.one, Vector2.one, new Vector2(-40, -36), new Vector2(56, 56));
        var leg = Txt("Legend", win, "테두리 빛: 보라 · 황금 · 네온 하늘색 = 가장 크게 잡은 개체의 크기 등급", 16, Gray, TextAnchor.MiddleRight);
        Place(leg.rectTransform, Vector2.one, Vector2.one, new Vector2(-40, -110), new Vector2(800, 30));

        var sv = RT("Scroll View", win);
        Place(sv, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 30), new Vector2(1320, 720));
        var sr = sv.gameObject.AddComponent<ScrollRect>();
        sr.horizontal = false; sr.scrollSensitivity = 40f; sr.movementType = ScrollRect.MovementType.Clamped;
        var vp = Img("Viewport", sv, new Color(1, 1, 1, 0.01f));
        Stretch(vp.rectTransform); vp.rectTransform.offsetMax = new Vector2(-24, 0);
        vp.gameObject.AddComponent<RectMask2D>();
        var content = RT("Content", vp.transform);
        content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1); content.pivot = new Vector2(0.5f, 1);
        content.offsetMin = content.offsetMax = Vector2.zero;
        var vl = content.gameObject.AddComponent<VerticalLayoutGroup>();
        vl.spacing = 14; vl.padding = new RectOffset(10, 10, 10, 30);
        vl.childControlWidth = true; vl.childControlHeight = true; vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        sr.viewport = vp.rectTransform; sr.content = content;

        var sbBg = Img("Scrollbar", sv, new Color(Navy.r, Navy.g, Navy.b, 0.12f));
        var sbr = sbBg.rectTransform;
        sbr.anchorMin = new Vector2(1, 0); sbr.anchorMax = new Vector2(1, 1); sbr.pivot = new Vector2(1, 0.5f);
        sbr.sizeDelta = new Vector2(12, 0); sbr.anchoredPosition = Vector2.zero;
        var area = RT("Sliding Area", sbBg.transform); Stretch(area);
        var handle = Img("Handle", area, new Color(Navy.r, Navy.g, Navy.b, 0.55f)); Stretch(handle.rectTransform);
        var sb = sbBg.gameObject.AddComponent<Scrollbar>();
        sb.direction = Scrollbar.Direction.BottomToTop; sb.handleRect = handle.rectTransform; sb.targetGraphic = handle;
        sr.verticalScrollbar = sb; sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
        ui.scroll = sr; ui.content = content;

        // 템플릿
        var tpl = RT("Templates (복제용 원본 - 모양 수정 가능)", win);
        tpl.gameObject.SetActive(false);
        var sec = Txt("Section Header", tpl, "일반   0 / 18", 30, Navy);
        sec.gameObject.AddComponent<LayoutElement>().preferredHeight = 44;
        ui.sectionTemplate = sec;
        var grid = RT("Grid", tpl);
        var gl = grid.gameObject.AddComponent<GridLayoutGroup>();
        gl.cellSize = new Vector2(150, 180); gl.spacing = new Vector2(16, 16);
        gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount; gl.constraintCount = 7;
        ui.gridTemplate = grid;
        var card = Img("Card", tpl, Color.white);
        var co = card.gameObject.AddComponent<Outline>(); co.effectColor = Navy; co.effectDistance = new Vector2(3, -3);
        var icon = Img("Icon", card.transform, Color.gray);
        Place(icon.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -12), new Vector2(120, 80));
        icon.preserveAspect = true;
        Place(Txt("Name", card.transform, "이름", 18, Navy, TextAnchor.MiddleCenter).rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 46), new Vector2(140, 28));
        Place(Txt("Size", card.transform, "최대 ×1.00", 14, Gray, TextAnchor.MiddleCenter).rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 16), new Vector2(140, 24));
        ui.cardTemplate = card.gameObject;
        return ui;
    }

    static ShopUI BuildShop(Transform canvas)
    {
        var root = Img("Shop (상인 배 상점 창)", canvas, Dim); Stretch(root.rectTransform);
        var ui = root.gameObject.AddComponent<ShopUI>();
        ui.root = root.gameObject;
        var win = Panel("Panel", root.transform, new Vector2(940, 1000));

        Place(Txt("Title", win, "상인 배", 52, Navy).rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(50, -28), new Vector2(240, 66));
        Place(Txt("Subtitle", win, "오늘의 물건", 22, Gray).rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(240, -50), new Vector2(300, 34));
        ui.closeButton = Btn("Close", win, "X", new Vector2(56, 56), Pink);
        Place((RectTransform)ui.closeButton.transform, Vector2.one, Vector2.one, new Vector2(-40, -36), new Vector2(56, 56));
        var coin = Img("Coins", win, Navy);
        Place(coin.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(50, -112), new Vector2(300, 48));
        ui.coinText = Txt("Text", coin.transform, "내 코인  0", 24, new Color(1f, 0.89f, 0.48f), TextAnchor.MiddleCenter);
        Stretch(ui.coinText.rectTransform);

        var grid = RT("Grid (9칸)", win);
        Place(grid, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -190), new Vector2(800, 720));
        var gl = grid.gameObject.AddComponent<GridLayoutGroup>();
        gl.cellSize = new Vector2(240, 220); gl.spacing = new Vector2(40, 30);
        gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount; gl.constraintCount = 3;
        ui.grid = grid;
        var hint = Txt("Hint", win, "아이템을 클릭하면 구매  ·  가진 코인보다 비싼 가격은 빨간 글씨", 18, Gray, TextAnchor.MiddleCenter);
        Place(hint.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 30), new Vector2(900, 30));

        var tpl = RT("Templates (복제용 원본 - 모양 수정 가능)", win);
        tpl.gameObject.SetActive(false);
        var slot = Img("Slot", tpl, Color.white);
        var so = slot.gameObject.AddComponent<Outline>(); so.effectColor = Navy; so.effectDistance = new Vector2(4, -4);
        slot.gameObject.AddComponent<Button>().targetGraphic = slot;
        var ic = Img("Icon", slot.transform, new Color(0.79f, 0.66f, 0.36f));
        Place(ic.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -34), new Vector2(110, 80));
        ic.preserveAspect = true;
        Place(Txt("Name", slot.transform, "아이템", 22, Navy, TextAnchor.MiddleCenter).rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 50), new Vector2(220, 34));
        Place(Txt("Limit", slot.transform, "구매 가능 1 / 1", 15, Gray, TextAnchor.MiddleCenter).rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 18), new Vector2(220, 26));
        var badge = Img("Price Badge (오른쪽 위)", slot.transform, new Color(1f, 0.79f, 0.24f));
        Place(badge.rectTransform, Vector2.one, Vector2.one, new Vector2(10, 14), new Vector2(120, 36));
        var bo = badge.gameObject.AddComponent<Outline>(); bo.effectColor = Navy; bo.effectDistance = new Vector2(2, -2);
        Stretch(Txt("Price", badge.transform, "0", 20, Navy, TextAnchor.MiddleCenter).rectTransform);
        ui.slotTemplate = slot.gameObject;
        return ui;
    }

    static void BuildPause(Transform canvas, CollectionUI col, ShopUI shop)
    {
        var holder = RT("PauseMenu (ESC)", canvas); Stretch(holder);
        var pm = holder.gameObject.AddComponent<PauseMenu>();
        pm.collection = col; pm.shop = shop;

        var root = Img("Menu", holder, Dim); Stretch(root.rectTransform);
        pm.root = root.gameObject;
        var panel = Panel("Panel", root.transform, new Vector2(560, 600));
        VLayout(panel, 26, new RectOffset(60, 60, 48, 48), TextAnchor.UpperCenter);
        Txt("Title", panel, "메뉴", 56, Navy, TextAnchor.MiddleCenter).rectTransform.sizeDelta = new Vector2(440, 70);
        pm.collectionButton = Btn("Collection (컬렉션)", panel, "컬렉션", new Vector2(440, 96), Color.white);
        pm.optionsButton = Btn("Options (옵션)", panel, "옵션", new Vector2(440, 96), Color.white);
        pm.quitButton = Btn("Quit (게임종료 → 메인화면)", panel, "게임종료", new Vector2(440, 96), Pink);
        Txt("Hint", panel, "ESC를 다시 누르면 닫혀요\n싱글: 일시정지 · 멀티: 게임 계속 진행", 18, Gray, TextAnchor.MiddleCenter).rectTransform.sizeDelta = new Vector2(440, 60);

        var opt = Img("Options (옵션 - 준비 중)", holder, Dim); Stretch(opt.rectTransform);
        pm.optionsRoot = opt.gameObject;
        var op = Panel("Panel", opt.transform, new Vector2(600, 360));
        Place(Txt("Title", op, "옵션", 48, Navy, TextAnchor.MiddleCenter).rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -30), new Vector2(400, 60));
        Place(Txt("Body", op, "감도, 볼륨, 해상도 등은 준비 중이에요", 22, Gray, TextAnchor.MiddleCenter).rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 10), new Vector2(520, 40));
        pm.optionsCloseButton = Btn("Close", op, "닫기", new Vector2(240, 80), Color.white);
        Place((RectTransform)pm.optionsCloseButton.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 30), new Vector2(240, 80));
    }

    // =====================================================================
    // 헬퍼
    // =====================================================================
    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        string name = System.IO.Path.GetFileName(path);
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, name);
    }

    static T LoadOrCreate<T>(string path) where T : ScriptableObject
    {
        var a = AssetDatabase.LoadAssetAtPath<T>(path);
        if (a != null) return a;
        a = ScriptableObject.CreateInstance<T>();
        AssetDatabase.CreateAsset(a, path);
        return a;
    }

    static Material Mat(string name, Color c, bool transparent = false)
    {
        EnsureFolder(MatDir);
        string path = MatDir + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) sh = Shader.Find("Standard");
            m = new Material(sh);
            m.color = c;
            if (transparent)
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)RenderQueue.Transparent;
            }
            AssetDatabase.CreateAsset(m, path);
        }
        return m;
    }

    static GameObject Part(string name, PrimitiveType t, Transform parent, Vector3 pos, Vector3 scale, Material m, bool keepCollider = false, Vector3 euler = default(Vector3))
    {
        var g = GameObject.CreatePrimitive(t);
        g.name = name;
        if (!keepCollider) Object.DestroyImmediate(g.GetComponent<Collider>());
        if (parent != null) g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localEulerAngles = euler;
        g.transform.localScale = scale;
        g.GetComponent<Renderer>().sharedMaterial = m;
        return g;
    }

    static Canvas NewCanvas(string name)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var c = go.GetComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        var s = go.GetComponent<CanvasScaler>();
        s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        s.referenceResolution = new Vector2(1920, 1080);
        s.matchWidthOrHeight = 0.5f;
        return c;
    }

    static void NewEventSystem()
    {
        new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
    }

    static RectTransform RT(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    static RectTransform Place(RectTransform r, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        r.anchorMin = r.anchorMax = anchor;
        r.pivot = pivot;
        r.anchoredPosition = pos;
        r.sizeDelta = size;
        return r;
    }

    static void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
    }

    static Image Img(string name, Transform parent, Color c)
    {
        var img = RT(name, parent).gameObject.AddComponent<Image>();
        img.color = c;
        return img;
    }

    static RectTransform Panel(string name, Transform parent, Vector2 size)
    {
        var p = Img(name, parent, Cream);
        Place(p.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
        var o = p.gameObject.AddComponent<Outline>(); o.effectColor = Navy; o.effectDistance = new Vector2(6, -6);
        return p.rectTransform;
    }

    static Text Txt(string name, Transform parent, string text, int size, Color c, TextAnchor a = TextAnchor.MiddleLeft)
    {
        var t = RT(name, parent).gameObject.AddComponent<Text>();
        t.font = font; t.text = text; t.fontSize = size; t.color = c; t.alignment = a;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    static Button Btn(string name, Transform parent, string label, Vector2 size, Color bg)
    {
        var img = Img(name, parent, bg);
        img.rectTransform.sizeDelta = size;
        var o = img.gameObject.AddComponent<Outline>(); o.effectColor = Navy; o.effectDistance = new Vector2(4, -4);
        var b = img.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        Stretch(Txt("Label", img.transform, label, size.y >= 80 ? 36 : 28, Navy, TextAnchor.MiddleCenter).rectTransform);
        return b;
    }

    static RectTransform Bar(string name, Transform parent, Color fill, out RectTransform fillRect)
    {
        var bg = Img(name, parent, new Color(0, 0, 0, 0.45f));
        var f = Img("Fill", bg.transform, fill);
        fillRect = f.rectTransform;
        fillRect.anchorMin = Vector2.zero; fillRect.anchorMax = new Vector2(0.75f, 1f);
        fillRect.offsetMin = fillRect.offsetMax = Vector2.zero;
        return bg.rectTransform;
    }

    static void VLayout(RectTransform r, float spacing, RectOffset pad, TextAnchor align)
    {
        var vl = r.gameObject.AddComponent<VerticalLayoutGroup>();
        vl.spacing = spacing; vl.padding = pad; vl.childAlignment = align;
        vl.childControlWidth = vl.childControlHeight = false;
        vl.childForceExpandWidth = vl.childForceExpandHeight = false;
    }
}
