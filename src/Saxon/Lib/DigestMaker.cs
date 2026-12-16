// Ported from net/sf/saxon/lib/DigestMaker.java (Saxon-HE 13.1).
// Copyright (c) 2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Sagain.Lib;

/// <summary>
/// Builds a SHA-256 digest of a series of strings and integers, each as its UTF-8 bytes, and gives
/// it as 64 lower-case hexadecimal digits. SEF files carry one (<see cref="Event.CheckSumFilter"/>).
/// </summary>
internal sealed class DigestMaker
{
    // The bytes are kept and hashed once, when the digest is asked for.
    private readonly List<byte> _bytes = [];
    private string? _hexDigest;

    /// <summary>Adds an integer, as its decimal digits.</summary>
    /// <param name="value">The integer.</param>
    public void Update(int value) => Update(value.ToString(CultureInfo.InvariantCulture));

    /// <summary>Adds a string.</summary>
    /// <param name="value">The string.</param>
    public void Update(string value)
    {
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }
        if (_hexDigest is null)
        {
            _bytes.AddRange(Encoding.UTF8.GetBytes(value));
        }
    }

    /// <summary>The digest of everything added. As in the Java, it is fixed the first time it is
    /// asked for: anything added later doesn't change it.</summary>
    public string Digest
    {
        get
        {
            if (_hexDigest is null)
            {
#if NET
                var hash = SHA256.HashData(_bytes.ToArray());
#else
                using var sha = SHA256.Create();
                var hash = sha.ComputeHash(_bytes.ToArray());
#endif
                var sb = new StringBuilder(64);
                foreach (var b in hash)
                {
                    sb.Append(b.ToString("x2", CultureInfo.InvariantCulture));
                }
                _hexDigest = sb.ToString();
            }
            return _hexDigest;
        }
    }
}
