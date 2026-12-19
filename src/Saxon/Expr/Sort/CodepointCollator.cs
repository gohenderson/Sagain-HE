// Ported from net/sf/saxon/expr/sort/CodepointCollator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Lib;
using Sagain.Str;

namespace Sagain.Expr.Sort;

/// <summary>The Unicode codepoint collation: strings compare by their code points.</summary>
internal sealed class CodepointCollator : ISubstringMatcher
{
    private CodepointCollator()
    {
    }

    /// <summary>The one instance (Java <c>getInstance()</c>).</summary>
    public static CodepointCollator Instance { get; } = new();

    /// <inheritdoc/>
    public string CollationUri => NamespaceConstant.CodepointCollationUri;

    /// <inheritdoc/>
    public int CompareStrings(UnicodeString o1, UnicodeString o2)
    {
        if (o1 is null)
        {
            throw new ArgumentNullException(nameof(o1));
        }
        return o1.CompareTo(o2);
    }

    /// <inheritdoc/>
    public bool ComparesEqual(UnicodeString s1, UnicodeString s2)
    {
        if (s1 is null)
        {
            throw new ArgumentNullException(nameof(s1));
        }
        return s1.Equals(s2);
    }

    /// <inheritdoc/>
    public bool Contains(UnicodeString s1, UnicodeString s2)
    {
        if (s1 is null)
        {
            throw new ArgumentNullException(nameof(s1));
        }
        return s1.IndexOf(s2, 0) >= 0;
    }

    /// <inheritdoc/>
    public bool EndsWith(UnicodeString s1, UnicodeString s2)
    {
        if (s1 is null)
        {
            throw new ArgumentNullException(nameof(s1));
        }
        if (s2 is null)
        {
            throw new ArgumentNullException(nameof(s2));
        }
        if (s2.Length > s1.Length)
        {
            return false;
        }
        return s1.HasSubstring(s2, s1.Length - s2.Length);
    }

    /// <inheritdoc/>
    public bool StartsWith(UnicodeString s1, UnicodeString s2)
    {
        if (s1 is null)
        {
            throw new ArgumentNullException(nameof(s1));
        }
        return s1.HasSubstring(s2, 0);
    }

    /// <inheritdoc/>
    public UnicodeString SubstringAfter(UnicodeString s1, UnicodeString s2)
    {
        if (s1 is null)
        {
            throw new ArgumentNullException(nameof(s1));
        }
        if (s2 is null)
        {
            throw new ArgumentNullException(nameof(s2));
        }
        var i = s1.IndexOf(s2, 0);
        return i < 0 ? EmptyUnicodeString.Instance : s1.Substring(i + s2.Length);
    }

    /// <inheritdoc/>
    public UnicodeString SubstringBefore(UnicodeString s1, UnicodeString s2)
    {
        if (s1 is null)
        {
            throw new ArgumentNullException(nameof(s1));
        }
        var j = s1.IndexOf(s2, 0);
        return j < 0 ? EmptyUnicodeString.Instance : s1.Prefix(j);
    }

    /// <inheritdoc/>
    public IAtomicMatchKey GetCollationKey(UnicodeString s) => s;

    /// <inheritdoc/>
    public bool IsEqualToEmpty(UnicodeString s1)
    {
        if (s1 is null)
        {
            throw new ArgumentNullException(nameof(s1));
        }
        return s1.IsEmpty;
    }
}
