// Ported from net/sf/saxon/sapling/dsl/ElementBuilder.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;

namespace Sagain.Sapling.Dsl;

/// <summary>
/// The builder an <see cref="ElementDsl"/> definition is given: it adds attributes, namespaces
/// and children to a sapling element.
/// </summary>
/// <remarks>The Java's unused <c>name</c> and <c>qName</c> fields aren't ported.</remarks>
internal class ElementBuilder : CommonBuilder<ElementBuilder>
{
    private string? _defaultNamespace;

    /// <summary>Creates a builder that adds content to an element, with no default
    /// namespace.</summary>
    /// <param name="element">The element to start from.</param>
    public ElementBuilder(SaplingElement element)
    {
        Result = element ?? throw new ArgumentNullException(nameof(element));
    }

    /// <summary>The element built so far. (Java <c>getResult()</c>.)</summary>
    public SaplingElement Result { get; private set; }

    /// <inheritdoc/>
    public override void Append(SaplingNode node) => Result = Result.WithChild(node);

    /// <inheritdoc/>
    public override ElementBuilder Builder() => this;

    /// <summary>Adds an attribute in no namespace (<see cref="SaplingElement.WithAttr(string, string)"/>).</summary>
    /// <param name="name">The attribute's local name.</param>
    /// <param name="value">The attribute's value.</param>
    /// <returns>This builder.</returns>
    public ElementBuilder Attr(string name, string value)
    {
        Result = Result.WithAttr(name, value);
        return this;
    }

    /// <summary>Adds an attribute (<see cref="SaplingElement.WithAttr(QName, string)"/>).</summary>
    /// <param name="name">The attribute's name.</param>
    /// <param name="value">The attribute's value.</param>
    /// <returns>This builder.</returns>
    public ElementBuilder Attr(QName name, string value)
    {
        Result = Result.WithAttr(name, value);
        return this;
    }

    /// <summary>Adds a namespace binding (<see cref="SaplingElement.WithNamespace"/>).</summary>
    /// <param name="prefix">The prefix, or "" for the default namespace.</param>
    /// <param name="uri">The namespace URI.</param>
    /// <returns>This builder.</returns>
    public ElementBuilder Ns(string prefix, string uri)
    {
        Result = Result.WithNamespace(prefix, uri);
        return this;
    }

    /// <inheritdoc/>
    public override ElementBuilder DefaultNs(string? uri)
    {
        _defaultNamespace = uri;
        return this;
    }

    /// <inheritdoc/>
    public override string? DefaultNamespace => _defaultNamespace;
}
