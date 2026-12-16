// Ported from net/sf/saxon/event/LocationCopier.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Api;
using Sagain.Expr.Parser;
using Sagain.Om;

namespace Sagain.Event;

/// <summary>
/// Gives each element copied from a tree its location in that tree, so that a stylesheet
/// built from a node keeps its line numbers. (Java <c>LocationCopier</c>.)
/// </summary>
internal class LocationCopier
{
    /// <summary>The name under which the copier is left in the pipeline configuration (Java
    /// <c>CopyInformee.class.getName()</c>).</summary>
    public const string ComponentName = "net.sf.saxon.event.CopyInformee";

    private readonly bool _wholeDocument;

    /// <summary>Creates the copier.</summary>
    /// <param name="wholeDocument">Whether a whole document is copied (an element's system ID
    /// is then its own, otherwise its base URI).</param>
    /// <param name="systemId">The system ID of the copy.</param>
    public LocationCopier(bool wholeDocument, string? systemId)
    {
        _wholeDocument = wholeDocument;
        SystemId = systemId;
    }

    /// <summary>The location of an element being copied.</summary>
    /// <param name="element">The element.</param>
    public ILocation NotifyElementNode(INodeInfo element)
    {
        if (element is null)
        {
            throw new ArgumentNullException(nameof(element));
        }
        var systemId = _wholeDocument ? element.SystemId : element.BaseUri;
        return new Loc(systemId, element.LineNumber, element.ColumnNumber);
    }

    /// <summary>The system ID of the copy.</summary>
    public string? SystemId { get; }
}
