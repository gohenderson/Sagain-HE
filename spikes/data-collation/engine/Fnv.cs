// FNV-1a, 64 bits, as tools/reference/JavaTextReference.java hashes.
internal static class Fnv
{
    public const ulong Seed = 0xcbf29ce484222325UL;

    public static ulong Hash(ulong h, int b) => (h ^ (uint)(b & 0xff)) * 0x100000001b3UL;

    public static ulong Hash(ulong h, byte[] bytes)
    {
        foreach (var b in bytes)
        {
            h = Hash(h, b);
        }
        return Hash(h, 0xff);
    }
}
