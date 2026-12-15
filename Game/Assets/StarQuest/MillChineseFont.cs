using UnityEngine;

namespace StarQuest
{
    internal static class MillChineseFont
    {
        private static Font face;

        internal static Font Face => face != null ? face
            : face = Resources.Load<Font>("StarQuestText/NotoSansSC-Regular");
    }
}
