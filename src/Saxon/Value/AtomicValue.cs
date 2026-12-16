// Ported from net/sf/saxon/value/AtomicValue.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Collections;
using Sagain.Expr.Sort;
using Sagain.Functions;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Tree.Iter;
using Sagain.Type;

namespace Sagain.Value;

/// <summary>
/// An atomic value: an item that is a value of an atomic type (a string, number, boolean,
/// date and so on). An atomic value is also a sequence of one atomic value.
/// </summary>
/// <remarks>
/// <para>The Java's <c>equals()</c> and <c>hashCode()</c> throw unless a subclass overrides
/// them, to catch code that compares atomic values without saying how; .NET's design rules
/// don't allow <see cref="object.Equals(object)"/> to throw, so here the base class keeps
/// reference equality, and the subclasses override both as the Java's do.</para>
/// <para>Not ported: <c>checkPermittedContents</c> (schema-aware content) and
/// <c>checkValidInJavascript</c> (Saxon-JS).</para>
/// </remarks>
internal abstract class AtomicValue : IItem, IAtomicSequence, IConversionResult, IIdentityComparable
{
    /// <summary>The value's type (Java <c>metadata</c>).</summary>
    protected IAtomicMetadata Metadata { get; }

    /// <summary>A value with a type.</summary>
    protected AtomicValue(IAtomicMetadata metadata)
    {
        Metadata = metadata ?? throw new ArgumentNullException(nameof(metadata));
    }

    /// <summary>The value itself: atomizing an atomic value gives the value.</summary>
    public IAtomicSequence Atomize() => this;

    /// <summary>The value itself, as the first item of a one-item sequence.</summary>
    public AtomicValue Head() => this;

    IItem ISequence.Head() => this;

    AtomicValue IAtomicSequence.Head() => this;

    /// <summary>1: an atomic value is a sequence of one item.</summary>
    public virtual int Length => 1;

    /// <summary>
    /// The cardinality, as a <see cref="Expr.StaticProperty"/> code: always exactly one.
    /// (Java <c>getCardinality()</c>.)
    /// </summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "An instance member, as in the Java, so that any value can say its cardinality.")]
    public int Cardinality => Expr.StaticProperty.ExactlyOne;

    /// <summary>Whether the value's type is xs:untypedAtomic.</summary>
    public bool IsUntypedAtomic => ReferenceEquals(ItemType, BuiltInAtomicType.UntypedAtomic);

    /// <summary>
    /// A key for matching this value with others (for <c>distinct-values</c>, grouping and
    /// the like) under a collation, an implicit timezone and a version of the specification
    /// (31 or 40).
    /// </summary>
    /// <exception cref="NoDynamicContextException">The key depends on the implicit timezone, and it's not known.</exception>
    public abstract IAtomicMatchKey? GetXPathMatchKey(IStringCollator collator, int implicitTimezone, int specVersion);

    /// <summary>A value for comparing this one with others by XPath's rules for <c>lt</c> and sorting.</summary>
    /// <exception cref="NoDynamicContextException">The comparison depends on the implicit timezone, and it's not known.</exception>
    public abstract IXPathComparable? GetXPathComparable(IStringCollator collator, int implicitTimezone, int specVersion);

    /// <summary>A key for this value as a map key.</summary>
    public virtual IAtomicMatchKey? AsMapKey(int specVersion) =>
        GetXPathMatchKey(CodepointCollator.Instance, CalendarValue.NoTimezone, specVersion);

    /// <summary>
    /// Whether two values are identical: of the same primitive type and equal, which (for a
    /// date, say) is stronger than XPath's <c>eq</c>.
    /// </summary>
    public virtual bool IsIdentical(AtomicValue v) => SimpleTypeComparison.Instance.Equal(this, v);

    /// <summary>Whether the other is an atomic value identical to this one.</summary>
    public bool IsIdentical(IIdentityComparable other) => other is AtomicValue av && IsIdentical(av);

    /// <summary>A hash code consistent with <see cref="IsIdentical(IIdentityComparable)"/>.</summary>
    public virtual int IdentityHashCode() => GetHashCode();

