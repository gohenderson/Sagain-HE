// Ported from net/sf/saxon/trans/StylesheetCache.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using System.Collections.Concurrent;
using Sagain.Api;
using Sagain.Om;

namespace Sagain.Trans;

/// <summary>
/// The stylesheets <c>fn:transform</c> has compiled during one transformation or query, by
/// their text, location or node, so a stylesheet used again isn't compiled again.
/// (Java <c>StylesheetCache</c>.)
/// </summary>
internal class StylesheetCache
{
    private readonly ConcurrentDictionary<string, XsltExecutable> _cacheByText = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, XsltExecutable> _cacheByLocation = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<INodeInfo, XsltExecutable> _cacheByNode = new();

    /// <summary>The stylesheet compiled from this text, or null.</summary>
    /// <param name="style">The text.</param>
    /// <returns>The stylesheet, or null.</returns>
    public XsltExecutable? GetStylesheetByText(string style) => _cacheByText.TryGetValue(style, out var e) ? e : null;

    /// <summary>The stylesheet compiled from this location, or null.</summary>
    /// <param name="style">The location.</param>
    /// <returns>The stylesheet, or null.</returns>
    public XsltExecutable? GetStylesheetByLocation(string style) => _cacheByLocation.TryGetValue(style, out var e) ? e : null;

    /// <summary>The stylesheet compiled from this node, or null.</summary>
    /// <param name="style">The node.</param>
    /// <returns>The stylesheet, or null.</returns>
    public XsltExecutable? GetStylesheetByNode(INodeInfo style) => _cacheByNode.TryGetValue(style, out var e) ? e : null;

    /// <summary>Remembers the stylesheet compiled from this text.</summary>
    /// <param name="style">The text.</param>
    /// <param name="xsltExecutable">The stylesheet.</param>
    public void SetStylesheetByText(string style, XsltExecutable xsltExecutable) => _cacheByText[style] = xsltExecutable;

    /// <summary>Remembers the stylesheet compiled from this location.</summary>
    /// <param name="style">The location.</param>
    /// <param name="xsltExecutable">The stylesheet.</param>
    public void SetStylesheetByLocation(string style, XsltExecutable xsltExecutable) => _cacheByLocation[style] = xsltExecutable;

    /// <summary>Remembers the stylesheet compiled from this node.</summary>
    /// <param name="style">The node.</param>
    /// <param name="xsltExecutable">The stylesheet.</param>
    public void SetStylesheetByNode(INodeInfo style, XsltExecutable xsltExecutable) => _cacheByNode[style] = xsltExecutable;
}
