// Ported from net/sf/saxon/om/SpaceStrippingRule.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;
using Sagain.Type;

namespace Sagain.Om;

/// <summary>
/// Decides which elements keep their whitespace-only text nodes, as <c>xsl:strip-space</c> and
/// <c>xsl:preserve-space</c> do. (Java <c>SpaceStrippingRule</c>.)
/// </summary>
/// <remarks>Exporting a rule (<c>export</c>) isn't ported.</remarks>
internal interface ISpaceStrippingRule
{
    /// <summary>
    /// What to do with whitespace in an element: a <see cref="Stripper"/> constant
    /// (<see cref="Stripper.AlwaysPreserve"/>, <see cref="Stripper.AlwaysStrip"/> or
    /// <see cref="Stripper.StripDefault"/>).
    /// </summary>
    /// <exception cref="Trans.XPathException">The rules conflict, and conflicts are errors.</exception>
    int IsSpacePreserving(INodeName nodeName, ISchemaType? schemaType);

    /// <summary>A filter that strips whitespace by this rule, or null if it strips none.</summary>
    ProxyReceiver? MakeStripper(IReceiver nextReceiver);
}
