using System.Collections.Generic;
using UnityEngine;

namespace Pelican
{
    /// 씬에서 잡은 자세(NPCSpot)를 덮어쓰기 전의 원래(프리팹) 뼈 자세·대기 동작 설정을 기억해 둠.
    /// Restore() 하면 원래 뼈대로 돌아감 (인어가 싸움을 시작하면 앉은 자세를 버리고 꼬리를 쭉 편 몸으로 헤엄치게)
    public class NPCPoseRestore : MonoBehaviour
    {
        struct T { public Transform t; public Vector3 p, s; public Quaternion r; }
        readonly List<T> saved = new List<T>();
        string idleJson;
        bool has;

        public void Remember(Transform root)
        {
            saved.Clear();
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t != root) saved.Add(new T { t = t, p = t.localPosition, r = t.localRotation, s = t.localScale });
            var idle = root.GetComponentInChildren<NPCIdle>(true);
            idleJson = idle != null ? JsonUtility.ToJson(idle) : null;
            has = true;
        }

        public void Restore()
        {
            if (!has) return;
            foreach (var x in saved) if (x.t != null) { x.t.localPosition = x.p; x.t.localRotation = x.r; x.t.localScale = x.s; }
            var idle = GetComponentInChildren<NPCIdle>(true);
            if (idle != null)
            {
                if (idleJson != null) { var seat = idle.seat; var carried = idle.carried; JsonUtility.FromJsonOverwrite(idleJson, idle); idle.seat = seat; idle.carried = carried; }
                idle.Reinit();
            }
        }
    }
}
