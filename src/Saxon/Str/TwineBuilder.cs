// Ported from net/sf/saxon/str/TwineBuilder.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Serialize.CharCode;

namespace Sagain.Str;

/// <summary>
/// Builds a string one code point at a time: simpler and faster than
/// <see cref="UnicodeBuilder"/> for small strings, especially all-Latin-1 ones. It starts with
/// one byte per code point and widens to 16 or 24 bits when it meets a wider code point.
/// </summary>
/// <remarks>
/// Widening makes a new builder, so always carry on with the builder that
/// <see cref="Append(int)"/> returns.
/// </remarks>
internal abstract class TwineBuilder
{
    /// <summary>A builder for a string of about <paramref name="initialSize"/> code points.</summary>
    public static TwineBuilder Make(int initialSize) => new T8(Math.Max(initialSize, 2));

    /// <summary>Appends a code point, returning the builder to use from now on (often, but not always, this one).</summary>
    public abstract TwineBuilder Append(int codePoint);

    /// <summary>Appends a .NET string, which may hold surrogate pairs; returns the builder to use from now on.</summary>
    public TwineBuilder Append(string chars)
    {
        if (chars is null)
        {
            throw new ArgumentNullException(nameof(chars));
        }
        var tb = this;
        for (var i = 0; i < chars.Length; i++)
        {
            var c = chars[i];
            tb = Utf16CharacterSet.IsHighSurrogate(c)
                ? tb.Append(Utf16CharacterSet.CombinePair(c, chars[++i]))
                : tb.Append(c);
        }
        return tb;
    }

    /// <summary>Appends a string's code points; returns the builder to use from now on.</summary>
    public virtual TwineBuilder Append(UnicodeString chars)
    {
        if (chars is null)
        {
            throw new ArgumentNullException(nameof(chars));
        }
        var tb = this;
        foreach (var cp in chars.CodePoints())
        {
            tb = tb.Append(cp);
        }
        return tb;
    }

    /// <summary>The number of code points so far.</summary>
    public abstract int Length { get; }

    /// <summary>Whether nothing has been appended.</summary>
    public bool IsEmpty => Length == 0;

    /// <summary>The string built.</summary>
    public abstract UnicodeString ToUnicodeString();

    /// <summary>The string built, as a .NET string.</summary>
    public sealed override string ToString() => ToUnicodeString().ToString();

    // Code points up to 255, a byte each.
    private sealed class T8(int initialSize) : TwineBuilder
    {
        private byte[] _buffer = new byte[initialSize];
        private int _used;

        public override TwineBuilder Append(int codePoint)
        {
            if (codePoint < 256)
            {
                if (_used == _buffer.Length)
                {
                    Array.Resize(ref _buffer, _used * 2);
                }
                _buffer[_used++] = (byte)codePoint;
                return this;
            }
            if (codePoint < 65536)
            {
                var buffer16 = new char[Math.Max(_used * 2, _buffer.Length)];
                StringTool.Copy8To16(_buffer, 0, buffer16, 0, _used);
                return new T16(buffer16, _used).Append(codePoint);
            }
            var buffer24 = new byte[Math.Max(_used * 6, _buffer.Length * 3)];
            StringTool.Copy8To24(_buffer, 0, buffer24, 0, _used);
            return new T24(buffer24, _used).Append(codePoint);
        }

        public override TwineBuilder Append(UnicodeString chars)
        {
            if (chars is Twine8 t8)
            {
                // Copy all the bytes at once.
                var len = t8.Length32;
                if (_used + len > _buffer.Length)
                {
                    Array.Resize(ref _buffer, Math.Max(_used * 2, _used + len));
                }
                t8.Bytes.CopyTo(_buffer.AsSpan(_used));
                _used += len;
                return this;
            }
            return base.Append(chars);
        }

        public override int Length => _used;

        public override UnicodeString ToUnicodeString() => _used switch
        {
            0 => EmptyUnicodeString.Instance,
            1 => new UnicodeChar(_buffer[0]),
            _ => new Twine8(_buffer, 0, _used),
        };
    }

    // Code points up to 65535, a char each.
    private sealed class T16(char[] buffer, int used) : TwineBuilder
    {
        private char[] _buffer = buffer;
        private int _used = used;

        public override TwineBuilder Append(int codePoint)
        {
            if (codePoint < 65536)
            {
                if (_used == _buffer.Length)
                {
                    Array.Resize(ref _buffer, _used * 2);
                }
                _buffer[_used++] = (char)codePoint;
                return this;
            }
            var buffer24 = new byte[Math.Max(_used * 6, _buffer.Length)];
            StringTool.Copy16To24(_buffer, 0, buffer24, 0, _used);
            return new T24(buffer24, _used).Append(codePoint);
        }

        public override int Length => _used;

        public override UnicodeString ToUnicodeString() => _used switch
        {
            0 => EmptyUnicodeString.Instance,
            1 => new UnicodeChar(_buffer[0]),
            _ => new Twine16(_buffer, 0, _used),
        };
    }

    // Any code point, three bytes each.
    private sealed class T24(byte[] buffer, int codePointsUsed) : TwineBuilder
    {
        private byte[] _buffer = buffer;
        private int _used = codePointsUsed * 3; // bytes used: three per code point

        public override TwineBuilder Append(int codePoint)
        {
            if (_used + 3 > _buffer.Length)
            {
                Array.Resize(ref _buffer, _used * 2);
            }
            _buffer[_used++] = (byte)((codePoint >> 16) & 0xff);
            _buffer[_used++] = (byte)((codePoint >> 8) & 0xff);
            _buffer[_used++] = (byte)(codePoint & 0xff);
            return this;
        }

        public override int Length => _used / 3;

        public override UnicodeString ToUnicodeString() => new Twine24(_buffer.AsSpan(0, _used).ToArray());
    }
}
