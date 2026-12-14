// Ported from net/sf/saxon/style/PackageVersion.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.



using System.Globalization;
using System.Text;
using Saxon.Om;
using Saxon.Trans;

namespace Saxon.Style;

/// <summary>
/// A package version: dot-separated non-negative integers (trailing zeros dropped), with an
/// optional suffix after a hyphen, which must be an NCName.
/// </summary>
public sealed class PackageVersion : IComparable<PackageVersion>, IEquatable<PackageVersion>
{
    private readonly List<int> _parts;

    /// <summary>Version 0.</summary>
    public static PackageVersion Zero { get; } = new([0]);

    /// <summary>Version 1.</summary>
    public static PackageVersion One { get; } = new([1]);

    /// <summary>The highest version.</summary>
    public static PackageVersion MaxValue { get; } = new([int.MaxValue]);

    /// <summary>Makes a version from its numbers.</summary>
    /// <param name="values">The numbers.</param>
    public PackageVersion(int[] values)
    {
        if (values is null)
        {
            throw new ArgumentNullException(nameof(values));
        }
        _parts = new List<int>(values);
        TrimTrailingZeroes();
    }

    /// <summary>Parses a version.</summary>
    /// <param name="s">The version, such as <c>1.2.3-beta</c>.</param>
    /// <exception cref="XPathException">The version isn't valid (XTSE0020).</exception>
    public PackageVersion(string s)
    {
        if (s is null)
        {
            throw new ArgumentNullException(nameof(s));
        }
        _parts = [];
        var original = s;
        var hyphen = s.IndexOf('-');
        if (hyphen >= 0)
        {
            Suffix = s.Substring(hyphen + 1);
            if (!NameChecker.IsValidNCName(Suffix))
            {
                throw new XPathException("Illegal NCName as package-version NamePart: " + original, "XTSE0020");
            }
            s = s.Substring(0, hyphen);
        }
        if (s.Length == 0)
        {
            throw new XPathException("No numeric component of package-version: " + original, "XTSE0020");
        }
        if (s.StartsWith(".", StringComparison.Ordinal))
        {
            throw new XPathException("The package-version cannot start with '.'", "XTSE0020");
        }
        if (s.EndsWith(".", StringComparison.Ordinal))
        {
            throw new XPathException("The package-version cannot end with '.'", "XTSE0020");
        }
        foreach (var p in s.Trim().Split('.'))
        {
            _parts.Add(ParseInteger(p));
        }
        TrimTrailingZeroes();
    }

    /// <summary>The numbers of the version, without trailing zeros.</summary>
    public IReadOnlyList<int> Parts => _parts;

    /// <summary>The suffix after the hyphen, or null.</summary>
    public string? Suffix { get; }

    private void TrimTrailingZeroes()
    {
        for (var i = _parts.Count - 1; i > 0; i--)
        {
            if (_parts[i] != 0)
            {
                return;
            }
            _parts.RemoveAt(i);
        }
    }

    /// <summary>Parses one number of a version, as Java's <c>Integer.parseInt</c> does.</summary>
    /// <param name="s">The number.</param>
    /// <exception cref="XPathException">It isn't an integer (XTSE0020).</exception>
    public static int ParseInteger(string s)
    {
        if (int.TryParse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var value))
        {
            return value;
        }
        throw new XPathException("Error in package-version: For input string: \"" + s + "\"", "XTSE0020");
    }

    /// <inheritdoc/>
    public bool Equals(PackageVersion? other) =>
        other is not null && EqualParts(_parts, other._parts) && string.Equals(Suffix, other.Suffix, StringComparison.Ordinal);

    // The Java's List.equals.
    private static bool EqualParts(List<int> a, List<int> b)
    {
        if (a.Count != b.Count)
        {
            return false;
        }
        for (var i = 0; i < a.Count; i++)
        {
            if (a[i] != b[i])
            {
                return false;
            }
        }
        return true;
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as PackageVersion);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var h = 772211;
        foreach (var p in _parts)
        {
            h = (h << 3) ^ p;
        }
        if (Suffix is not null)
        {
            h = (h << 3) ^ StringComparer.Ordinal.GetHashCode(Suffix);
        }
        return h;
    }

    /// <summary>Whether the numbers are the same, whatever the suffixes.</summary>
    /// <param name="other">The other version.</param>
    public bool EqualsIgnoringSuffix(PackageVersion other) =>
        EqualParts(_parts, (other ?? throw new ArgumentNullException(nameof(other)))._parts);

    /// <inheritdoc/>
    /// <remarks>A version with a suffix comes before the same version without one.</remarks>
    public int CompareTo(PackageVersion? other)
    {
        if (other is null)
        {
            return 1;
        }
        var p = other._parts;
        var extent = _parts.Count - p.Count;
        var len = Math.Min(_parts.Count, p.Count);
        for (var i = 0; i < len; i++)
        {
            var comp = _parts[i].CompareTo(p[i]);
            if (comp != 0)
            {
                return comp;
            }
        }
        if (extent == 0)
        {
            if (Suffix is not null)
            {
                return other.Suffix is null ? -1 : string.CompareOrdinal(Suffix, other.Suffix);
            }
            if (other.Suffix is not null)
            {
                return +1;
            }
        }
        return extent;
    }

    /// <summary>Whether two versions are equal.</summary>
    public static bool operator ==(PackageVersion? left, PackageVersion? right) =>
        left is null ? right is null : left.Equals(right);

    /// <summary>Whether two versions differ.</summary>
    public static bool operator !=(PackageVersion? left, PackageVersion? right) => !(left == right);

    /// <summary>Whether one version comes before another.</summary>
    public static bool operator <(PackageVersion left, PackageVersion right) =>
        (left ?? throw new ArgumentNullException(nameof(left))).CompareTo(right) < 0;

    /// <summary>Whether one version comes before another or is the same.</summary>
    public static bool operator <=(PackageVersion left, PackageVersion right) =>
        (left ?? throw new ArgumentNullException(nameof(left))).CompareTo(right) <= 0;

    /// <summary>Whether one version comes after another.</summary>
    public static bool operator >(PackageVersion left, PackageVersion right) =>
        (left ?? throw new ArgumentNullException(nameof(left))).CompareTo(right) > 0;

    /// <summary>Whether one version comes after another or is the same.</summary>
    public static bool operator >=(PackageVersion left, PackageVersion right) =>
        (left ?? throw new ArgumentNullException(nameof(left))).CompareTo(right) >= 0;

    /// <inheritdoc/>
    public override string ToString()
    {
        var result = new StringBuilder();
        foreach (var i in _parts)
        {
            result.Append('.').Append(i.ToString(CultureInfo.InvariantCulture));
        }
        if (_parts.Count > 0)
        {
            result.Remove(0, 1);
        }
        if (Suffix is not null)
        {
            result.Append('-').Append(Suffix);
        }
        return result.ToString();
    }

    /// <summary>Whether this version's numbers start another version's.</summary>
    /// <param name="v">The other version.</param>
    public bool IsPrefix(PackageVersion v)
    {
        if (v is null)
        {
            throw new ArgumentNullException(nameof(v));
        }
        if (v._parts.Count >= _parts.Count)
        {
            for (var i = 0; i < _parts.Count; i++)
            {
                if (_parts[i] != v._parts[i])
                {
                    return false;
                }
            }
            return true;
        }
        return false;
    }
}
