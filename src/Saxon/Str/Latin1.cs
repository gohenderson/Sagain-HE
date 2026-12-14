// Ported from net/sf/saxon/str/Latin1.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Str;

/// <summary>
/// A <see cref="Twine8"/> that also keeps the .NET string it was made from, so
/// <see cref="ToString"/> costs nothing.
/// </summary>
internal sealed class Latin1 : Twine8
{
    private readonly string _baseString;

    private Latin1(string baseString)
        : base(baseString)
    {
        _baseString = baseString;
    }

    /// <summary>A string of <paramref name="baseString"/>, whose characters must all be 255 or less.</summary>
    public static Latin1 Of(string baseString)
    {
        if (baseString is null)
        {
            throw new ArgumentNullException(nameof(baseString));
        }
        System.Diagnostics.Debug.Assert(IsLatin1(baseString), "Latin1 holds only characters up to 255");
        return new Latin1(baseString);
    }

    private static bool IsLatin1(string s)
    {
        foreach (var c in s)
        {
            if (c > 255)
            {
                return false;
            }
        }
        return true;
    }

    /// <inheritdoc/>
    protected override int CompareToCore(UnicodeString other) =>
        other is Latin1 l ? string.CompareOrdinal(_baseString, l._baseString) : base.CompareToCore(other);

    /// <inheritdoc/>
    protected override bool EqualsCore(UnicodeString other) =>
        other is Latin1 l ? _baseString == l._baseString : base.EqualsCore(other);

    /// <inheritdoc/>
    public override int GetHashCode() => base.GetHashCode();

    /// <inheritdoc/>
    public override string ToString() => _baseString;
}
