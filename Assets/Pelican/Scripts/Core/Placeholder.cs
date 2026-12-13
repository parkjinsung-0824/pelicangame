using System.Collections.Generic;
using UnityEngine;

namespace Pelican
{
    /// 에셋 교체 전 임시 모델. CreatureData / ShopItemData 의 prefab 을 채우면 이 모델은 쓰이지 않습니다.
    public static class Placeholder
    {
        static readonly Dictionary<Color, Material> cache = new Dictionary<Color, Material>();

        public static Material Mat(Color c)
        {
            Material m;
            if (cache.TryGetValue(c, out m) && m != null) return m;
            var sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) sh = Shader.Find("Standard");
            m = new Material(sh);
            m.color = c;
            cache[c] = m;
            return m;
        }

        public static GameObject Part(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Color color, Vector3 euler = default(Vector3))
        {
            var g = GameObject.CreatePrimitive(type);
            // 물리 콜백(트리거 등) 안에서 생성될 때 DestroyImmediate 를 쓰면 에러가 나서 콜라이더가 안 지워짐 → 끄고 Destroy
            var col = g.GetComponent<Collider>();
            if (col != null) { col.enabled = false; if (Application.isPlaying) Object.Destroy(col); else Object.DestroyImmediate(col); }
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localEulerAngles = euler;
            g.transform.localScale = scale;
            g.GetComponent<Renderer>().sharedMaterial = Mat(color);
            return g;
        }

