using System.Collections.Generic;
using UnityEngine;

namespace Pelican
{
    /// 움직이는 것(펠리컨·생물·물건·배)의 렌더러에 "거품 제외" 렌더링 레이어 표시를 붙임
    /// → 바다 해안 거품(흰 띠)이 물에 잠긴 펠리컨 몸 등에 생기지 않음 (NoFoamMaskFeature 참고)
    /// 0.5초마다 새로 생긴 것을 찾아 표시. 펠리컨은 붙는 것(먹은 것 등)이 바뀌니 매번 다시 표시
    public class NoFoamMarker : MonoBehaviour
    {
        static NoFoamMarker inst;
        readonly HashSet<int> done = new HashSet<int>();
        float next;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (inst != null) return;
            var go = new GameObject("거품 제외 표시 (움직이는 것)");
            DontDestroyOnLoad(go);
            inst = go.AddComponent<NoFoamMarker>();
        }

        void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.5f;
            if (done.Count > 20000) done.Clear();
            MarkAll<Creature>();
            MarkAll<WorldItem>();
            MarkAll<Boat>();
            MarkAll<PirateShip>();
            MarkAll<MerchantShip>();
            var gm = GameManager.I;
            if (gm != null && gm.player != null) Mark(gm.player.gameObject, true);
        }

        void MarkAll<T>() where T : Component
        {
            foreach (var c in FindObjectsByType<T>(FindObjectsSortMode.None))
                if (c != null) Mark(c.gameObject, false);
        }

        void Mark(GameObject g, bool always)
        {
            int id = g.GetInstanceID();
            if (!always && done.Contains(id)) return;
            done.Add(id);
            uint bits = NoFoamMaskFeature.LayerBits;
            foreach (var r in g.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                if ((r.renderingLayerMask & bits) == 0) r.renderingLayerMask |= bits;
            }
        }
    }
}
