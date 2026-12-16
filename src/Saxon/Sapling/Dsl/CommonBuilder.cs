// Ported from net/sf/saxon/sapling/dsl/CommonBuilder.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;

namespace Sagain.Sapling.Dsl;

/// <summary>
/// What the document and element builders of the sapling DSL share: adding children, and the
/// default namespace for elements named by a local name.
/// </summary>
/// <typeparam name="T">The builder's own type, which the fluent methods return.</typeparam>
/// <remarks>
/// The Java is an interface with default methods, which .NET Framework 4.8 doesn't have, so
/// this is an abstract class. The Java's <c>getDefaultNs()</c> is the property
/// <see cref="DefaultNamespace"/>; its setter stays the fluent method <see cref="DefaultNs"/>.
/// </remarks>
internal abstract class CommonBuilder<T>
    where T : CommonBuilder<T>
{
    private protected CommonBuilder()
    {
    }

    /// <summary>Adds a node after the children built so far.</summary>
    /// <param name="node">The node.</param>
    public abstract void Append(SaplingNode node);

    /// <summary>This builder, as its own type.</summary>
    /// <returns>This builder.</returns>
    public abstract T Builder();

    /// <summary>Sets the namespace of the elements this builder makes from a local name, and of
    /// those their builders make.</summary>
    /// <param name="uri">The namespace URI, or null for none.</param>
    /// <returns>This builder.</returns>
    public abstract T DefaultNs(string? uri);

    /// <summary>The namespace of the elements this builder makes from a local name, or null for
    /// none.</summary>
    public abstract string? DefaultNamespace { get; }

    /// <summary>Makes an element with no content, in the default namespace if there is one.</summary>
    /// <param name="name">The local name.</param>
    /// <returns>The element.</returns>
    public virtual SaplingElement EmptyElement(string name)
    {
        SaplingElement element;
        if (DefaultNamespace is not null)
        {
            var qName = new QName(DefaultNamespace, name);
            element = Saplings.Elem(qName);
        }
        else
        {
            element = Saplings.Elem(name);
        }
        return element;
    }

    /// <summary>Makes an element with no content.</summary>
    /// <param name="qName">The element's name.</param>
    /// <returns>The element.</returns>
    public virtual SaplingElement EmptyElement(QName qName) => Saplings.Elem(qName);

    /// <summary>Builds an element's content with a definition, whose builder has this builder's
    /// default namespace, and adds the element.</summary>
    /// <param name="element">The element.</param>
    /// <param name="definition">The definition.</param>
    /// <returns>This builder.</returns>
    public virtual T BuildWithElement(SaplingElement element, ElementDsl definition)
    {
        if (definition is null)
        {
            throw new ArgumentNullException(nameof(definition));
        }
        var childBuilder = new ElementBuilder(element);
        childBuilder.DefaultNs(DefaultNamespace);
        definition(childBuilder);
        Append(childBuilder.Result);
        return Builder();
    }

    /// <summary>Adds an empty element, in the default namespace if there is one.</summary>
    /// <param name="name">The local name.</param>
    /// <returns>This builder.</returns>
    public virtual T Elem(string name)
    {
        Append(EmptyElement(name));
        return Builder();
    }

    /// <summary>Adds an empty element.</summary>
    /// <param name="qName">The element's name.</param>
    /// <returns>This builder.</returns>
    public virtual T Elem(QName qName)
    {
        Append(EmptyElement(qName));
        return Builder();
    }

    /// <summary>Adds an element holding text, in the default namespace if there is one.</summary>
    /// <param name="name">The local name.</param>
    /// <param name="content">The text.</param>
    /// <returns>This builder.</returns>
    public virtual T Elem(string name, string content)
    {
        var element = EmptyElement(name).WithText(content);
        Append(element);
        return Builder();
    }

    /// <summary>Adds an element holding text.</summary>
    /// <param name="qName">The element's name.</param>
    /// <param name="content">The text.</param>
    /// <returns>This builder.</returns>
    public virtual T Elem(QName qName, string content)
    {
        var element = EmptyElement(qName).WithText(content);
        Append(element);
        return Builder();
    }

    /// <summary>Adds an element, in the default namespace if there is one, built by a
    /// definition.</summary>
    /// <param name="name">The local name.</param>
    /// <param name="definition">The definition.</param>
    /// <returns>This builder.</returns>
    public virtual T Elem(string name, ElementDsl definition)
    {
        var element = EmptyElement(name);
        return BuildWithElement(element, definition);
    }

    /// <summary>Adds an element built by a definition.</summary>
    /// <param name="qName">The element's name.</param>
    /// <param name="definition">The definition.</param>
    /// <returns>This builder.</returns>
    public virtual T Elem(QName qName, ElementDsl definition)
    {
        var element = EmptyElement(qName);
        return BuildWithElement(element, definition);
    }

    /// <summary>Adds a text node.</summary>
    /// <param name="value">The text.</param>
    /// <returns>This builder.</returns>
    public virtual T Text(string value)
    {
        var text = Saplings.Text(value);
        Append(text);
        return Builder();
    }

    /// <summary>Adds a comment.</summary>
    /// <param name="value">The comment's text.</param>
    /// <returns>This builder.</returns>
    public virtual T Comment(string value)
    {
        var comment = Saplings.Comment(value);
        Append(comment);
        return Builder();
    }

    /// <summary>Adds a processing instruction.</summary>
    /// <param name="target">The target (name).</param>
    /// <param name="value">The string value.</param>
    /// <returns>This builder.</returns>
    public virtual T Pi(string target, string value)
    {
        var pi = Saplings.Pi(target, value);
        Append(pi);
        return Builder();
    }
}
