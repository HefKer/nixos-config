// The game's save format, kept as objects: what was written, by the bytes it was written to.
using System.Collections.Generic;

namespace ZeroFormatter
{
    public static class ZeroFormatterSerializer
    {
        public static Dictionary<byte[], object> written = new Dictionary<byte[], object>();
        public static bool loses;
        public static byte[] Serialize<T>(T obj)
        {
            var bytes = new byte[1];
            if (!loses) written[bytes] = obj;
            return bytes;
        }
    }
}
