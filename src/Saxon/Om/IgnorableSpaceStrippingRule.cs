// Ported from net/sf/saxon/om/IgnorableSpaceStrippingRule.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Event;
using Saxon.Type;

namespace Saxon.Om;

/// <summary>Strips whitespace that a DTD or schema says is ignorable: in element-only content.</summary>
/// <remarks>
/// The Java's stripper removes the whitespace a validating SAX parser reports as ignorable.
/// The port's parser (an <see cref="System.Xml.XmlReader"/>) doesn't validate against a DTD,
/// and Saxon-HE has no schemas, so no whitespace is ignorable and there's no stripper.
/// </remarks>
public sealed class IgnorableSpaceStrippingRule : ISpaceStrippingRule
{
    private IgnorableSpaceStrippingRule()
    {
    }

    /// <summary>The only instance.</summary>
    public static IgnorableSpaceStrippingRule Instance { get; } = new();

    /// <inheritdoc/>
    public int IsSpacePreserving(INodeName nodeName, ISchemaType? schemaType) =>
        schemaType is not null && schemaType != Untyped.Instance && schemaType.IsComplexType
        && schemaType is IComplexType ct && !ct.IsSimpleContent && ct.Variety != ComplexVariety.Mixed
            ? Stripper.AlwaysStrip
            : Stripper.AlwaysPreserve;

    /// <summary>Null: no whitespace is reported as ignorable.</summary>
    public ProxyReceiver? MakeStripper(IReceiver nextReceiver) => null;
}
