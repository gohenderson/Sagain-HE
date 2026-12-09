// New in the port: a reader of ZIP files that behaves as java.util.zip.ZipInputStream does for
// Saxon's JarCollection: it reads the entries in file order from their local headers, and gives
// each entry's name, sizes, CRC, method, local extra field and time as java.util.zip.ZipEntry does.
// C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.IO.Compression;
using System.Text;

namespace Saxon.Resource;

/// <summary>An entry of a ZIP file, as Java's <c>ZipEntry</c> read by <c>ZipInputStream</c>.</summary>
internal sealed class JavaZipEntry
{
    /// <summary>The entry's name, decoded as UTF-8.</summary>
    public string Name { get; set; } = "";

    /// <summary>Whether the name ends with a slash.</summary>
    public bool IsDirectory => Name.EndsWith("/", StringComparison.Ordinal);

    /// <summary>The compressed size, or -1 while unknown.</summary>
    public long CompressedSize { get; set; } = -1;

    /// <summary>The uncompressed size, or -1 while unknown.</summary>
    public long Size { get; set; } = -1;

    /// <summary>The CRC-32 of the content, or -1 while unknown.</summary>
    public long Crc { get; set; } = -1;

    /// <summary>The compression method: 0 stored, 8 deflated.</summary>
    public int Method { get; set; }

    /// <summary>The local header's extra field, or null if it's empty.</summary>
    public byte[]? Extra { get; set; }

    /// <summary>The modification time in milliseconds since 1970 (Java <c>getTime()</c>), or -1.</summary>
    public long Time { get; set; } = -1;

    internal int Flag { get; set; }

    internal long DataStart { get; set; }

    internal long HeaderOffset { get; set; }
}

/// <summary>Reads the entries of a ZIP file in order (Java <c>ZipInputStream</c>).</summary>
internal sealed class JavaZipInputStream
{
    private const uint LocSig = 0x04034b50;
    private const uint ExtSig = 0x08074b50;
    private const uint CenSig = 0x02014b50;
    private const uint EndSig = 0x06054b50;

    private readonly byte[] _data;
    private long _pos;
    private JavaZipEntry? _current;
    private bool _currentRead;
    private Dictionary<long, (long CompressedSize, long Size, long Crc)>? _central;

    /// <summary>Reads a ZIP file held in memory.</summary>
    public JavaZipInputStream(byte[] data) => _data = data;

    /// <summary>The next entry, or null at the end (Java <c>getNextEntry()</c>), skipping the
    /// content of the current entry if it hasn't been read.</summary>
    /// <exception cref="IOException">The file is corrupt.</exception>
    public JavaZipEntry? GetNextEntry()
    {
        if (_current is not null && !_currentRead)
        {
            ReadContent();
        }
        _current = null;
        if (_pos + 30 > _data.Length || U32(_pos) != LocSig)
        {
            return null;
        }
        var e = new JavaZipEntry
        {
            HeaderOffset = _pos,
            Flag = U16(_pos + 6),
            Method = U16(_pos + 8),
        };
        long dosTime = U32(_pos + 10);
        var nameLength = U16(_pos + 26);
        var extraLength = U16(_pos + 28);
        if (_pos + 30 + nameLength + extraLength > _data.Length)
        {
            throw new EndOfStreamException("Unexpected end of ZLIB input stream");
        }
        e.Name = Encoding.UTF8.GetString(_data, (int)_pos + 30, nameLength);
        if ((e.Flag & 8) == 8)
        {
            if (e.Method != 8)
            {
                throw new IOException("only DEFLATED entries can have EXT descriptor");
            }
        }
        else
        {
            e.Crc = U32(_pos + 14);
            e.CompressedSize = U32(_pos + 18);
            e.Size = U32(_pos + 22);
        }
        if (extraLength > 0)
        {
            var extra = new byte[extraLength];
            Array.Copy(_data, _pos + 30 + nameLength, extra, 0, extraLength);
            e.Extra = extra;
            ReadExtra(e, extra);
        }
        if (e.Time == -1)
        {
            e.Time = DosToJavaTime(dosTime);
        }
        e.DataStart = _pos + 30 + nameLength + extraLength;
        _current = e;
        _currentRead = false;
        return e;
    }