        public static void StripColliders(GameObject g)
        {
            foreach (var c in g.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        }

        public static GameObject CreatureVisual(CreatureData d, Transform parent)
        {
            if (d.prefab != null)
            {
                var p = Object.Instantiate(d.prefab, parent);
                StripColliders(p);
                return p;
            }
            var root = new GameObject("Visual (임시)");
            root.transform.SetParent(parent, false);
            var t = root.transform;
            float L = d.visualLength;
            Color c = Names.GradeColor(d.grade);
            Color dark = new Color(c.r * 0.7f, c.g * 0.7f, c.b * 0.7f);
            var S = PrimitiveType.Sphere; var C = PrimitiveType.Cube; var Y = PrimitiveType.Cylinder; var P = PrimitiveType.Capsule;
            switch (d.rig)
            {
                case RigGroup.Flat:
                    Part(S, t, Vector3.zero, new Vector3(L, 0.12f * L, 0.8f * L), c);
                    Part(Y, t, new Vector3(0, 0, -0.6f * L), new Vector3(0.04f * L, 0.3f * L, 0.04f * L), dark, new Vector3(90, 0, 0));
                    break;
                case RigGroup.Eel:
                    Part(P, t, Vector3.zero, new Vector3(0.15f * L, 0.5f * L, 0.15f * L), c, new Vector3(90, 0, 0));
                    break;
                case RigGroup.Whale:
                    Part(S, t, Vector3.zero, new Vector3(0.45f * L, 0.4f * L, L), c);
                    Part(C, t, new Vector3(0, 0, -0.55f * L), new Vector3(0.45f * L, 0.05f * L, 0.18f * L), dark);
                    break;
                case RigGroup.Cephalopod:
                    Part(S, t, new Vector3(0, 0, 0.2f * L), new Vector3(0.4f * L, 0.4f * L, 0.6f * L), c);
                    for (int i = 0; i < 4; i++)
                        Part(Y, t, new Vector3((i - 1.5f) * 0.1f * L, 0, -0.25f * L), new Vector3(0.05f * L, 0.25f * L, 0.05f * L), dark, new Vector3(90, 0, 0));
                    break;
                case RigGroup.Crustacean:
                    Part(C, t, Vector3.zero, new Vector3(0.6f * L, 0.25f * L, 0.5f * L), c);
                    Part(S, t, new Vector3(-0.3f * L, 0, 0.35f * L), Vector3.one * 0.22f * L, dark);
                    Part(S, t, new Vector3(0.3f * L, 0, 0.35f * L), Vector3.one * 0.22f * L, dark);
                    break;
                case RigGroup.Quadruped:
                    Part(C, t, new Vector3(0, 0.1f * L, 0), new Vector3(0.35f * L, 0.3f * L, 0.75f * L), c);
                    Part(S, t, new Vector3(0, 0.2f * L, 0.45f * L), Vector3.one * 0.28f * L, c);
                    for (int i = 0; i < 4; i++)
                        Part(C, t, new Vector3((i % 2 == 0 ? -1 : 1) * 0.14f * L, -0.1f * L, (i < 2 ? 1 : -1) * 0.25f * L), new Vector3(0.08f * L, 0.2f * L, 0.08f * L), dark);
                    break;
                case RigGroup.Turtle:
                    Part(S, t, Vector3.zero, new Vector3(0.8f * L, 0.35f * L, 0.8f * L), c);
                    Part(S, t, new Vector3(0, 0, 0.5f * L), Vector3.one * 0.2f * L, dark);
                    break;
                case RigGroup.Frog:
                    Part(S, t, Vector3.zero, new Vector3(0.6f * L, 0.45f * L, 0.6f * L), c);
                    Part(S, t, new Vector3(-0.15f * L, 0.22f * L, 0.18f * L), Vector3.one * 0.14f * L, Color.white);
                    Part(S, t, new Vector3(0.15f * L, 0.22f * L, 0.18f * L), Vector3.one * 0.14f * L, Color.white);
                    break;
                case RigGroup.Bird:
                    Part(S, t, Vector3.zero, new Vector3(0.35f * L, 0.35f * L, 0.6f * L), c);
                    Part(C, t, Vector3.zero, new Vector3(L, 0.04f * L, 0.3f * L), dark);
                    Part(C, t, new Vector3(0, 0.05f * L, 0.38f * L), new Vector3(0.08f * L, 0.08f * L, 0.18f * L), new Color(1f, 0.75f, 0.2f));
                    break;
                default:
                    Part(S, t, Vector3.zero, new Vector3(0.35f * L, 0.4f * L, L), c);
                    Part(C, t, new Vector3(0, 0, -0.55f * L), new Vector3(0.05f * L, 0.35f * L, 0.22f * L), dark);
                    break;
            }
            return root;
        }

        public static GameObject ItemVisual(ItemKind kind, Transform parent)
        {
            var root = new GameObject("Visual (임시)");
            root.transform.SetParent(parent, false);
            var t = root.transform;
            switch (kind)
            {
                case ItemKind.Coin:
                    Part(PrimitiveType.Cylinder, t, Vector3.zero, new Vector3(0.45f, 0.06f, 0.45f), new Color(1f, 0.79f, 0.24f)); break;
                case ItemKind.Medkit:
                    Part(PrimitiveType.Cube, t, Vector3.zero, new Vector3(0.5f, 0.3f, 0.4f), new Color(0.9f, 0.28f, 0.3f));
                    Part(PrimitiveType.Cube, t, new Vector3(0, 0.16f, 0), new Vector3(0.3f, 0.02f, 0.08f), Color.white);
                    Part(PrimitiveType.Cube, t, new Vector3(0, 0.16f, 0), new Vector3(0.08f, 0.02f, 0.3f), Color.white); break;
                case ItemKind.Bandage:
                    Part(PrimitiveType.Cylinder, t, Vector3.zero, new Vector3(0.3f, 0.1f, 0.3f), Color.white); break;
                case ItemKind.Canned:
                    Part(PrimitiveType.Cylinder, t, Vector3.zero, new Vector3(0.25f, 0.18f, 0.25f), new Color(0.75f, 0.78f, 0.8f)); break;
                case ItemKind.Pistol:
                    Part(PrimitiveType.Cube, t, Vector3.zero, new Vector3(0.1f, 0.12f, 0.4f), new Color(0.2f, 0.22f, 0.25f)); break;
                case ItemKind.Shotgun:
                    Part(PrimitiveType.Cube, t, Vector3.zero, new Vector3(0.12f, 0.14f, 0.9f), new Color(0.35f, 0.24f, 0.16f)); break;
                case ItemKind.Sniper:
                    Part(PrimitiveType.Cube, t, Vector3.zero, new Vector3(0.1f, 0.12f, 1.3f), new Color(0.1f, 0.2f, 0.28f));
                    Part(PrimitiveType.Cylinder, t, new Vector3(0, 0.12f, 0.1f), new Vector3(0.08f, 0.15f, 0.08f), Color.black, new Vector3(90, 0, 0)); break;
                case ItemKind.Bait: // 섬 업그레이드 미끼: 빛나는 큰 미끼
                    Part(PrimitiveType.Sphere, t, Vector3.zero, new Vector3(0.35f, 0.35f, 0.5f), new Color(1f, 0.35f, 0.75f));
                    Part(PrimitiveType.Cylinder, t, new Vector3(0, 0.22f, 0), new Vector3(0.05f, 0.15f, 0.05f), new Color(1f, 0.85f, 0.2f)); break;
                case ItemKind.Steroid: // 주사기
                    Part(PrimitiveType.Cylinder, t, Vector3.zero, new Vector3(0.1f, 0.2f, 0.1f), new Color(0.6f, 1f, 0.6f), new Vector3(90, 0, 0));
                    Part(PrimitiveType.Cylinder, t, new Vector3(0, 0, 0.25f), new Vector3(0.02f, 0.08f, 0.02f), Color.gray, new Vector3(90, 0, 0)); break;
                case ItemKind.Worm: // 지렁이
                    Part(PrimitiveType.Capsule, t, Vector3.zero, new Vector3(0.08f, 0.18f, 0.08f), new Color(0.85f, 0.45f, 0.45f), new Vector3(90, 0, 30));
                    Part(PrimitiveType.Capsule, t, new Vector3(0.1f, 0, 0.12f), new Vector3(0.08f, 0.14f, 0.08f), new Color(0.85f, 0.45f, 0.45f), new Vector3(90, 0, -40)); break;
                case ItemKind.Map: // 둘둘 만 지도
                    Part(PrimitiveType.Cylinder, t, Vector3.zero, new Vector3(0.14f, 0.25f, 0.14f), new Color(0.93f, 0.85f, 0.65f), new Vector3(0, 0, 90));
                    Part(PrimitiveType.Cylinder, t, Vector3.zero, new Vector3(0.15f, 0.02f, 0.15f), new Color(0.75f, 0.2f, 0.2f), new Vector3(0, 0, 90)); break;
                case ItemKind.Harpoon: // 고래용 작살
                    Part(PrimitiveType.Cylinder, t, Vector3.zero, new Vector3(0.07f, 0.7f, 0.07f), new Color(0.5f, 0.33f, 0.18f), new Vector3(90, 0, 0));
                    Part(PrimitiveType.Cube, t, new Vector3(0, 0, 0.75f), new Vector3(0.16f, 0.04f, 0.22f), new Color(0.6f, 0.62f, 0.66f), new Vector3(0, 45, 0)); break;
                case ItemKind.Boat:
                    Part(PrimitiveType.Cube, t, Vector3.zero, new Vector3(0.5f, 0.2f, 0.9f), new Color(0.55f, 0.36f, 0.2f)); break;
                case ItemKind.Bomb: // 폭탄
                    Part(PrimitiveType.Sphere, t, Vector3.zero, Vector3.one * 0.35f, new Color(0.12f, 0.12f, 0.14f));
                    Part(PrimitiveType.Cylinder, t, new Vector3(0, 0.2f, 0), new Vector3(0.04f, 0.06f, 0.04f), new Color(0.9f, 0.6f, 0.2f)); break;
                case ItemKind.Key: // 열쇠 (임시 모양: 고리 + 막대 + 이빨)
                    Part(PrimitiveType.Cylinder, t, new Vector3(0, 0, -0.16f), new Vector3(0.16f, 0.025f, 0.16f), new Color(0.95f, 0.75f, 0.2f));
                    Part(PrimitiveType.Cube, t, new Vector3(0, 0, 0.05f), new Vector3(0.04f, 0.04f, 0.3f), new Color(0.95f, 0.75f, 0.2f));
                    Part(PrimitiveType.Cube, t, new Vector3(0.05f, 0, 0.17f), new Vector3(0.07f, 0.035f, 0.035f), new Color(0.95f, 0.75f, 0.2f));
                    Part(PrimitiveType.Cube, t, new Vector3(0.05f, 0, 0.1f), new Vector3(0.06f, 0.035f, 0.035f), new Color(0.95f, 0.75f, 0.2f)); break;
                default:
                    Part(PrimitiveType.Cube, t, Vector3.zero, Vector3.one * 0.4f, Color.gray); break;
            }
            return root;
        }
    }
}
