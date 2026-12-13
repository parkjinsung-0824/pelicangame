using System.Collections.Generic;
using Pelican;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// [Pelican] 메뉴 → "5. 맵 배치 (배경 에셋)"
/// Art/Environment 의 로우폴리 에셋으로 Game 씬의 섬·소품·풀·물·조명을 배치합니다.
/// 다시 실행하면 "Map (배경)" 오브젝트만 지우고 새로 배치합니다. (플레이어·UI·매니저 설정값은 그대로)
public static class PelicanMapBuilder
{
    const string Env = "Assets/Pelican/Art/Environment/";
    const string MatDir = "Assets/Pelican/Materials/Env/";
    const int Seed = 20261105;

    static Collider islandCol;

    [MenuItem("Pelican/5. 맵 배치 (배경 에셋)", priority = 4)]
    public static void Build()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[Pelican] Play 중에는 맵을 배치할 수 없어요."); return; }
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.name != "Game") scene = EditorSceneManager.OpenScene("Assets/Pelican/Scenes/Game.unity");
        Random.InitState(Seed);
        EnsureFolder("Assets/Pelican/Materials"); EnsureFolder("Assets/Pelican/Materials/Env");

        // ---------- 머티리얼 ----------
        var mIsland = LitMat("Island", "Island_Main");
        var mIslet = LitMat("Islet", "Islet_Rocky");
        var mPond = LitMat("PondRim", "PondRim");
        var mRocks = LitMat("Rocks", "Rocks_Mossy");
        var mCrate = LitMat("Crate", "Crate");
        var mCamp = LitMat("Campfire", "Campfire");
        var mPalm = FoliageMat("Palm", "PalmTree", 0.25f, 0.7f, 7f);
        var mGrassA = FoliageMat("GrassA", "Grass_A", 0.18f, 1.6f, 0.9f);
        var mGrassB = FoliageMat("GrassB", "Grass_B", 0.18f, 1.6f, 0.9f);
        var mGrassC = FoliageMat("GrassC", "Grass_C", 0.18f, 1.6f, 0.9f);
        var mWater = WaterMat("Water", new Color(0.42f, 0.85f, 0.82f, 0.45f), new Color(0.12f, 0.42f, 0.60f, 0.92f), 5f, 0.12f);
        var mPondWater = WaterMat("PondWater", new Color(0.40f, 0.78f, 0.80f, 0.6f), new Color(0.18f, 0.48f, 0.62f, 0.9f), 1f, 0.03f);
        var mSeabed = ColorMat("Seabed", new Color(0.72f, 0.64f, 0.47f));
        var mFlameOut = UnlitMat("FlameOuter", new Color(1f, 0.45f, 0.12f));
        var mFlameIn = UnlitMat("FlameInner", new Color(1f, 0.85f, 0.35f));
        var mBlade = ParticleMat("GrassBladeParticle", "GrassBlade_A");

        // ---------- 기존 배치 정리 ----------
        var old = GameObject.Find("Map (배경)");
        if (old != null) Object.DestroyImmediate(old);
        var oldWorld = GameObject.Find("World (임시 에셋 - 교체용)");
        if (oldWorld != null) oldWorld.SetActive(false);
        var map = new GameObject("Map (배경)").transform;

        // ---------- 섬 ----------
        var island = Place("Island_Main", map, Vector3.zero, 0f, 1f, mIsland);
        island.name = "Island (섬, 지름 96m)";
        var mc = island.AddComponent<MeshCollider>();
        mc.sharedMesh = island.GetComponentInChildren<MeshFilter>().sharedMesh;
        if (island.GetComponent<MeshFilter>() == null)
        {
            // FBX 루트 아래에 메쉬가 있는 경우: 메쉬 오브젝트에 콜라이더
            Object.DestroyImmediate(mc);
            var mf = island.GetComponentInChildren<MeshFilter>();
            mc = mf.gameObject.AddComponent<MeshCollider>();
            mc.sharedMesh = mf.sharedMesh;
        }
        islandCol = mc;
        Physics.SyncTransforms();
        float top = Ground(Vector3.zero);

        // ---------- 물 / 바닥 ----------
        var water = new GameObject("Water (바다, y=0)");
        water.transform.SetParent(map, false);
        water.AddComponent<MeshFilter>().sharedMesh = WaterGrid();
        water.AddComponent<MeshRenderer>().sharedMaterial = mWater;
        var seabed = GameObject.CreatePrimitive(PrimitiveType.Plane);
        seabed.name = "Seabed (바다 바닥)";
        seabed.transform.SetParent(map, false);
        seabed.transform.localPosition = new Vector3(0, -6.6f, 0);
        seabed.transform.localScale = new Vector3(70, 1, 70);
        seabed.GetComponent<Renderer>().sharedMaterial = mSeabed;
        Object.DestroyImmediate(seabed.GetComponent<Collider>());

        // ---------- 중앙 생활 공간 (연못·야자나무·모닥불·상자) ----------
        Vector3 pondPos = OnGround(new Vector3(-7f, 0, 3f));
        var pond = Place("PondRim", map, pondPos, 15f, 1f, mPond);
        pond.name = "Pond (연못)";
        AddMeshCollider(pond, false);
        var pw = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        pw.name = "Pond Water";
        Object.DestroyImmediate(pw.GetComponent<Collider>());
        pw.transform.SetParent(pond.transform, false);
        pw.transform.localPosition = new Vector3(0, 0.35f, 0);
        pw.transform.localScale = new Vector3(7.4f, 0.02f, 7.4f);
        pw.GetComponent<Renderer>().sharedMaterial = mPondWater;
        var trig = new GameObject("Trigger (넣는 곳)");
        trig.transform.SetParent(pond.transform, false);
        var bc = trig.AddComponent<BoxCollider>();
        bc.isTrigger = true; bc.center = new Vector3(0, 0.9f, 0); bc.size = new Vector3(6.2f, 1.8f, 6.2f);
        trig.AddComponent<Pond>().exitRadius = 5.6f;

        var oasis = Place("PalmTree", map, OnGround(pondPos + new Vector3(-4.5f, 0, -4.5f)), 40f, 1.2f, mPalm);
        oasis.name = "Palm (오아시스 야자나무)";
        PalmCollider(oasis);

        Vector3 firePos = OnGround(new Vector3(4.5f, 0, 4f));
        var fire = Place("Campfire", map, firePos, 0f, 1f, mCamp);
        fire.name = "Campfire (모닥불)";
        var fireCol = fire.AddComponent<CapsuleCollider>(); fireCol.radius = 0.7f; fireCol.height = 0.6f; fireCol.center = new Vector3(0, 0.3f, 0);
        fire.AddComponent<Campfire>().radius = 2.5f;
        var flame = new GameObject("Flame (불꽃)").transform;
        flame.SetParent(fire.transform, false); flame.localPosition = new Vector3(0, 0.25f, 0);
        AddCone(flame, "Outer", 0.42f, 1.1f, mFlameOut, 0f);
        AddCone(flame, "Inner", 0.24f, 0.75f, mFlameIn, 0.02f);
        var fl = new GameObject("Fire Light").AddComponent<Light>();
        fl.transform.SetParent(fire.transform, false); fl.transform.localPosition = new Vector3(0, 1.2f, 0);
        fl.type = LightType.Point; fl.color = new Color(1f, 0.6f, 0.3f); fl.range = 9f; fl.intensity = 2.5f; fl.shadows = LightShadows.None;
        var fk = fire.AddComponent<CampfireFlicker>(); fk.fireLight = fl; fk.flame = flame;

        var crate = Place("Crate", map, OnGround(new Vector3(6.5f, 0, -3.5f)), 25f, 1f, mCrate);
        crate.name = "Crate (상자)";
        CrateColliders(crate);

        var spawn = GameObject.Find("Spawn Point (리스폰)");
        if (spawn == null) spawn = new GameObject("Spawn Point (리스폰)");
        spawn.transform.position = OnGround(new Vector3(0f, 0, 9f)) + Vector3.up * 0.6f;

        // ---------- 섬 위 야자나무 / 바위 ----------
        var palms = new GameObject("Palms").transform; palms.SetParent(map, false);
        float[] palmAngles = { 20, 75, 130, 200, 250, 300, 340 };
        foreach (var a in palmAngles)
        {
            float r = Random.Range(17f, 26f);
            var p = OnGround(Dir(a + Random.Range(-10f, 10f)) * r);
            if (p.y < 0.4f) continue;
            PalmCollider(Place("PalmTree", palms, p, Random.Range(0f, 360f), Random.Range(0.8f, 1.15f), mPalm));
        }
        var rocks = new GameObject("Rocks").transform; rocks.SetParent(map, false);
        for (int i = 0; i < 9; i++)
        {
            float a = i * 40f + Random.Range(-12f, 12f);
            var p = OnGround(Dir(a) * Random.Range(24f, 31f));
            var rk = Place("Rocks_Mossy", rocks, p + Vector3.down * 0.3f, Random.Range(0f, 360f), Random.Range(0.7f, 1.6f), mRocks);
            AddMeshCollider(rk, true);
        }
        // 물속 바위 (투명한 물 아래로 보임)
        for (int i = 0; i < 12; i++)
        {
            float a = i * 30f + Random.Range(-10f, 10f);
            var p = OnGround(Dir(a) * Random.Range(36f, 46f));
            if (p.y > -0.8f) p.y -= 0.5f;
            Place("Rocks_Mossy", rocks, p + Vector3.down * 0.4f, Random.Range(0f, 360f), Random.Range(1.2f, 2.6f), mRocks);
        }

        // ---------- 풀 ----------
        var grass = new GameObject("Grass (바람에 흔들림)").transform; grass.SetParent(map, false);
        var avoid = new List<KeyValuePair<Vector3, float>>
        {
            new KeyValuePair<Vector3, float>(pondPos, 6.5f),
            new KeyValuePair<Vector3, float>(firePos, 2.8f),
            new KeyValuePair<Vector3, float>(crate.transform.position, 2.2f),
            new KeyValuePair<Vector3, float>(spawn.transform.position, 2.5f),
        };
        string[] grassNames = { "Grass_A", "Grass_B", "Grass_C" };
        Material[] grassMats = { mGrassA, mGrassB, mGrassC };
        int placed = 0;
        for (int tries = 0; tries < 6000 && placed < 520; tries++)
        {
            var c = Random.insideUnitCircle * 33f;
            var probe = new Vector3(c.x, 0, c.y);
            // 군락 느낌: 노이즈가 높은 곳에만
            if (Mathf.PerlinNoise(c.x * 0.08f + 3.1f, c.y * 0.08f + 7.7f) < 0.42f) continue;
            RaycastHit hit;
            if (!islandCol.Raycast(new Ray(new Vector3(c.x, 100f, c.y), Vector3.down), out hit, 200f)) continue;
            if (hit.point.y < 0.35f || hit.normal.y < 0.85f) continue;
            bool blocked = false;
            foreach (var kv in avoid) if ((new Vector2(hit.point.x - kv.Key.x, hit.point.z - kv.Key.z)).magnitude < kv.Value) { blocked = true; break; }
            if (blocked) continue;
            int v = Random.Range(0, 3);
            var g = Place(grassNames[v], grass, hit.point - Vector3.up * 0.03f, Random.Range(0f, 360f), Random.Range(0.6f, 1.35f), grassMats[v]);
            g.transform.rotation = Quaternion.FromToRotation(Vector3.up, hit.normal) * g.transform.rotation;
            placed++;
        }

        // ---------- 먼 바다의 바위섬 (배경) ----------
        var far = new GameObject("Distant Islets (배경)").transform; far.SetParent(map, false);
        float[] islets = { 30, 105, 170, 235, 300 };
        foreach (var a in islets)
        {
            var p = Dir(a + Random.Range(-15f, 15f)) * Random.Range(170f, 270f);
            p.y = Random.Range(-8f, -3f);
            Place("Islet_Rocky", far, p, Random.Range(0f, 360f), Random.Range(0.8f, 2.0f), mIslet);
        }

        // ---------- 흩날리는 풀잎 (카메라 주변 파티클) ----------
        var cam = Camera.main;
        if (cam != null)
        {
            var oldPs = cam.transform.Find("Blowing Grass (흩날리는 풀잎)");
            if (oldPs != null) Object.DestroyImmediate(oldPs.gameObject);
            BuildBlowingGrass(cam.transform, mBlade);
            cam.farClipPlane = 1200f;
        }

        // ---------- 게임 설정 연결 ----------
        var sp = Object.FindFirstObjectByType<Spawner>();
        if (sp != null)
        {
            sp.islandCollider = islandCol;
            sp.islandRadius = 46f; sp.islandTopY = top; sp.boundaryRadius = 115f;
            sp.waterCount = 45; sp.landCount = 6;
            EditorUtility.SetDirty(sp);
        }
        var stats = Object.FindFirstObjectByType<PelicanStats>();
        if (stats != null)
        {
            stats.spawnPoint = spawn.transform;
            stats.transform.position = spawn.transform.position;
            EditorUtility.SetDirty(stats);
        }
        var ship = Object.FindFirstObjectByType<MerchantShip>();
        if (ship != null) PlaceDock(ship);

        // ---------- 조명·안개 ----------
        var sun = Object.FindFirstObjectByType<Light>();
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type == LightType.Directional) sun = l;
        if (sun != null)
        {
            sun.transform.rotation = Quaternion.Euler(42f, -38f, 0f);
            sun.color = new Color(1f, 0.95f, 0.86f);
            sun.intensity = 1.25f;
            sun.shadows = LightShadows.Soft;
            EditorUtility.SetDirty(sun);
        }
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.74f, 0.86f, 0.92f);
        RenderSettings.fogStartDistance = 70f;
        RenderSettings.fogEndDistance = 330f;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.72f, 0.83f, 0.92f);
        RenderSettings.ambientEquatorColor = new Color(0.62f, 0.70f, 0.66f);
        RenderSettings.ambientGroundColor = new Color(0.42f, 0.40f, 0.33f);
        var rp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
        if (rp != null)
        {
            var t = rp.GetType();
            var dp = t.GetProperty("supportsCameraDepthTexture"); if (dp != null && dp.CanWrite) dp.SetValue(rp, true);
            var sd = t.GetProperty("shadowDistance"); if (sd != null && sd.CanWrite) sd.SetValue(rp, 120f);
            EditorUtility.SetDirty(rp);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[Pelican] 맵 배치 완료: 섬 꼭대기 높이 " + top.ToString("0.00") + "m, 풀 " + placed + "개");
    }

    // =====================================================================
    static Vector3 Dir(float deg) { float r = deg * Mathf.Deg2Rad; return new Vector3(Mathf.Cos(r), 0f, Mathf.Sin(r)); }

    static float Ground(Vector3 p)
    {
        RaycastHit hit;
        if (islandCol != null && islandCol.Raycast(new Ray(new Vector3(p.x, 100f, p.z), Vector3.down), out hit, 200f)) return hit.point.y;
        return -6.5f;
    }

    static Vector3 OnGround(Vector3 p) { return new Vector3(p.x, Ground(p), p.z); }

    static GameObject Place(string asset, Transform parent, Vector3 pos, float yaw, float scale, Material mat)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Env + asset + ".fbx");
        // Y-up 감싸는 오브젝트 (콜라이더·자식은 여기에 붙임) 안에 FBX 를 원래 축 그대로 넣음
        var root = new GameObject(asset);
        root.transform.SetParent(parent, false);
        root.transform.position = pos;
        root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        root.transform.localScale = Vector3.one * scale;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = prefab.transform.rotation;
        go.transform.localScale = prefab.transform.localScale;
        foreach (var r in go.GetComponentsInChildren<Renderer>()) { r.sharedMaterial = mat; }
        return root;
    }

    static void AddMeshCollider(GameObject go, bool convex)
    {
        var mf = go.GetComponentInChildren<MeshFilter>();
        var c = mf.gameObject.AddComponent<MeshCollider>();
        c.sharedMesh = mf.sharedMesh; c.convex = convex;
    }

    static void PalmCollider(GameObject palm)
    {
        var c = palm.AddComponent<CapsuleCollider>();
        c.radius = 0.35f; c.height = 6f; c.center = new Vector3(0, 3f, 0);
    }

    static void CrateColliders(GameObject crate)
    {
        float w = 1.24f, d = 1.6f, h = 0.83f, t = 0.08f;
        void Box(Vector3 c, Vector3 s) { var b = crate.AddComponent<BoxCollider>(); b.center = c; b.size = s; }
        Box(new Vector3(0, t / 2, 0), new Vector3(w, t, d));
        Box(new Vector3(0, h / 2, d / 2 - t / 2), new Vector3(w, h, t));
        Box(new Vector3(0, h / 2, -d / 2 + t / 2), new Vector3(w, h, t));
        Box(new Vector3(w / 2 - t / 2, h / 2, 0), new Vector3(t, h, d));
        Box(new Vector3(-w / 2 + t / 2, h / 2, 0), new Vector3(t, h, d));
    }

    static void PlaceDock(MerchantShip ship)
    {
        // 섬에서 가장 가까운 깊은 바다 쪽에 정박
        float bestR = float.MaxValue, bestA = 270f;
        for (float a = 0; a < 360; a += 10)
        {
            for (float r = 25; r < 70; r += 1)
            {
                if (Ground(Dir(a) * r) < -3.2f) { if (r < bestR) { bestR = r; bestA = a; } break; }
            }
        }
        var dir = Dir(bestA);
        ship.dockPosition = dir * (bestR + 5f);
        ship.awayPosition = dir * 170f;
        ship.interactRange = 9f;
        if (ship.shipVisual != null)
        {
            ship.shipVisual.position = ship.dockPosition;
            ship.shipVisual.rotation = Quaternion.LookRotation(Vector3.Cross(Vector3.up, dir)); // 배 옆면이 섬을 향함
        }
        EditorUtility.SetDirty(ship);
    }

    static void AddCone(Transform parent, string name, float radius, float height, Material m, float yOff)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(0, yOff, 0);
        go.AddComponent<MeshFilter>().sharedMesh = Cone(radius, height);
        go.AddComponent<MeshRenderer>().sharedMaterial = m;
    }

    static Mesh Cone(float r, float h)
    {
        string path = Env + "Cone_" + r.ToString("0.00") + "_" + h.ToString("0.00") + ".asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null) return existing;
        int n = 6;
        var v = new List<Vector3>(); var tri = new List<int>();
        for (int i = 0; i < n; i++)
        {
            float a0 = i * Mathf.PI * 2 / n, a1 = (i + 1) * Mathf.PI * 2 / n;
            var p0 = new Vector3(Mathf.Cos(a0) * r, 0, Mathf.Sin(a0) * r);
            var p1 = new Vector3(Mathf.Cos(a1) * r, 0, Mathf.Sin(a1) * r);
            int b = v.Count; v.Add(p0); v.Add(new Vector3(0, h, 0)); v.Add(p1);
            tri.Add(b); tri.Add(b + 1); tri.Add(b + 2);
        }
        var m = new Mesh { name = "Flame Cone" };
        m.SetVertices(v); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds();
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static Mesh WaterGrid()
    {
        string path = Env + "WaterGrid.asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null) return existing;
        int n = 180; float size = 540f; float cell = size / n;
        var v = new Vector3[(n + 1) * (n + 1)];
        for (int z = 0; z <= n; z++) for (int x = 0; x <= n; x++) v[z * (n + 1) + x] = new Vector3(-size / 2 + x * cell, 0, -size / 2 + z * cell);
        var tri = new int[n * n * 6]; int k = 0;
        for (int z = 0; z < n; z++) for (int x = 0; x < n; x++)
        {
            int i = z * (n + 1) + x;
            tri[k++] = i; tri[k++] = i + n + 1; tri[k++] = i + 1;
            tri[k++] = i + 1; tri[k++] = i + n + 1; tri[k++] = i + n + 2;
        }
        var m = new Mesh { name = "Water Grid", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        m.vertices = v; m.triangles = tri; m.RecalculateNormals();
        m.bounds = new Bounds(Vector3.zero, new Vector3(size, 4f, size));
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static void BuildBlowingGrass(Transform cam, Material mat)
    {
        var go = new GameObject("Blowing Grass (흩날리는 풀잎)");
        go.transform.SetParent(cam, false);
        go.transform.localPosition = new Vector3(0, 0, 12f);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 8f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.8f, 1.3f);
        main.startRotation3D = true;
        main.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2);
        main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2);
        main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2);
        main.maxParticles = 120;
        main.gravityModifier = 0.02f;
        var em = ps.emission; em.rateOverTime = 7f;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(45f, 6f, 45f);
        var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(2.0f, 3.5f); vel.y = new ParticleSystem.MinMaxCurve(-0.2f, 0.6f); vel.z = new ParticleSystem.MinMaxCurve(0.6f, 1.6f);
        var noise = ps.noise; noise.enabled = true; noise.strength = 0.8f; noise.frequency = 0.4f;
        var rot = ps.rotationOverLifetime; rot.enabled = true; rot.separateAxes = true;
        rot.x = new ParticleSystem.MinMaxCurve(-2f, 2f); rot.y = new ParticleSystem.MinMaxCurve(-2f, 2f); rot.z = new ParticleSystem.MinMaxCurve(-3f, 3f);
        var col = ps.colorOverLifetime; col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                     new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
        col.color = grad;
        var pr = go.GetComponent<ParticleSystemRenderer>();
        pr.renderMode = ParticleSystemRenderMode.Mesh;
        var blade = AssetDatabase.LoadAssetAtPath<GameObject>(Env + "GrassBlade_A.fbx");
        pr.mesh = blade.GetComponentInChildren<MeshFilter>().sharedMesh;
        pr.sharedMaterial = mat;
        pr.alignment = ParticleSystemRenderSpace.World;
    }

    // ---------- 머티리얼 ----------
    static Texture2D Tex(string asset) { return AssetDatabase.LoadAssetAtPath<Texture2D>(Env + asset + "_BaseColor.png"); }

    static Material GetMat(string name, string shader)
    {
        string path = MatDir + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        var sh = Shader.Find(shader);
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
        else if (m.shader != sh) m.shader = sh;
        return m;
    }

    static Material LitMat(string name, string asset)
    {
        var m = GetMat(name, "Universal Render Pipeline/Lit");
        m.SetTexture("_BaseMap", Tex(asset));
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Smoothness", 0.05f);
        m.SetFloat("_Metallic", 0f);
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material ColorMat(string name, Color c)
    {
        var m = GetMat(name, "Universal Render Pipeline/Lit");
        m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", 0f);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material UnlitMat(string name, Color c)
    {
        var m = GetMat(name, "Universal Render Pipeline/Unlit");
        m.SetColor("_BaseColor", c);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material FoliageMat(string name, string asset, float strength, float speed, float height)
    {
        var m = GetMat(name, "Pelican/WindFoliage");
        m.SetTexture("_BaseMap", Tex(asset));
        m.SetFloat("_WindStrength", strength);
        m.SetFloat("_WindSpeed", speed);
        m.SetFloat("_SwayHeight", height);
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material WaterMat(string name, Color shallow, Color deep, float depthDist, float wave)
    {
        var m = GetMat(name, "Pelican/StylizedWater");
        m.SetColor("_ShallowColor", shallow); m.SetColor("_DeepColor", deep);
        m.SetFloat("_DepthDistance", depthDist); m.SetFloat("_WaveHeight", wave);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material ParticleMat(string name, string asset)
    {
        var m = GetMat(name, "Universal Render Pipeline/Particles/Simple Lit");
        m.SetTexture("_BaseMap", Tex(asset));
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Cull", 0f);
        EditorUtility.SetDirty(m);
        return m;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
    }
}
