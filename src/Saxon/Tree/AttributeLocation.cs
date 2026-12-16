// Ported from net/sf/saxon/tree/AttributeLocation.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Om;
using Sagain.Tree.Util;

namespace Sagain.Tree;

/// <summary>
/// The location of an attribute of an element, such as an attribute of a stylesheet element
/// that holds an XPath expression. (Java <c>AttributeLocation</c>.)
/// </summary>
internal class AttributeLocation : ILocation
{
    /// <summary>The location of an attribute of an element node.</summary>
    public AttributeLocation(INodeInfo element, StructuredQName attributeName)
    {
        SystemId = element.SystemId;
        LineNumber = element.LineNumber;
        ColumnNumber = element.ColumnNumber;
        ElementName = Navigator.GetNodeName(element);
        AttributeName = attributeName;
        if (element.Configuration.RetainNodeForDiagnostics)
        {
            ElementNode = element;
        }
    }

    /// <summary>The location of an attribute of an element with a name, at a location.</summary>
    public AttributeLocation(StructuredQName elementName, StructuredQName attributeName, ILocation location)
    {
        SystemId = location.SystemId;
        LineNumber = location.LineNumber;
        ColumnNumber = location.ColumnNumber;
        ElementName = elementName;
        AttributeName = attributeName;
    }

    /// <summary>The element node, if it is kept for diagnostics; otherwise null.</summary>
    public INodeInfo? ElementNode { get; set; }

    /// <summary>The name of the element.</summary>
    public StructuredQName? ElementName { get; }

    /// <summary>The name of the attribute.</summary>
    public StructuredQName AttributeName { get; }

    /// <inheritdoc/>
    public int ColumnNumber { get; }

    /// <inheritdoc/>
    public string? SystemId { get; }

    /// <summary>Always null.</summary>
    public string? PublicId => null;

    /// <inheritdoc/>
    public int LineNumber { get; }

    /// <summary>This location, which is immutable.</summary>
    public ILocation SaveLocation() => this;
}
