using System.Collections.Generic;
using UnityEngine;

namespace Pelican
{
    /// 설치한 드론: [E]로 지금 자리에 놓으면 날개가 돌며 위로 날아올라 떠 있음 (여러 대 가능).
    /// 드론마다 색이 다름 (빨·주·노·초·파·보, 그다음 흰·검정 … 다시 처음부터). 멀리 가면 그 색 화살표와 거리가 뜸.
    /// 드론 바로 밑에서 [E] 를 누르면 내려와서 다시 주울 수 있는 물건이 됨
    public class DroneUnit : Interactable
    {
        public static readonly List<DroneUnit> Deployed = new List<DroneUnit>();
        public static readonly Color[] Palette =
        {
            new Color(0.95f, 0.2f, 0.18f), new Color(1f, 0.55f, 0.1f), new Color(1f, 0.88f, 0.15f), new Color(0.25f, 0.85f, 0.3f),
            new Color(0.2f, 0.5f, 1f), new Color(0.68f, 0.38f, 0.98f), Color.white, new Color(0.12f, 0.12f, 0.14f)
        };

        [Tooltip("땅에서 떠 있는 높이 (m)")] public float hoverHeight = 25f;
        [Tooltip("올라가는 빠르기 (m/s)")] public float riseSpeed = 7f;
        [Tooltip("내려오는 빠르기 (m/s)")] public float landSpeed = 6f;
        [Tooltip("날개 빠르기 (도/초)")] public float rotorSpeed = 2400f;
        [Tooltip("이 거리(m)보다 멀어지면 화살표 표시")] public float arrowDistance = 25f;

        public int colorIndex;
        public Color color;
        ShopItemData data;
        Vector3 ground;
        /// 이 드론의 상점 데이터 / 아래 땅 위치 (이어하기 저장용)
        public ShopItemData Data { get { return data; } }
        public Vector3 Ground { get { return ground; } }
        enum State { Rising, Hover, Landing }
        State state;
        DroneRotors rotors;
        float t0;

        /// 들고 있는 드론을 지금 자리에 설치
        public static bool Deploy(WorldItem w, Vector3 at)
        {
            var gm = GameManager.I;
            if (w == null || gm == null) return false;
            var d = w.shopData;
            if (d == null) foreach (var s in gm.database.shopItems) if (s != null && s.kind == ItemKind.Drone) { d = s; break; }
            if (d == null || d.prefab == null) return false;
            float gy = Spawner.I != null ? Spawner.I.GroundY(at) : at.y;
            var g = new Vector3(at.x, Mathf.Max(gy, Sea.Level), at.z);
            var go = new GameObject("드론 (설치됨)");
            go.transform.position = g + Vector3.up * 0.3f;
            var pl = gm.player;
            if (pl != null) { var f = pl.transform.forward; f.y = 0f; if (f.sqrMagnitude > 1e-4f) go.transform.rotation = Quaternion.LookRotation(f); }
            var vis = Instantiate(d.prefab, go.transform);
            Placeholder.StripColliders(vis);
            var u = go.AddComponent<DroneUnit>();
            u.Setup(d, g);
            Destroy(w.gameObject);
            gm.Toast("드론을 띄웠다");
            return true;
        }

        /// (이어하기) 이미 떠 있던 드론을 그 자리 하늘에 바로 만듦
        public static DroneUnit SpawnDeployed(ShopItemData d, Vector3 g)
        {
            if (d == null || d.prefab == null) return null;
            var go = new GameObject("드론 (설치됨)");
            go.transform.position = g;
            var vis = Instantiate(d.prefab, go.transform);
            Placeholder.StripColliders(vis);
            var u = go.AddComponent<DroneUnit>();
            u.Setup(d, g);
            go.transform.position = g + Vector3.up * u.hoverHeight;
            u.state = State.Hover;
            return u;
        }

        void Setup(ShopItemData d, Vector3 g)
        {
            data = d; ground = g; state = State.Rising; t0 = Random.value * 10f;
            range = 3f;
            // 비어 있는 가장 앞 색
            var used = new HashSet<int>();
            foreach (var o in Deployed) if (o != null && o != this) used.Add(o.colorIndex);
            int i = 0; while (used.Contains(i)) i++;
            colorIndex = i; color = Palette[i % Palette.Length];
            if (!Deployed.Contains(this)) Deployed.Add(this);
            rotors = GetComponentInChildren<DroneRotors>(true);
            if (rotors == null) rotors = gameObject.AddComponent<DroneRotors>();
            rotors.speed = rotorSpeed;
            // 몸에 색 살짝 + 아래에 같은 색 작은 불빛 (멀리서도, 밤에도 구분)
            var mpb = new MaterialPropertyBlock();
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                r.GetPropertyBlock(mpb);
                var c = Color.Lerp(Color.white, color, 0.45f);
                mpb.SetColor("_BaseColor", c); mpb.SetColor("_Color", c);
                r.SetPropertyBlock(mpb);
            }
            var beacon = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            var bc = beacon.GetComponent<Collider>(); if (bc != null) Destroy(bc);
            beacon.name = "불빛"; beacon.transform.SetParent(transform, false);
            beacon.transform.localPosition = new Vector3(0f, -0.12f, 0f); beacon.transform.localScale = Vector3.one * 0.09f;
            beacon.GetComponent<Renderer>().sharedMaterial = Placeholder.Mat(color);
            var lg = new GameObject("불빛 조명"); lg.transform.SetParent(beacon.transform, false);
            var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.color = color; l.range = 5f; l.intensity = 2.5f; l.shadows = LightShadows.None;
        }

        protected override void OnDisable() { base.OnDisable(); Deployed.Remove(this); }

        /// 드론 바로 밑 땅에서 E
        public override Vector3 InteractPoint { get { return new Vector3(transform.position.x, ground.y, transform.position.z); } }
        public override string Prompt { get { return state == State.Hover ? "[E] Call drone down" : ""; } }

        public override void Interact(PelicanInteractor who)
        {
            if (state != State.Hover) return;
            state = State.Landing;
            if (GameManager.I != null) GameManager.I.Toast("드론이 내려온다");
        }

        void Update()
        {
            float dt = Time.deltaTime;
            var p = transform.position;
            float top = ground.y + hoverHeight;
            switch (state)
            {
                case State.Rising:
                    p.y = Mathf.MoveTowards(p.y, top, riseSpeed * dt * Mathf.Lerp(0.4f, 1f, Mathf.Clamp01((top - p.y) / 4f)));
                    if (Mathf.Abs(p.y - top) < 0.05f) state = State.Hover;
                    break;
                case State.Hover:
                    p.y = top + Mathf.Sin((Time.time + t0) * 1.4f) * 0.25f; // 살짝 오르내림
                    break;
                case State.Landing:
                    p.y = Mathf.MoveTowards(p.y, ground.y + 0.25f, landSpeed * dt * Mathf.Lerp(0.3f, 1f, Mathf.Clamp01((p.y - ground.y) / 4f)));
                    if (p.y <= ground.y + 0.3f) { Land(); return; }
                    break;
            }
            transform.position = p;
            transform.Rotate(0f, Mathf.Sin((Time.time + t0) * 0.5f) * 8f * dt, 0f); // 제자리에서 천천히 두리번
            if (rotors != null) rotors.speed = rotorSpeed;
        }

        /// 다 내려오면 다시 주울 수 있는 드론 물건으로
        void Land()
        {
            var gm = GameManager.I;
            if (gm != null && data != null) gm.SpawnShopItem(data, ground + Vector3.up * 0.4f);
            Destroy(gameObject);
        }
    }
}
