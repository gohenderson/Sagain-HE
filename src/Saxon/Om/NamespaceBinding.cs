// Ported from net/sf/saxon/om/NamespaceBinding.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Collections;

namespace Saxon.Om;

/// <summary>
/// The binding of a prefix to a namespace URI; or, where the URI is
/// <see cref="NamespaceUri.Null"/>, an undeclaration of the prefix. It's also a set holding
/// just itself.
/// </summary>
public sealed class NamespaceBinding : INamespaceBindingSet, IEquatable<NamespaceBinding>
{
    /// <summary>The binding of "xml" to the XML namespace.</summary>
    public static readonly NamespaceBinding Xml = new("xml", NamespaceUri.Xml);

    /// <summary>The undeclaration of the default namespace, <c>xmlns=""</c>.</summary>
    public static readonly NamespaceBinding DefaultUndeclaration = new(string.Empty, NamespaceUri.Null);

    /// <summary>
    /// A binding of a prefix ("" for the default namespace) to a namespace URI
    /// (<see cref="NamespaceUri.Null"/> to undeclare the prefix).
    /// </summary>
    public NamespaceBinding(string prefix, NamespaceUri uri)
    {
        Prefix = prefix ?? throw new ArgumentNullException(nameof(prefix));
        NamespaceUri = uri ?? throw new ArgumentNullException(nameof(uri));
    }

    /// <summary>The URI if the prefix is this binding's, otherwise null.</summary>
    public NamespaceUri? GetNamespaceUri(string prefix) => prefix == Prefix ? NamespaceUri : null;

    /// <summary>The prefix: "" for the default namespace.</summary>
    public string Prefix { get; }

    /// <summary>
    /// The namespace URI. <see cref="NamespaceUri.Null"/> undeclares the prefix: for the default
    /// namespace, unprefixed names are then in no namespace; any other prefix can't be used.
    /// </summary>
    public NamespaceUri NamespaceUri { get; }

    /// <summary>Whether this binds the prefix "xml".</summary>
    public bool IsXmlNamespace => Prefix == "xml";

    /// <summary>Whether this is <c>xmlns=""</c>, the undeclaration of the default namespace.</summary>
    public bool IsDefaultUndeclaration => Prefix.Length == 0 && NamespaceUri == NamespaceUri.Null;

    /// <summary>Enumerates this binding alone.</summary>
    public IEnumerator<NamespaceBinding> GetEnumerator()
    {
        yield return this;
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>Whether another binding binds the same prefix to the same URI.</summary>
    public override bool Equals(object? obj) => Equals(obj as NamespaceBinding);

    /// <summary>Whether another binding binds the same prefix to the same URI.</summary>
    public bool Equals(NamespaceBinding? other) =>
        other is not null && Prefix == other.Prefix && NamespaceUri == other.NamespaceUri;

    /// <summary>A hash code from the prefix and the URI.</summary>
    public override int GetHashCode() => Str.StringTool.JavaHashCode(Prefix) ^ NamespaceUri.GetHashCode();

    /// <summary><c>prefix=uri</c>.</summary>
    public override string ToString() => Prefix + "=" + NamespaceUri;
}
