using UnityEngine;

namespace Pelican
{
    /// 플레이어가 죽고 남긴 래그돌 시체 (엉덩이 뼈에 붙음).
    /// 물에서는 뜨고, 인벤토리에 넣으면 모델도 같이 숨고, 먹어서 없어지면 모델도 같이 없어짐
    public class RagdollCorpse : MonoBehaviour
    {
        GameObject body;
        Rigidbody[] rbs;
        Renderer[] renders;
        float buoyancy = 1.4f;
        /// 시체 몸 모델의 렌더러들 (구울 때 색 바꾸기용)
        public Renderer[] Renderers { get { return renders; } }

        public void Setup(GameObject bodyRoot, float buoy)
        {
            body = bodyRoot;
            buoyancy = buoy;
            rbs = bodyRoot.GetComponentsInChildren<Rigidbody>(true);
            renders = bodyRoot.GetComponentsInChildren<Renderer>(true);
        }

        void OnEnable() { Show(true); }
        void OnDisable() { Show(false); } // 인벤토리에 넣으면 숨김

        void Show(bool on)
        {
            if (renders == null) return;
            foreach (var r in renders) if (r != null) r.enabled = on;
        }

        void OnDestroy()
        {
            if (body != null) Destroy(body); // 먹거나 사라지면 모델도 같이
        }

        void FixedUpdate()
        {
            if (rbs == null) return;
            foreach (var rb in rbs)
            {
                if (rb == null || rb.isKinematic) continue;
                Vector3 pos = rb.worldCenterOfMass;
                if (pos.y < Sea.Level)
                {
                    rb.AddForce(Vector3.up * (-Physics.gravity.y * buoyancy + (Sea.Level - pos.y) * 20f), ForceMode.Acceleration);
                    rb.linearVelocity *= 0.98f;
                }
            }
        }
    }
}
