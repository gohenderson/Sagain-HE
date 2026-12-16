// Ported from net/sf/saxon/query/Annotation.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Value;

namespace Sagain.Query;

/// <summary>An annotation on a function or variable declaration, or an inline function: <c>%private</c>.</summary>
internal sealed class Annotation : IEquatable<Annotation>
{
    /// <summary>The <c>%updating</c> annotation.</summary>
    public static readonly StructuredQName Updating = NamespaceUri.Xquery.QName("updating");

    /// <summary>The <c>%simple</c> annotation.</summary>
    public static readonly StructuredQName Simple = NamespaceUri.Xquery.QName("simple");

    /// <summary>The <c>%private</c> annotation.</summary>
    public static readonly StructuredQName Private = NamespaceUri.Xquery.QName("private");

    /// <summary>The <c>%public</c> annotation.</summary>
    public static readonly StructuredQName Public = NamespaceUri.Xquery.QName("public");

    private readonly List<AtomicValue> _parameters = [];

    /// <summary>An annotation with no parameters yet.</summary>
    /// <param name="name">The annotation's name.</param>
    public Annotation(StructuredQName name) => AnnotationQName = name ?? throw new ArgumentNullException(nameof(name));

    /// <summary>The annotation's name.</summary>
    public StructuredQName AnnotationQName { get; }

    /// <summary>Adds a parameter (a literal).</summary>
    /// <param name="value">The value.</param>
    public void AddAnnotationParameter(AtomicValue value) => _parameters.Add(value);

    /// <summary>The parameters.</summary>
    public IReadOnlyList<AtomicValue> AnnotationParameters => _parameters;

    /// <summary>Whether two annotations have the same name and equal parameters.</summary>
    /// <param name="other">The other annotation.</param>
    public bool Equals(Annotation? other)
    {
        if (other is null || !AnnotationQName.Equals(other.AnnotationQName) || _parameters.Count != other._parameters.Count)
        {
            return false;
        }
        for (var i = 0; i < _parameters.Count; i++)
        {
            if (!AnnotationParamEqual(_parameters[i], other._parameters[i]))
            {
                return false;
            }
        }
        return true;
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as Annotation);

    // Unlike the Java, which hashes the list of parameters, this hashes the name only, so that
    // equal annotations (whose parameters may be equal without being the same values) have
    // equal hash codes.

    /// <inheritdoc/>
    public override int GetHashCode() => AnnotationQName.GetHashCode();

    private static bool AnnotationParamEqual(AtomicValue a, AtomicValue b)
    {
        if (a is StringValue && b is StringValue)
        {
            return a.UnicodeStringValue.Equals(b.UnicodeStringValue);
        }
        if (a is NumericValue na && b is NumericValue nb)
        {
            return na.ToDouble() == nb.ToDouble();
        }
        return false;
    }
}