    /// <summary>Reads the whole content of the current entry, filling in its sizes and CRC if
    /// the local header left them out.</summary>
    /// <exception cref="IOException">The content is corrupt.</exception>
    public byte[] ReadContent()
    {
        var e = _current ?? throw new InvalidOperationException("No current entry");
        _currentRead = true;
        long compressedSize = e.CompressedSize, size = e.Size, crc = e.Crc;
        if ((e.Flag & 8) == 8)
        {
            if (!Central().TryGetValue(e.HeaderOffset, out var c))
            {
                throw new IOException("invalid EXT descriptor");
            }
            (compressedSize, size, crc) = c;
        }
        if (e.DataStart + compressedSize > _data.Length)
        {
            throw new EndOfStreamException("Unexpected end of ZLIB input stream");
        }
        byte[] content;
        switch (e.Method)
        {
            case 0:
                content = new byte[compressedSize];
                Array.Copy(_data, e.DataStart, content, 0, compressedSize);
                break;
            case 8:
                using (var input = new MemoryStream(_data, (int)e.DataStart, (int)compressedSize))
                using (var inflater = new DeflateStream(input, CompressionMode.Decompress))
                using (var output = new MemoryStream())
                {
                    try
                    {
                        inflater.CopyTo(output);
                    }
                    catch (InvalidDataException ex)
                    {
                        throw new IOException(ex.Message, ex);
                    }
                    content = output.ToArray();
                }
                break;
            default:
                throw new IOException("invalid compression method");
        }
        _pos = e.DataStart + compressedSize;
        if ((e.Flag & 8) == 8)
        {
            if (_pos + 4 <= _data.Length && U32(_pos) == ExtSig)
            {
                _pos += 4;
            }
            _pos += size >= 0xFFFFFFFFL || compressedSize >= 0xFFFFFFFFL ? 20 : 12;
            e.Crc = crc;
            e.CompressedSize = compressedSize;
            e.Size = size;
        }
        if (content.Length != size)
        {
            throw new IOException("invalid entry size (expected " + size + " but got " + content.Length + " bytes)");
        }
        if (Crc32(content) != crc)
        {
            throw new IOException("invalid entry CRC (expected 0x" + crc.ToString("x", System.Globalization.CultureInfo.InvariantCulture)
                + " but got 0x" + Crc32(content).ToString("x", System.Globalization.CultureInfo.InvariantCulture) + ")");
        }
        return content;
    }

    private static void ReadExtra(JavaZipEntry e, byte[] extra)
    {
        // As ZipEntry.setExtra0 for a local header: ZIP64 sizes, NTFS and extended timestamps.
        var pos = 0;
        while (pos + 4 <= extra.Length)
        {
            var tag = extra[pos] | (extra[pos + 1] << 8);
            var sz = extra[pos + 2] | (extra[pos + 3] << 8);
            pos += 4;
            if (pos + sz > extra.Length)
            {
                break;
            }
            switch (tag)
            {
                case 0x0001:
                    if (sz >= 16 && (e.Size == 0xFFFFFFFFL || e.CompressedSize == 0xFFFFFFFFL))
                    {
                        e.Size = (long)BitConverter.ToUInt64(LittleEndian(extra, pos, 8), 0);
                        e.CompressedSize = (long)BitConverter.ToUInt64(LittleEndian(extra, pos + 8, 8), 0);
                    }
                    break;
                case 0x000a:
                    if (sz >= 32 && (extra[pos + 4] | (extra[pos + 5] << 8)) == 1 && (extra[pos + 6] | (extra[pos + 7] << 8)) == 24)
                    {
                        var wtime = BitConverter.ToInt64(LittleEndian(extra, pos + 8, 8), 0);
                        if (wtime != long.MinValue)
                        {
                            // Windows ticks (100ns since 1601) to Java milliseconds.
                            e.Time = FloorDiv(wtime - 116444736000000000L, 10000);
                        }
                    }
                    break;
                case 0x5455:
                    if (sz >= 5 && (extra[pos] & 1) != 0)
                    {
                        e.Time = BitConverter.ToInt32(LittleEndian(extra, pos + 1, 4), 0) * 1000L;
                    }
                    break;
            }
            pos += sz;
        }
    }

