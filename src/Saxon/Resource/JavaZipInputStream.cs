// New in the port: a reader of ZIP files that behaves as java.util.zip.ZipInputStream does for
// Saxon's JarCollection: it reads the entries in file order from their local headers, and gives
// each entry's name, sizes, CRC, method, local extra field and time as java.util.zip.ZipEntry does.
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.IO.Compression;
using System.Text;

namespace Sagain.Resource;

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

/// <summary>A corrupt ZIP file (Java <c>java.util.zip.ZipException</c>).</summary>
internal sealed class ZipException : IOException
{
    /// <summary>An error with a message.</summary>
    public ZipException(string message)
        : base(message)
    {
    }

    /// <summary>An error with a message, caused by another exception.</summary>
    public ZipException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>Reads the entries of a ZIP file in order (Java <c>ZipInputStream</c>), from a seekable
/// stream, holding no more than one entry's content in memory at a time.</summary>
internal sealed class JavaZipInputStream : IDisposable
{
    private const uint LocSig = 0x04034b50;
    private const uint ExtSig = 0x08074b50;
    private const uint CenSig = 0x02014b50;
    private const uint EndSig = 0x06054b50;
    private const uint Zip64EndSig = 0x06064b50;
    private const uint Zip64LocatorSig = 0x07064b50;
    private const int BufferSize = 81920;

    private readonly Stream _stream;
    private readonly long _length;
    private readonly byte[] _header = new byte[56];
    private long _pos;
    private JavaZipEntry? _current;
    private bool _currentRead;
    private Dictionary<long, (long CompressedSize, long Size, long Crc)>? _central;

    /// <summary>Reads a ZIP file from a seekable stream, which it disposes of when it's disposed of.</summary>
    /// <param name="stream">The file, readable and seekable, at any position.</param>
    public JavaZipInputStream(Stream stream)
    {
        _stream = stream ?? throw new ArgumentNullException(nameof(stream));
        if (!stream.CanSeek)
        {
            throw new ArgumentException("The stream must be seekable", nameof(stream));
        }
        _length = stream.Length;
    }

    /// <summary>Reads a ZIP file, which it disposes of when it's disposed of. A stream that can't
    /// seek (such as the content of an entry of another ZIP file) is first copied to a temporary
    /// file, which is deleted when this is disposed of.</summary>
    /// <param name="stream">The file.</param>
    /// <exception cref="IOException">The stream can't be read or the temporary file can't be written.</exception>
    public static JavaZipInputStream Open(Stream stream)
    {
        if (stream is null)
        {
            throw new ArgumentNullException(nameof(stream));
        }
        if (stream.CanSeek)
        {
            return new JavaZipInputStream(stream);
        }
        using (stream)
        {
            var temp = CreateTemporaryFile();
            try
            {
                stream.CopyTo(temp, BufferSize);
                return new JavaZipInputStream(temp);
            }
            catch
            {
                temp.Dispose();
                throw;
            }
        }
    }

    /// <summary>A new empty temporary file, open for reading and writing, which is deleted when
    /// it's closed.</summary>
    /// <exception cref="IOException">It can't be made.</exception>
    public static FileStream CreateTemporaryFile()
    {
        var path = Path.Combine(Path.GetTempPath(), "sagain-zip-" + Path.GetRandomFileName());
        try
        {
            return new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 4096,
                FileOptions.DeleteOnClose);
        }
        catch (UnauthorizedAccessException e)
        {
            throw new IOException(path + " (" + e.Message + ")", e);
        }
    }

    /// <summary>An error of the reader as Java's <c>toString()</c> gives it, with the class name
    /// of the Java exception (as an <c>XPathException</c> made from it has for its message).</summary>
    /// <param name="e">The error.</param>
    public static string JavaToString(IOException e) =>
        (e switch
        {
            ZipException => "java.util.zip.ZipException",
            EndOfStreamException => "java.io.EOFException",
            FileNotFoundException => "java.io.FileNotFoundException",
            _ => "java.io.IOException",
        }) + ": " + e.Message;

    /// <summary>The stream the file is read from (for tests).</summary>
    internal Stream BaseStream => _stream;

    /// <summary>Closes the stream (and so deletes a temporary file).</summary>
    public void Dispose() => _stream.Dispose();