    /// <summary>The string value, after the type's postprocessing if any (Java <c>getUnicodeStringValue()</c>).</summary>
    public virtual UnicodeString UnicodeStringValue
    {
        get
        {
            var cs = PrimitiveStringValue;
            try
            {
                return ItemType.Postprocess(cs);
            }
            catch (XPathException)
            {
                return cs;
            }
        }
    }

    /// <summary>The string value as a .NET string.</summary>
    public string StringValue => UnicodeStringValue.ToString();

    /// <summary>The canonical lexical representation of the value, as XML Schema defines it.</summary>
    public virtual UnicodeString CanonicalLexicalRepresentation => UnicodeStringValue;

    /// <summary>The value itself at position 0, otherwise null.</summary>
    public AtomicValue? ItemAt(int n) => n == 0 ? this : null;

    IItem? IGroundedValue.ItemAt(int n) => ItemAt(n);

    /// <summary>The value itself, or an empty sequence, as the positions say.</summary>
    public IGroundedValue Subsequence(int start, int length) =>
        start <= 0 && start + length > 0 ? this : EmptySequence.Instance;

    /// <summary>The value's type (Java <c>getItemType()</c>).</summary>
    public IAtomicType ItemType => Metadata.Type;

    /// <summary>The primitive type of the value (with xs:integer and the duration subtypes counted as primitive).</summary>
    public abstract BuiltInAtomicType PrimitiveType { get; }

    /// <summary>The value's UType.</summary>
    public UType UType => ItemType.UType;

    /// <summary>A copy of the value with another type (which must be valid for it).</summary>
    public abstract AtomicValue WithMetadata(IAtomicMetadata metadata);

    /// <summary>Whether the value is NaN (only a double or float can be).</summary>
    public virtual bool IsNaN => false;

    /// <summary>The string value before any postprocessing by the type.</summary>
    public abstract UnicodeString PrimitiveStringValue { get; }

    /// <summary>The effective boolean value: an error for most types.</summary>
    /// <exception cref="XPathException">The type has no effective boolean value (FORG0006).</exception>
    public virtual bool EffectiveBooleanValue() =>
        throw new XPathException("Effective boolean value is not defined for an atomic value of type "
                                 + SaxonType.DisplayTypeName(this)).AsTypeError().WithErrorCode("FORG0006");

    /// <summary>The value itself.</summary>
    public AtomicValue AsAtomic() => this;

    /// <summary>The string value.</summary>
    public override string ToString() => StringValue;

    /// <summary>A short description for diagnostics: <see cref="Show"/>.</summary>
    public virtual string ToShortString() => Show();

    /// <summary>The value with its type, for diagnostics: <c>xs:date("2024-01-01")</c>.</summary>
    public virtual string Show() => ItemType + "(\"" + UnicodeStringValue + "\")";

    /// <summary>The value itself, as a one-item sequence.</summary>
    public IEnumerator<AtomicValue> GetEnumerator()
    {
        yield return this;
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>Atomic.</summary>
    public Genre Genre => Genre.Atomic;

    /// <summary>The label of the value's metadata, or null. (Java <c>getLabel()</c>.)</summary>
    public Ma.Map.MapItem? Label => Metadata.Label;

    /// <summary>An iterator over the value itself.</summary>
    public SingleAtomicIterator Iterate() => (SingleAtomicIterator)SingleAtomicIterator.MakeIterator(this);

    ISequenceIterator ISequence.Iterate() => Iterate();

    IAtomicIterator IAtomicSequence.Iterate() => Iterate();

    /// <summary>The value itself.</summary>
    public IGroundedValue Materialize() => this;

    /// <summary>The value itself.</summary>
    public ISequence MakeRepeatable() => this;

    /// <summary>The value followed by the others, as a new sequence.</summary>
    public IGroundedValue Concatenate(params IGroundedValue[] others) => GroundedValueDefaults.Concatenate(this, others);

    /// <summary>The value itself.</summary>
    public virtual IGroundedValue Reduce() => this;

    /// <summary>
    /// A component of the value, such as the year of a date (for the accessor functions), or null
    /// if this value lacks it (such as the timezone of a date without one).
    /// </summary>
    /// <exception cref="NotSupportedException">The type has no such components.</exception>
    /// <exception cref="XPathException">The component can't be computed.</exception>
    public virtual AtomicValue? GetComponent(AccessorComponent component) =>
        throw new NotSupportedException("Data type does not support component extraction");
}
