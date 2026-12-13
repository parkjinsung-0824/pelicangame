using System.Collections.Generic;
using UnityEngine;

namespace Pelican
{
    /// E 키로 상호작용하는 것들 (보물상자, NPC 등)의 공통 부모
    public abstract class Interactable : MonoBehaviour
    {
        public static readonly List<Interactable> All = new List<Interactable>();
        [Tooltip("이 거리(m, 펠리컨 크기 1 기준) 안에서 E로 상호작용")] public float range = 3f;

        protected virtual void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        protected virtual void OnDisable() { All.Remove(this); }

        /// 화면에 뜰 안내 문구 (빈 문자열이면 상호작용 불가)
        public abstract string Prompt { get; }
        public abstract void Interact(PelicanInteractor who);
        /// 거리를 재는 기준 위치 (기본은 이 오브젝트 위치)
        public virtual Vector3 InteractPoint { get { return transform.position; } }
        /// 펠리컨(발)과 이 높이 차이(m, 크기 1 기준)보다 크면 상호작용 안 됨 (기본: 높이 상관없음. 상자는 위·아래 층에서 안 열리게)
        public virtual float MaxHeightDiff { get { return float.PositiveInfinity; } }

        public static Interactable Nearest(Vector3 p, float sizeMult)
        {
            Interactable best = null;
            float bd = float.MaxValue;
            foreach (var it in All)
            {
                if (it == null || !it.isActiveAndEnabled || string.IsNullOrEmpty(it.Prompt)) continue;
                Vector3 ip = it.InteractPoint;
                if (Mathf.Abs(ip.y - p.y) > it.MaxHeightDiff * Mathf.Max(1f, sizeMult)) continue; // 너무 위·아래
                Vector3 d = ip - p; d.y = 0f;
                float dist = d.magnitude;
                if (dist < it.range * Mathf.Max(1f, sizeMult) && dist < bd) { bd = dist; best = it; }
            }
            return best;
        }
    }
}
