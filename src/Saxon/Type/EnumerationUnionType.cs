// Ported from net/sf/saxon/type/EnumerationUnionType.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Str;
using Sagain.Type.Coercion;
using Sagain.Value;

namespace Sagain.Type;

/// <summary>
/// In part: a type whose values are strings from a fixed list, such as the keywords of
/// <c>map:merge</c>'s <c>duplicates</c> option (Java <c>EnumerationUnionType</c>, a union of
/// singleton enumeration types).
/// </summary>
/// <remarks>
/// Only what checking function options needs is ported: matching, the coercion plan and the
/// description. The Java's base classes (<c>LocalUnionType</c>, <c>SingletonEnumType</c>), its
/// validation of strings and its typed values come with XPath 4.0's enumeration types, which
/// need Saxon-PE; so this isn't a plain or atomic type here (<see cref="IsPlainType"/> is
/// false), though the Java's is.
/// </remarks>
internal sealed class EnumerationUnionType : IItemType
{
    private readonly List<UnicodeString> _values;
    private readonly HashSet<UnicodeString> _dictionary;

    private EnumerationUnionType(List<UnicodeString> values)
    {
        _values = values;
        _dictionary = new HashSet<UnicodeString>(values);
    }

    /// <summary>The type whose values are the given strings.</summary>
    /// <param name="values">The strings.</param>
    public static EnumerationUnionType Of(params string[] values)
    {
        var types = new List<UnicodeString>((values ?? throw new ArgumentNullException(nameof(values))).Length);
        foreach (var s in values)
        {
            types.Add(StringView.Of(s).Tidy());
        }
        return new EnumerationUnionType(types);
    }

    /// <inheritdoc/>
    public Genre Genre => Genre.Atomic;

    /// <inheritdoc/>
    public bool IsAtomicType => true;

    /// <inheritdoc/>
    public bool IsPlainType => false;

    /// <summary>Whether an item is a string (exactly <c>xs:string</c>) in the list.</summary>
    /// <param name="item">The item.</param>
    public bool Matches(IItem item) =>
        item is StringValue && BuiltInAtomicType.String.Matches(item) && _dictionary.Contains(item.UnicodeStringValue);

    /// <inheritdoc/>
    public IItemType PrimitiveItemType => BuiltInAtomicType.String;

    /// <inheritdoc/>
    public int PrimitiveType => StandardNames.XsString;

    /// <inheritdoc/>
    public UType UType => UType.String;

    /// <inheritdoc/>
    public double DefaultPriority => 0.25;

    /// <inheritdoc/>
    public double NormalizedDefaultPriority => (DefaultPriority + 1) / 2;

    /// <inheritdoc/>
    public IPlainType AtomizedItemType => BuiltInAtomicType.String;

    /// <inheritdoc/>
    public string BasicAlphaCode => "AS";

    /// <inheritdoc/>
    public string ToExportString() => ToString();

    /// <inheritdoc/>
    public IItemType NormalizeItemType() => this;

    /// <inheritdoc/>
    public bool IsAtomizable => true;

    /// <inheritdoc/>
    public string? ExplainMismatch(IItem item) => null;

    /// <inheritdoc/>
    public CoercionPlan? GetCoercionPlan(int version) => EnumUnionCoercionPlan.Instance;

    /// <summary>The values, in order (the Java's member types' values).</summary>
    internal IReadOnlyList<UnicodeString> Values => _values;

    /// <summary>The description: <c>enum("a","b")</c>.</summary>
    public string Description
    {
        get
        {
            var sb = new System.Text.StringBuilder("enum(");
            for (var i = 0; i < _values.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append(',');
                }
                sb.Append('"').Append(_values[i]).Append('"');
            }
            return sb.Append(')').ToString();
        }
    }

    /// <inheritdoc/>
    public override string ToString() => Description;
}
