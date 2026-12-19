// Ported from net/sf/saxon/regex/charclass/Categories.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using System.Xml;
using Sagain.Z;
using XmlCharacterData = Sagain.Serialize.CharCode.XmlCharacterData;

namespace Sagain.Regex.CharClass;

/// <summary>
/// The Unicode general categories (<c>\p{Lu}</c> and so on) and the multi-character escapes
/// (<c>\s</c>, <c>\i</c>, <c>\c</c>, <c>\d</c>, <c>\w</c> and their inverses) of XSD and XPath
/// regular expressions.
/// </summary>
/// <remarks>
/// The categories come from Saxon's own <c>categories.xml</c>, embedded in the assembly, so they
/// are the same as Saxon's on Java whatever the platform's Unicode version. The Java builds a
/// tiny tree from it; the port reads it with an <see cref="XmlReader"/>.
/// </remarks>
internal static class Categories
{
    /// <summary>A Unicode general category, or a major category such as <c>L</c>.</summary>
    public sealed class Category : ICharacterClass
    {
        private readonly string _label;
        private readonly IIntPredicateProxy _predicate;

        /// <summary>A category with its name and test.</summary>
        public Category(string label, IIntPredicateProxy predicate)
        {
            _label = label ?? throw new ArgumentNullException(nameof(label));
            _predicate = predicate ?? throw new ArgumentNullException(nameof(predicate));
        }

        /// <inheritdoc/>
        public bool Test(int value) => _predicate.Test(value);

        /// <inheritdoc/>
        public bool IsDisjoint(ICharacterClass other)
        {
            switch (other)
            {
                case Category category:
                    var majorCat0 = _label[0];
                    var otherLabel = category._label;
                    var majorCat1 = otherLabel[0];
                    return majorCat0 != majorCat1 ||
                           (_label.Length > 1 && otherLabel.Length > 1 && _label != otherLabel);
                case InverseCharacterClass:
                    return other.IsDisjoint(this);
                case SingletonCharacterClass singleton:
                    return !Test(singleton.Codepoint);
                case IntSetCharacterClass:
                    var intSet = other.GetIntSet()!;
                    if (intSet.Size > 100)
                    {
                        // too expensive to test, and increasingly likely to be non-disjoint anyway
                        return false;
                    }
                    foreach (var v in intSet.Members())
                    {
                        if (Test(v))
                        {
                            return false;
                        }
                    }
                    return true;
                default:
                    return false;
            }
        }

        /// <inheritdoc/>
        public IntSet? GetIntSet() => (_predicate as IntSetPredicate)?.IntSet;
    }

    private static readonly Lazy<Dictionary<string, Category>> TheCategories = new(Build);

    private static Dictionary<string, Category> Build()
    {
        var categories = new Dictionary<string, Category>(30);
        using (var input = typeof(Categories).Assembly.GetManifestResourceStream("Saxon.Data.categories.xml")
                           ?? throw new InvalidOperationException("Unable to read categories.xml file"))
        using (var reader = XmlReader.Create(input, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
        {
            string? cat = null;
            IntRangeSet? irs = null;
            while (reader.Read())
            {
                if (reader.NodeType == XmlNodeType.Element && reader.LocalName == "cat")
                {
                    cat = reader.GetAttribute("name")!;
                    irs = new IntRangeSet();
                    if (reader.IsEmptyElement)
                    {
                        categories[cat] = new Category(cat, new IntSetPredicate(irs));
                    }
                }
                else if (reader.NodeType == XmlNodeType.Element && irs is not null)
                {
                    var from = reader.GetAttribute("f")!;
                    var to = reader.GetAttribute("t")!;
                    irs.AddRange(int.Parse(from, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture),
                                 int.Parse(to, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture));
                }
                else if (reader.NodeType == XmlNodeType.EndElement && reader.LocalName == "cat")
                {
                    categories[cat!] = new Category(cat!, new IntSetPredicate(irs!));
                    irs = null;
                }
            }
        }
        var majors = new List<KeyValuePair<string, Category>>(categories);
        foreach (var ch in "CLMNPSZ")
        {
            IIntPredicateProxy? ip = null;
            foreach (var entry in majors)
            {
                if (entry.Key[0] == ch)
                {
                    ip = ip is null ? entry.Value : IntUnionPredicate.MakeUnion(ip, entry.Value);
                }
            }
            var label = ch.ToString();
            categories[label] = new Category(label, ip!);
        }
        return categories;
    }

    /// <summary><c>\s</c>: space, tab, newline and carriage return.</summary>
    public static readonly ICharacterClass EscapeS =
        new IntSetCharacterClass(IntArraySet.Make([9, 10, 13, 32], 4));

    /// <summary><c>\S</c>.</summary>
    public static readonly ICharacterClass EscapeUpperS = new InverseCharacterClass(EscapeS);

    /// <summary><c>\i</c>: a character that can start an XML 1.1 name, or a colon.</summary>
    public static readonly PredicateCharacterClass EscapeI =
        new(value => XmlCharacterData.IsNCNameStart11(value) || value == ':');

    /// <summary><c>\I</c>.</summary>
    public static readonly ICharacterClass EscapeUpperI = new InverseCharacterClass(EscapeI);

    /// <summary><c>\c</c>: a character that can appear in an XML 1.1 name, or a colon.</summary>
    public static readonly PredicateCharacterClass EscapeC =
        new(value => XmlCharacterData.IsNCName11(value) || value == ':');

    /// <summary><c>\C</c>.</summary>
    public static readonly ICharacterClass EscapeUpperC = new InverseCharacterClass(EscapeC);

    /// <summary><c>\d</c>: a decimal digit (category Nd).</summary>
    public static readonly Category EscapeD = GetCategory("Nd")!;

    /// <summary><c>\D</c>.</summary>
    public static readonly ICharacterClass EscapeUpperD = new InverseCharacterClass(EscapeD);

    private static readonly Category CategoryP = GetCategory("P")!;
    private static readonly Category CategoryZ = GetCategory("Z")!;
    private static readonly Category CategoryC = GetCategory("C")!;

    /// <summary><c>\w</c>: a character not in categories P, Z or C.</summary>
    public static readonly PredicateCharacterClass EscapeW =
        new(value => !(CategoryP.Test(value) || CategoryZ.Test(value) || CategoryC.Test(value)));

    /// <summary><c>\W</c>.</summary>
    public static readonly ICharacterClass EscapeUpperW = new InverseCharacterClass(EscapeW);

    /// <summary>
    /// The category with a one- or two-letter name such as <c>L</c> or <c>Lu</c>, or null if
    /// there's none.
    /// </summary>
    public static Category? GetCategory(string cat) =>
        TheCategories.Value.TryGetValue(cat, out var category) ? category : null;
}