    /// <summary>The next entry, or null at the end (Java <c>getNextEntry()</c>), skipping the
    /// content of the current entry if it hasn't been read.</summary>
    /// <exception cref="IOException">The file is corrupt.</exception>
    public JavaZipEntry? GetNextEntry()
    {
        if (_current is not null && !_currentRead)
        {
            CopyContentTo(Stream.Null);
        }
        _current = null;
        var h = _header;
        if (_pos + 30 > _length)
        {
            return null;
        }
        ReadFully(_pos, h, 30);
        if (U32(h, 0) != LocSig)
        {
            return null;
        }
        var e = new JavaZipEntry
        {
            HeaderOffset = _pos,
            Flag = U16(h, 6),
            Method = U16(h, 8),
        };
        long dosTime = U32(h, 10);
        var nameLength = U16(h, 26);
        var extraLength = U16(h, 28);
        if (_pos + 30 + nameLength + extraLength > _length)
        {
            throw new EndOfStreamException("Unexpected end of ZLIB input stream");
        }
        if ((e.Flag & 8) == 8)
        {
            if (e.Method != 8)
            {
                throw new ZipException("only DEFLATED entries can have EXT descriptor");
            }
        }
        else
        {
            e.Crc = U32(h, 14);
            e.CompressedSize = U32(h, 18);
            e.Size = U32(h, 22);
        }
        var nameAndExtra = new byte[nameLength + extraLength];
        ReadFully(_pos + 30, nameAndExtra, nameAndExtra.Length);
        e.Name = Encoding.UTF8.GetString(nameAndExtra, 0, nameLength);
        if (extraLength > 0)
        {
            var extra = new byte[extraLength];
            Array.Copy(nameAndExtra, nameLength, extra, 0, extraLength);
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
        // The content is written straight into an array of the size the header gives, if it's
        // one a deflated entry of its compressed size could have (so a corrupt header can't
        // make it allocate much more), and copied only if it turns out to have another size.
        long expected = e.Size, compressed = e.CompressedSize;
        if ((e.Flag & 8) == 8)
        {
            Central().TryGetValue(e.HeaderOffset, out var c);
            (compressed, expected, _) = c;
        }
        var capacity = (int)Math.Max(0, Math.Min(expected, Math.Min(compressed * 1032L + 1024, int.MaxValue - 1024L)));
        using var output = new MemoryStream(capacity);
        CopyContentTo(output);
        return output.Length == output.Capacity ? output.GetBuffer() : output.ToArray();
    }

    /// <summary>Writes the whole content of the current entry to a stream, filling in its sizes
    /// and CRC if the local header left them out, and checking them.</summary>
    /// <param name="destination">Where the content goes.</param>
    /// <exception cref="IOException">The content is corrupt.</exception>
    public void CopyContentTo(Stream destination)
    {
        var e = _current ?? throw new InvalidOperationException("No current entry");
        _currentRead = true;
        long compressedSize = e.CompressedSize, size = e.Size, crc = e.Crc;
        if ((e.Flag & 8) == 8)
        {
            if (!Central().TryGetValue(e.HeaderOffset, out var c))
            {
                throw new ZipException("invalid EXT descriptor");
            }
            (compressedSize, size, crc) = c;
        }
        if (compressedSize < 0 || e.DataStart + compressedSize > _length)
        {
            throw new EndOfStreamException("Unexpected end of ZLIB input stream");
        }
        long written = 0;
        var actualCrc = 0xFFFFFFFF;
        var buffer = new byte[BufferSize];
        using (var window = new Window(_stream, e.DataStart, compressedSize))
        {
            Stream input = e.Method switch
            {
                0 => window,
                8 => new DeflateStream(window, CompressionMode.Decompress, leaveOpen: true),
                _ => throw new ZipException("invalid compression method"),
            };
            try
            {
                int n;
                while ((n = input.Read(buffer, 0, buffer.Length)) > 0)
                {
                    actualCrc = UpdateCrc(actualCrc, buffer, n);
                    written += n;
                    destination.Write(buffer, 0, n);
                }
            }
            catch (InvalidDataException ex)
            {
                throw new ZipException(ex.Message, ex);
            }
            finally
            {
                if (input != window)
                {
                    input.Dispose();
                }
            }
        }
        actualCrc ^= 0xFFFFFFFF;
        _pos = e.DataStart + compressedSize;
        if ((e.Flag & 8) == 8)
        {
            if (_pos + 4 <= _length)
            {
                ReadFully(_pos, _header, 4);
                if (U32(_header, 0) == ExtSig)
                {
                    _pos += 4;
                }
            }
            _pos += size >= 0xFFFFFFFFL || compressedSize >= 0xFFFFFFFFL ? 20 : 12;
            e.Crc = crc;
            e.CompressedSize = compressedSize;
            e.Size = size;
        }
        if (written != size)
        {
            throw new ZipException("invalid entry size (expected " + size + " but got " + written + " bytes)");
        }
        if (actualCrc != crc)
        {
            throw new ZipException("invalid entry CRC (expected 0x" + crc.ToString("x", System.Globalization.CultureInfo.InvariantCulture)
                + " but got 0x" + actualCrc.ToString("x", System.Globalization.CultureInfo.InvariantCulture) + ")");
        }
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

    // The sizes and CRCs of the entries, by the offset of their local headers, from the central
    // directory (with ZIP64's 64-bit counts, sizes and offsets). Java's ZipInputStream learns
    // where a deflated entry with a data descriptor ends from its Inflater; DeflateStream reads
    // ahead and doesn't say, so the port looks the entry up here instead.
    private Dictionary<long, (long, long, long)> Central()
    {
        if (_central is not null)
        {
            return _central;
        }
        _central = [];
        var tailLength = (int)Math.Min(_length, 22 + 65535);
        var tail = new byte[tailLength];
        ReadFully(_length - tailLength, tail, tailLength);
        var end = -1;
        for (var i = tailLength - 22; i >= 0; i--)
        {
            if (U32(tail, i) == EndSig)
            {
                end = i;
                break;
            }
        }
        if (end < 0)
        {
            return _central;
        }
        long count = U16(tail, end + 10);
        long pos = U32(tail, end + 16);
        if (end >= 20 && U32(tail, end - 20) == Zip64LocatorSig)
        {
            var zip64End = (long)U64(tail, end - 20 + 8);
            if (zip64End >= 0 && zip64End + 56 <= _length)
            {
                ReadFully(zip64End, _header, 56);
                if (U32(_header, 0) == Zip64EndSig)
                {
                    count = (long)U64(_header, 32);
                    pos = (long)U64(_header, 48);
                }
            }
        }
        var h = _header;
        for (long n = 0; n < count && pos >= 0 && pos + 46 <= _length; n++)
        {
            ReadFully(pos, h, 46);
            if (U32(h, 0) != CenSig)
            {
                break;
            }
            long crc = U32(h, 16), csize = U32(h, 20), size = U32(h, 24);
            int nlen = U16(h, 28), elen = U16(h, 30), clen = U16(h, 32);
            long offset = U32(h, 42);
            if ((csize == 0xFFFFFFFFL || size == 0xFFFFFFFFL || offset == 0xFFFFFFFFL) && elen > 0
                && pos + 46 + nlen + elen <= _length)
            {
                var extra = new byte[elen];
                ReadFully(pos + 46 + nlen, extra, elen);
                ReadZip64Central(extra, ref size, ref csize, ref offset);
            }
            _central[offset] = (csize, size, crc);
            pos += 46 + nlen + elen + clen;
        }
        return _central;
    }

    // The ZIP64 extended information of a central directory header: 64-bit values for those of
    // the size, compressed size and offset that are 0xFFFFFFFF, in that order.
    private static void ReadZip64Central(byte[] extra, ref long size, ref long csize, ref long offset)
    {
        var pos = 0;
        while (pos + 4 <= extra.Length)
        {
            int tag = U16(extra, pos), sz = U16(extra, pos + 2);
            pos += 4;
            if (pos + sz > extra.Length)
            {
                return;
            }
            if (tag == 0x0001)
            {
                var p = pos;
                var limit = pos + sz;
                if (size == 0xFFFFFFFFL && p + 8 <= limit)
                {
                    size = (long)U64(extra, p);
                    p += 8;
                }
                if (csize == 0xFFFFFFFFL && p + 8 <= limit)
                {
                    csize = (long)U64(extra, p);
                    p += 8;
                }
                if (offset == 0xFFFFFFFFL && p + 8 <= limit)
                {
                    offset = (long)U64(extra, p);
                }
                return;
            }
            pos += sz;
        }
    }

    // Reads exactly length bytes from the file at a position.
    private void ReadFully(long position, byte[] buffer, int length)
    {
        _stream.Position = position;
        var done = 0;
        while (done < length)
        {
            var n = _stream.Read(buffer, done, length - done);
            if (n <= 0)
            {
                throw new EndOfStreamException("Unexpected end of ZLIB input stream");
            }
            done += n;
        }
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

    private static int U16(byte[] b, int p) => b[p] | (b[p + 1] << 8);

    private static uint U32(byte[] b, int p) => (uint)(b[p] | (b[p + 1] << 8) | (b[p + 2] << 16) | (b[p + 3] << 24));

    private static ulong U64(byte[] b, int p) => U32(b, p) | ((ulong)U32(b, p + 4) << 32);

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

    private static uint UpdateCrc(uint c, byte[] bytes, int count)
    {
        for (var i = 0; i < count; i++)
        {
            c = CrcTable[(c ^ bytes[i]) & 0xFF] ^ (c >> 8);
        }
        return c;
    }

    // A read-only view of part of a seekable stream. It seeks before each read, so the stream
    // can be used for other reads in between.
    private sealed class Window(Stream stream, long start, long length) : Stream
    {
        private long _offset;

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => length;

        public override long Position
        {
            get => _offset;
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            var n = (int)Math.Min(count, length - _offset);
            if (n <= 0)
            {
                return 0;
            }
            stream.Position = start + _offset;
            n = stream.Read(buffer, offset, n);
            _offset += n;
            return n;
        }

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
