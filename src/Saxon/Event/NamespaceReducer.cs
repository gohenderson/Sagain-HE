// Ported from net/sf/saxon/event/NamespaceReducer.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Om;
using Sagain.Type;

namespace Sagain.Event;

/// <summary>
/// A filter that once removed duplicate namespace declarations. In Saxon 13.1 it passes every
/// event on unchanged, keeping only the depth of open elements, and answers namespace lookups
/// from an empty list (so only <c>xml</c> and, by default, the null namespace are known).
/// </summary>
/// <remarks>
/// The Java keeps a stack of declared namespaces that nothing adds to, and works out a list of
/// undeclarations for elements that don't inherit namespaces that nothing reads; the port keeps
/// what can be seen from outside: the pass-through, the lookups, and the exception on an end
/// tag with no start tag.
/// </remarks>
internal class NamespaceReducer(IReceiver next) : ProxyReceiver(next), INamespaceResolver
{
    private readonly List<NamespaceBinding> _namespaces = []; // all namespaces declared, which stays empty
    private readonly Stack<int> _countStack = new();

    /// <inheritdoc/>
    public override void StartElement(INodeName elemName, ISchemaType type, IAttributeMap attributes,
        NamespaceMap namespaces, ILocation location, int properties)
    {
        NextReceiver.StartElement(elemName, type, attributes, namespaces, location, properties);
        _countStack.Push(0); // the number of namespaces this element added to the list
    }

    /// <inheritdoc/>
    public override void EndElement()
    {
        if (_countStack.Count == 0)
        {
            throw new InvalidOperationException("Attempt to output end tag with no matching start tag");
        }
        var count = _countStack.Pop();
        _namespaces.RemoveRange(_namespaces.Count - count, count);
        NextReceiver.EndElement();
    }

    /// <inheritdoc/>
    public NamespaceUri? GetUriForPrefix(string prefix, bool useDefault)
    {
        if (prefix is null)
        {
            throw new ArgumentNullException(nameof(prefix));
        }
        if (prefix.Length == 0 && !useDefault)
        {
            return NamespaceUri.Null;
        }
        if (prefix == "xml")
        {
            return NamespaceUri.Xml;
        }
        for (var i = _namespaces.Count - 1; i >= 0; i--)
        {
            if (_namespaces[i].Prefix == prefix)
            {
                return _namespaces[i].NamespaceUri;
            }
        }
        return prefix.Length == 0 ? NamespaceUri.Null : null;
    }

    /// <inheritdoc/>
    public IEnumerable<string> Prefixes()
    {
        var prefixes = new List<string>(_namespaces.Count + 1);
        for (var i = _namespaces.Count - 1; i >= 0; i--)
        {
            var prefix = _namespaces[i].Prefix;
            if (!prefixes.Contains(prefix))
            {
                prefixes.Add(prefix);
            }
        }
        prefixes.Add("xml");
        return prefixes;
    }
}
