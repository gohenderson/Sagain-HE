// Ported from net/sf/saxon/om/IgnorableSpaceStrippingRule.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Event;
using Saxon.Type;

namespace Saxon.Om;

/// <summary>Strips whitespace that a DTD or schema says is ignorable: in element-only content.</summary>
/// <remarks>
/// The Java's stripper (<c>IgnorableWhitespaceStripper</c>) removes whitespace text in elements
/// whose type annotation is a complex type with element-only content. Only schema validation
/// gives such annotations, and Saxon-HE has no schemas (its built-in complex types allow mixed
/// content), so the stripper would never remove anything and there is none.
/// </remarks>
internal sealed class IgnorableSpaceStrippingRule : ISpaceStrippingRule
{
    private IgnorableSpaceStrippingRule()
    {
    }

    /// <summary>The only instance.</summary>
    public static IgnorableSpaceStrippingRule Instance { get; } = new();

    /// <inheritdoc/>
    public int IsSpacePreserving(INodeName nodeName, ISchemaType? schemaType) =>
        schemaType is not null && schemaType != Untyped.Instance && schemaType.IsComplexType
        && schemaType is IComplexType ct && !ct.IsSimpleContent && !ct.IsMixedContent
            ? Stripper.AlwaysStrip
            : Stripper.AlwaysPreserve;

    /// <summary>Null: no whitespace is reported as ignorable.</summary>
    public ProxyReceiver? MakeStripper(IReceiver nextReceiver) => null;
}
