// Ported from net/sf/saxon/style/PackageVersionRanges.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.



using System.Text;
using System.Text.RegularExpressions;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Value;
using NetRegex = System.Text.RegularExpressions.Regex;

namespace Sagain.Style;

/// <summary>
/// The package versions that <c>xsl:use-package</c> accepts: <c>*</c>, or a comma-separated
/// list of versions, version prefixes (<c>1.*</c>), open ranges (<c>1.2+</c>, <c>to 2</c>) and
/// ranges (<c>1 to 2.*</c>).
/// </summary>
internal sealed class PackageVersionRanges
{
    private static readonly NetRegex ToStart = new("^to\\s.*$", RegexOptions.CultureInvariant);
    private static readonly NetRegex ToMiddle = new("^.*\\s?to\\s+.*$", RegexOptions.CultureInvariant);
    private static readonly NetRegex ToSeparator = new("\\s*to\\s+", RegexOptions.CultureInvariant);
    private static readonly NetRegex CommaSeparator = new("\\s?,\\s?", RegexOptions.CultureInvariant);

    private readonly List<PackageVersionRange> _ranges = [];

    private sealed class PackageVersionRange
    {
        private readonly string _display;
        private readonly PackageVersion? _low;
        private readonly PackageVersion? _high;
        private readonly bool _all;
        private readonly bool _prefix;

        public PackageVersionRange(string s)
        {
            _display = s;
            if (s.EndsWith("+", StringComparison.Ordinal))
            {
                _low = new PackageVersion(s.Replace("+", ""));
                _high = PackageVersion.MaxValue;
            }
            else if (ToStart.IsMatch(s))
            {
                _low = PackageVersion.Zero;
                var end = s.Substring(3);
                if (end.EndsWith(".*", StringComparison.Ordinal))
                {
                    _high = new PackageVersion(end.Substring(0, end.Length - 2));
                    _prefix = true;
                }
                else
                {
                    _high = new PackageVersion(end);
                }
            }
            else if (ToMiddle.IsMatch(s))
            {
                var range = JavaSplit(ToSeparator, s);
                if (range.Count > 2)
                {
                    throw new XPathException("Invalid version range:" + s, "XTSE0020");
                }
                _low = new PackageVersion(range[0]);
                var end = range[1];
                if (end.EndsWith(".*", StringComparison.Ordinal))
                {
                    _high = new PackageVersion(end.Substring(0, end.Length - 2));
                    _prefix = true;
                }
                else
                {
                    _high = new PackageVersion(end);
                }
            }
            else if (s.EndsWith(".*", StringComparison.Ordinal))
            {
                _prefix = true;
                _low = new PackageVersion(s.Substring(0, s.Length - 2));
            }
            else
            {
                _low = new PackageVersion(s);
                _high = _low;
            }
        }

        public PackageVersionRange()
        {
            _display = "*";
            _all = true;
        }

        public bool Contains(PackageVersion v)
        {
            if (_all)
            {
                return true;
            }
            if (_prefix)
            {
                return _high is not null
                    ? _low!.CompareTo(v) <= 0 && (v.CompareTo(_high) <= 0 || _high.IsPrefix(v))
                    : _low!.IsPrefix(v);
            }
            return _low!.CompareTo(v) <= 0 && v.CompareTo(_high) <= 0;
        }

        public override string ToString() => _display;
    }

    // Java's String.split: trailing empty strings are dropped.
    private static List<string> JavaSplit(NetRegex separator, string s)
    {
        var parts = new List<string>(separator.Split(s));
        while (parts.Count > 1 && parts[parts.Count - 1].Length == 0)
        {
            parts.RemoveAt(parts.Count - 1);
        }
        return parts;
    }

    /// <summary>Parses the ranges.</summary>
    /// <param name="s">The <c>package-version</c> attribute of <c>xsl:use-package</c>.</param>
    /// <exception cref="XPathException">A version isn't valid (XTSE0020).</exception>
    public PackageVersionRanges(string s)
    {
        var trimmed = Whitespace.CollapseWhitespace(StringView.Of(s ?? throw new ArgumentNullException(nameof(s)))).ToString();
        if (trimmed == "*")
        {
            _ranges.Add(new PackageVersionRange());
        }
        else
        {
            foreach (var p in JavaSplit(CommaSeparator, trimmed))
            {
                _ranges.Add(new PackageVersionRange(p));
            }
        }
    }

    /// <summary>Whether a version is in one of the ranges.</summary>
    /// <param name="version">The version.</param>
    public bool Contains(PackageVersion version)
    {
        foreach (var r in _ranges)
        {
            if (r.Contains(version))
            {
                return true;
            }
        }
        return false;
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        if (_ranges.Count == 1)
        {
            return _ranges[0].ToString();
        }
        var buffer = new StringBuilder(256);
        foreach (var r in _ranges)
        {
            buffer.Append(r).Append(',');
        }
        buffer.Length--;
        return buffer.ToString();
    }
}
