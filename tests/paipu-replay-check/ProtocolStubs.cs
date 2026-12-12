// DTOs outside the replay path and the unused live Unity wire helpers.
namespace UnityEngine
{
    public static class JsonUtility
    {
        public static T FromJson<T>(string json) => throw new System.NotSupportedException();
        public static string ToJson(object value) => throw new System.NotSupportedException();
    }
}

namespace YunJian.Riichi
{
    public class PublicOpponentCard { }
    public class TitleCounter { }
    public class CharacterChoice { }
    public sealed class WardrobeLoadout
    {
        public string stick, winEffect, riichiEffect, callout, hand, music, headFrame, cloth, tileBack, tileFace, lobbyBackground;
    }
}
