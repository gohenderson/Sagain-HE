// Ported from net/sf/saxon/expr/sort/CaseFirstCollator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Lib;
using Sagain.Regex.CharClass;
using Sagain.Str;
using Sagain.Trans;

namespace Sagain.Expr.Sort;

/// <summary>
/// A collation that puts upper-case letters before lower-case ones, or the reverse, among
/// strings that a base collation finds equal.
/// </summary>
internal sealed class CaseFirstCollator : IStringCollator
{
    private static readonly Categories.Category Letters = Categories.GetCategory("L")!;
    private static readonly Categories.Category UpperCase = Categories.GetCategory("Lu")!;
    private static readonly Categories.Category LowerCase = Categories.GetCategory("Ll")!;

    private readonly IStringCollator _baseCollator;
    private readonly bool _upperFirst;

    /// <summary>The collation over a base collation.</summary>
    /// <param name="baseCollator">The base collation, which should ignore case.</param>
    /// <param name="upperFirst">True for upper case first, false for lower case first.</param>
    /// <param name="collationUri">The collation URI.</param>
    public CaseFirstCollator(IStringCollator baseCollator, bool upperFirst, string collationUri)
    {
        _baseCollator = baseCollator ?? throw new ArgumentNullException(nameof(baseCollator));
        _upperFirst = upperFirst;
        CollationUri = collationUri ?? throw new ArgumentNullException(nameof(collationUri));
    }

    /// <summary>A case-ordered collation over a base collation.</summary>
    /// <param name="uri">The collation URI.</param>
    /// <param name="stringCollator">The base collation.</param>
    /// <param name="caseOrder"><c>lower-first</c> or <c>upper-first</c>.</param>
    /// <exception cref="XPathException">The case order is something else.</exception>
    public static IStringCollator MakeCaseOrderedCollator(string uri, IStringCollator stringCollator, string caseOrder) =>
        caseOrder switch
        {
            "lower-first" => new CaseFirstCollator(stringCollator, false, uri),
            "upper-first" => new CaseFirstCollator(stringCollator, true, uri),
            _ => throw new XPathException("case-order must be lower-first, upper-first, or #default"),
        };

    /// <inheritdoc/>
    public string CollationUri { get; }

    /// <inheritdoc/>
    public int CompareStrings(UnicodeString o1, UnicodeString o2)
    {
        if (o1 is null)
        {
            throw new ArgumentNullException(nameof(o1));
        }
        if (o2 is null)
        {
            throw new ArgumentNullException(nameof(o2));
        }
        var a = o1.Tidy();
        var b = o2.Tidy();
        var diff = _baseCollator.CompareStrings(a, b);
        if (diff != 0)
        {
            return diff;
        }
        // This is doing a character-by-character comparison, which isn't really right.
        // There might be a sequence of letters constituting a single collation unit.
        long i = 0;
        long j = 0;
        while (true)
        {
            // Skip characters that are equal in the two strings
            while (i < a.Length && j < b.Length && a.CodePointAt(i) == b.CodePointAt(j))
            {
                i++;
                j++;
            }
            // Skip non-letters in each string
            while (i < a.Length && !Letters.Test(a.CodePointAt(i)))
            {
                i++;
            }
            while (j < b.Length && !Letters.Test(b.CodePointAt(j)))
            {
                j++;
            }
            // If we've got to the end of either string, treat the strings as equal
            if (i >= a.Length || j >= b.Length)
            {
                return 0;
            }
            // If one of the characters is upper/lower case and the other isn't, the issue is decided
            var aFirst = _upperFirst ? UpperCase.Test(a.CodePointAt(i++)) : LowerCase.Test(a.CodePointAt(i++));
            var bFirst = _upperFirst ? UpperCase.Test(b.CodePointAt(j++)) : LowerCase.Test(b.CodePointAt(j++));
            if (aFirst && !bFirst)
            {
                return -1;
            }
            if (bFirst && !aFirst)
            {
                return +1;
            }
        }
    }

    /// <inheritdoc/>
    public bool ComparesEqual(UnicodeString s1, UnicodeString s2) => CompareStrings(s1, s2) == 0;

    /// <inheritdoc/>
    public bool IsEqualToEmpty(UnicodeString s1) => ComparesEqual(s1, EmptyUnicodeString.Instance);

    /// <inheritdoc/>
    public IAtomicMatchKey GetCollationKey(UnicodeString s) => _baseCollator.GetCollationKey(s);
}
