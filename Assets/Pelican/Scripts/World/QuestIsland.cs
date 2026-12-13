using System.Collections.Generic;
using UnityEngine;

namespace Pelican
{
    /// 퀘스트 섬 (1~5번). 지도 안내 대상 · 퀘스트 내용은 이 섬 밑에 붙임
    public class QuestIsland : MonoBehaviour
    {
        public static readonly List<QuestIsland> All = new List<QuestIsland>();
        [Tooltip("0 = 1번 섬")] public int index;
        public string displayName = "섬";
        [Tooltip("섬 반지름 (m)")] public float radius = 20f;
        public bool cleared;

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); }

        public static QuestIsland Get(int index)
        {
            foreach (var q in All) if (q != null && q.index == index) return q;
            return null;
        }
    }
}
