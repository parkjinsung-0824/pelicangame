using UnityEngine;

namespace Pelican
{
    /// 해수면 높이. 바다(Water) 오브젝트에 붙여두면 그 오브젝트의 y가 해수면이 됨
    [DefaultExecutionOrder(-1000)]
    [ExecuteAlways]
    public class Sea : MonoBehaviour
    {
        static Sea inst;
        static float cached;

        public static float Level
        {
            get
            {
                if (inst == null) { inst = FindFirstObjectByType<Sea>(); }
                if (inst != null) cached = inst.transform.position.y;
                return cached;
            }
        }

        void OnEnable() { inst = this; cached = transform.position.y; }
    }
}