    private Dictionary<long, (long, long, long)> Central()
    {
        if (_central is not null)
        {
            return _central;
        }
        _central = [];
        long end = -1;
        for (long i = _data.Length - 22; i >= 0 && i >= _data.Length - 22 - 65535; i--)
        {
            if (U32(i) == EndSig)
            {
                end = i;
                break;
            }
        }
        if (end < 0)
        {
            return _central;
        }
        long count = U16(end + 10);
        long pos = U32(end + 16);
        for (var n = 0; n < count && pos + 46 <= _data.Length && U32(pos) == CenSig; n++)
        {
            long crc = U32(pos + 16), csize = U32(pos + 20), size = U32(pos + 24);
            int nlen = U16(pos + 28), elen = U16(pos + 30), clen = U16(pos + 32);
            long offset = U32(pos + 42);
            _central[offset] = (csize, size, crc);
            pos += 46 + nlen + elen + clen;
        }
        return _central;
    }

    private static long DosToJavaTime(long dtime)
    {
        var year = (int)(((dtime >> 25) & 0x7f) + 1980);
        var month = (int)((dtime >> 21) & 0x0f);
        var day = (int)((dtime >> 16) & 0x1f);
        var hour = (int)((dtime >> 11) & 0x1f);
        var minute = (int)((dtime >> 5) & 0x3f);
        var second = (int)((dtime << 1) & 0x3e);
        DateTime local;
        if (month > 0 && month < 13 && day > 0 && hour < 24 && minute < 60 && second < 60
            && day <= DateTime.DaysInMonth(year, month))
        {
            local = new DateTime(year, month, day, hour, minute, second, DateTimeKind.Unspecified);
        }
        else
        {
            // As Java's overflowDosToJavaTime: add the fields to the start of the year.
            local = new DateTime(year, 1, 1, 0, 0, 0, DateTimeKind.Unspecified)
                .AddMonths(month - 1).AddDays(day - 1).AddHours(hour).AddMinutes(minute).AddSeconds(second);
        }
        // DOS times are in the local time zone, as in Java.
        var offset = TimeZoneInfo.Local.GetUtcOffset(local);
        return (long)(local - offset - new DateTime(1970, 1, 1)).TotalMilliseconds;
    }

    private static long FloorDiv(long a, long b) => a >= 0 ? a / b : -((-a + b - 1) / b);

    private static byte[] LittleEndian(byte[] b, int offset, int length)
    {
        var result = new byte[length];
        Array.Copy(b, offset, result, 0, length);
        if (!BitConverter.IsLittleEndian)
        {
            Array.Reverse(result);
        }
        return result;
    }

    private int U16(long p) => _data[p] | (_data[p + 1] << 8);

    private uint U32(long p) => (uint)(_data[p] | (_data[p + 1] << 8) | (_data[p + 2] << 16) | (_data[p + 3] << 24));

    private static readonly uint[] CrcTable = MakeCrcTable();

    private static uint[] MakeCrcTable()
    {
        var table = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            var c = n;
            for (var k = 0; k < 8; k++)
            {
                c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1;
            }
            table[n] = c;
        }
        return table;
    }

    private static long Crc32(byte[] bytes)
    {
        var c = 0xFFFFFFFF;
        foreach (var b in bytes)
        {
            c = CrcTable[(c ^ b) & 0xFF] ^ (c >> 8);
        }
        return c ^ 0xFFFFFFFF;
    }
}
