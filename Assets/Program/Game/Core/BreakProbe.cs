using System.IO;

namespace Hackathon26Win07.Game.Core
{
    // CI の検証用。マージしない
    public static class BreakProbe
    {
        public static void Leak()
        {
            var s = new MemoryStream();
            s.WriteByte(1);
        }
    }
}
