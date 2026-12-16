// Ported from net/sf/saxon/tree/linked/NodeFactory.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Event;
using Sagain.Om;
using Sagain.Str;
using Sagain.Type;

namespace Sagain.Tree.Linked;

/// <summary>
/// Makes the element and text nodes of a linked tree for <see cref="LinkedTreeBuilder"/>: the
/// stylesheet compiler supplies one that makes a class for each XSLT element. (Java <c>NodeFactory</c>.)
/// </summary>
internal interface INodeFactory
{
    /// <summary>Makes an element node.</summary>
    /// <param name="parent">The parent node.</param>
    /// <param name="nameCode">The element's name.</param>
    /// <param name="elementType">Its type annotation.</param>
    /// <param name="isNilled">Whether it is nilled.</param>
    /// <param name="attlist">Its attributes.</param>
    /// <param name="namespaces">Its in-scope namespaces.</param>
    /// <param name="pipe">The pipeline.</param>
    /// <param name="locationId">Where it is in the source.</param>
    /// <param name="sequenceNumber">Its number in document order, or -1.</param>
    ElementImpl MakeElementNode(INodeInfo parent, INodeName nameCode, ISchemaType elementType, bool isNilled,
        IAttributeMap attlist, NamespaceMap namespaces, PipelineConfiguration pipe, ILocation locationId,
        int sequenceNumber);

    /// <summary>Makes a text node.</summary>
    /// <param name="parent">The parent node.</param>
    /// <param name="content">The text.</param>
    TextImpl MakeTextNode(INodeInfo parent, UnicodeString content);
}
