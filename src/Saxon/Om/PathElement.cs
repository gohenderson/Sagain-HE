// Ported from net/sf/saxon/om/AbsolutePath.java (its nested class PathElement) (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Sagain.Type;

namespace Sagain.Om;

/// <summary>
/// One step of an <see cref="AbsolutePath"/>: a node kind, a name and a position among
/// siblings. (Java <c>AbsolutePath.PathElement</c>.)
/// </summary>
internal class PathElement
{
    /// <summary>A step.</summary>
    /// <param name="nodeKind">The node kind.</param>
    /// <param name="name">The node's name.</param>
    /// <param name="index">The position among like-named siblings, from 1, or -1 if not known.</param>
    public PathElement(int nodeKind, INodeName name, int index)
    {
        NodeKind = nodeKind;
        Name = name ?? throw new ArgumentNullException(nameof(name));
        Index = index;
    }

    /// <summary>The node kind.</summary>
    public int NodeKind { get; }

    /// <summary>The node's name.</summary>
    public INodeName Name { get; }

    /// <summary>The position among like-named siblings, from 1, or -1 if not known.</summary>
    public int Index { get; }

    /// <summary>Appends the step, without the leading slash.</summary>
    /// <param name="fsb">Where to append it.</param>
    /// <param name="option">How to write names: 'p' with prefixes, 'u' as EQNames, 's' as EQNames with short URIs.</param>
    public void AddToString(StringBuilder fsb, char option)
    {
        if (fsb is null)
        {
            throw new ArgumentNullException(nameof(fsb));
        }
        switch (NodeKind)
        {
            case SaxonType.Document:
                fsb.Append("(/)");
                break;
            case SaxonType.Attribute:
                fsb.Append('@');
                if (!Name.NamespaceUri.IsEmpty)
                {
                    AppendNamespace(fsb, option);
                }
                fsb.Append(Name.LocalPart);
                break;
            case SaxonType.Element:
                if (option == 's')
                {
                    if (!Name.NamespaceUri.IsEmpty)
                    {
                        AppendNamespace(fsb, option);
                    }
                }
                else
                {
                    AppendNamespace(fsb, option);
                }
                fsb.Append(Name.LocalPart);
                AppendPredicate(fsb);
                break;
            case SaxonType.Text:
                fsb.Append("text()");
                break;
            case SaxonType.Comment:
                fsb.Append("comment()");
                AppendPredicate(fsb);
                break;
            case SaxonType.ProcessingInstruction:
                fsb.Append("processing-instruction(");
                fsb.Append(Name.LocalPart);
                fsb.Append(')');
                AppendPredicate(fsb);
                break;
            case SaxonType.Namespace:
                fsb.Append("namespace::");
                if (Name.LocalPart.Length == 0)
                {
                    fsb.Append("*[Q{" + Lib.NamespaceConstant.Fn + "}local-name()=\"\"]");
                }
                else
                {
                    fsb.Append(Name.LocalPart);
                }
                break;
        }
    }

    private void AppendNamespace(StringBuilder fsb, char option)
    {
        switch (option)
        {
            case 'u':
                fsb.Append("Q{").Append(Name.NamespaceUri).Append('}');
                break;
            case 'p':
                var prefix = Name.Prefix;
                if (prefix.Length != 0)
                {
                    fsb.Append(prefix).Append(':');
                }
                break;
            case 's':
                fsb.Append("Q{").Append(Trans.Err.AbbreviateUri(Name.NamespaceUri)).Append('}');
                break;
        }
    }

    private void AppendPredicate(StringBuilder fsb)
    {
        if (Index != -1)
        {
            fsb.Append('[').Append(Index.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append(']');
        }
    }
}
