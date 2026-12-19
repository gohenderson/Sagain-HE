// Ported from net/sf/saxon/event/NamespaceDifferencer.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Type;

namespace Sagain.Event;

/// <summary>
/// A filter that turns each element's in-scope namespaces into the declarations it needs:
/// those that differ from its parent's (and an undeclaration of the default namespace, or of
/// any prefix if undeclare-prefixes is set).
/// </summary>
internal class NamespaceDifferencer : ProxyReceiver
{
    private readonly bool _undeclareNamespaces;
    private readonly Stack<NamespaceMap> _namespaceStack = new();

    /// <summary>A differencer.</summary>
    /// <param name="next">The next receiver.</param>
    public NamespaceDifferencer(IReceiver next)
        : base(next)
    {
        _namespaceStack.Push(NamespaceMap.Empty);
    }

    /// <summary>A differencer that follows the undeclare-prefixes serialization parameter.</summary>
    /// <param name="next">The next receiver.</param>
    /// <param name="details">The serialization parameters.</param>
    public NamespaceDifferencer(IReceiver next, OutputProperties details)
        : this(next)
    {
        _undeclareNamespaces = (details ?? throw new ArgumentNullException(nameof(details)))
            .GetProperty(SaxonOutputKeys.UndeclarePrefixes) == "yes";
    }

    /// <inheritdoc/>
    public override void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes,
        NamespaceMap namespaces, ILocation location, int properties)
    {
        if (elemName is null)
        {
            throw new ArgumentNullException(nameof(elemName));
        }
        var parentMap = _namespaceStack.Peek();
        _namespaceStack.Push(namespaces);
        var delta = GetDifferences(namespaces, parentMap);
        NextReceiver.StartElement(elemName, type, attributes, delta, location, properties);
    }

    /// <inheritdoc/>
    public override void EndElement()
    {
        _namespaceStack.Pop();
        base.EndElement();
    }

    private NamespaceMap GetDifferences(NamespaceMap thisMap, NamespaceMap parentMap)
    {
        if (ReferenceEquals(thisMap, parentMap))
        {
            return NamespaceMap.Empty;
        }
        NamespaceMap delta = NamespaceDeltaMap.Empty;
        foreach (var nb in thisMap)
        {
            var parentUri = parentMap.GetNamespaceUri(nb.Prefix);
            if (parentUri is null || !parentUri.Equals(nb.NamespaceUri))
            {
                delta = delta.Put(nb.Prefix, nb.NamespaceUri);
            }
        }
        if (_undeclareNamespaces)
        {
            foreach (var nb in parentMap)
            {
                if (thisMap.GetNamespaceUri(nb.Prefix) is null)
                {
                    delta = delta.Put(nb.Prefix, NamespaceUri.Null);
                }
            }
        }
        else if (!parentMap.DefaultNamespace.IsEmpty && thisMap.DefaultNamespace.IsEmpty)
        {
            delta = delta.Put("", NamespaceUri.Null);
        }
        return delta;
    }
}
