// Ported from net/sf/saxon/tree/iter/TextLinesIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using System.Text;
using Sagain.Api;
using Sagain.Functions;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Tree.Iter;

/// <summary>
/// An iterator over the lines of a text, as strings without their line endings (a line ends
/// at LF, CR or CR LF), checking that each character is allowed in XML.
/// </summary>
/// <remarks>
/// The Java registers a cleanup action with the configuration to close the reader; here the
/// reader is closed at the end, on an error, or when the iterator is disposed.
/// </remarks>
internal abstract class TextLinesIterator : ISequenceIterator
{
    private StringValue? _current;
    private int _position;

    /// <summary>The text.</summary>
    protected TextReader? Reader { get; set; }

    /// <summary>Which characters are allowed.</summary>
    protected Func<int, bool> Checker { get; set; } = _ => true;

    /// <summary>Whether a character that isn't allowed becomes U+FFFD.</summary>
    protected bool Fallback { get; set; }

    /// <summary>Where the call is, for errors, or null.</summary>
    protected ILocation? Location { get; set; }

    /// <summary>The text's URI, for errors.</summary>
    protected string? Uri { get; set; }

    /// <inheritdoc/>
    public IItem? Next()
    {
        if (_position < 0)
        {
            Dispose();
            return null;
        }
        try
        {
            var s = Reader!.ReadLine();
            if (s is null)
            {
                _current = null;
                _position = -1;
                Dispose();
                return null;
            }
            if (_position == 0 && s.Length > 0 && s[0] == '﻿')
            {
                s = s.Substring(1);
            }
            s = CheckLine(Checker, s);
            _current = new StringValue(s);
            _position++;
            return _current;
        }
        catch (Exception err) when (err is IOException or DecoderFallbackException)
        {
            Dispose();
            var e = HandleIOError(Uri, err);
            if (Location is not null)
            {
                e = e.WithLocation(Location);
            }
            throw e;
        }
    }

    /// <summary>The error for a failure to read the text.</summary>
    /// <param name="uri">The text's URI.</param>
    /// <param name="err">The failure.</param>
    protected virtual XPathException HandleIOError(string? uri, Exception err) =>
        UnparsedTextFunction.HandleIOError(uri, err);

    /// <inheritdoc/>
    public void Dispose()
    {
        Reader?.Dispose();
        GC.SuppressFinalize(this);
    }

    private string CheckLine(Func<int, bool> checker, string buffer)
    {
        var fixup = false;
        for (var c = 0; c < buffer.Length;)
        {
            int ch32 = buffer[c++];
            if (char.IsHighSurrogate((char)ch32) && c < buffer.Length)
            {
                ch32 = char.ConvertToUtf32((char)ch32, buffer[c++]);
            }
            if (!checker(ch32))
            {
                if (Fallback)
                {
                    fixup = true;
                    break;
                }
                // As in the Java, the line is the number of lines before this one, and the
                // column one more than the character's
                throw new XPathException("The unparsed-text file contains a character that is illegal in XML (line=" +
                    _position.ToString(CultureInfo.InvariantCulture) + " column=" +
                    (c + 1).ToString(CultureInfo.InvariantCulture) + " value=hex " +
                    ch32.ToString("x", CultureInfo.InvariantCulture) + ')')
                    .WithErrorCode("FOUT1190")
                    .WithLocation(Location);
            }
        }
        if (fixup)
        {
            var chars = buffer.ToCharArray();
            for (var c = 0; c < chars.Length;)
            {
                int ch32 = buffer[c++];
                if (char.IsHighSurrogate((char)ch32) && c < buffer.Length)
                {
                    ch32 = char.ConvertToUtf32((char)ch32, buffer[c++]);
                }
                if (!checker(ch32))
                {
                    chars[c - 1] = '�';
                }
            }
            return new string(chars);
        }
        return buffer;
    }
}
