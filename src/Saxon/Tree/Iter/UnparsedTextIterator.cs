// Ported from net/sf/saxon/tree/iter/UnparsedTextIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Trans;

namespace Sagain.Tree.Iter;

/// <summary>An iterator over the lines of a text resource, for <c>unparsed-text-lines()</c>.</summary>
internal class UnparsedTextIterator : TextLinesIterator
{
    /// <summary>Opens the resource with the controller's unparsed text resolver.</summary>
    /// <param name="absoluteUri">The resource's absolute URI.</param>
    /// <param name="context">The dynamic context.</param>
    /// <param name="encoding">The encoding asked for, or null to infer it.</param>
    /// <param name="fallback">Whether characters that can't be decoded or aren't allowed become U+FFFD.</param>
    /// <param name="location">Where the call is, for errors, or null.</param>
    /// <exception cref="XPathException">The resource can't be opened.</exception>
    public UnparsedTextIterator(string absoluteUri, Expr.IXPathContext context, string? encoding, bool fallback,
        ILocation? location)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        var config = context.Configuration;
        // A resolver that gives no reader makes the Java's LineNumberReader throw
        // NullPointerException; the port gives an XPathException.
        Reader = context.Controller!.UnparsedTextUriResolver.Resolve(absoluteUri, encoding, config, fallback)
            ?? throw new XPathException("unparsed-text-lines(): the resolver gave no reader for " + absoluteUri);
        Uri = absoluteUri;
        Checker = config.ValidCharacterChecker;
        Encoding = encoding;
        Location = location;
        Fallback = fallback;
    }

    /// <summary>The encoding asked for, or null.</summary>
    public string? Encoding { get; }

    /// <inheritdoc/>
    /// <remarks>
    /// Java bug not kept: the Java gives FOUT1200 for bytes that can't be decoded, even when an
    /// encoding was given, where <c>unparsed-text()</c> gives FOUT1190 (the lines are read
    /// after the call has returned, so its replacement of the code doesn't reach them); the
    /// port gives FOUT1190 when an encoding was given (SAXON-BUGS.md 59).
    /// </remarks>
    protected override XPathException HandleIOError(string? uri, Exception err)
    {
        var e = base.HandleIOError(uri, err);
        return Encoding is null ? e : e.ReplacingErrorCode("FOUT1200", "FOUT1190");
    }
}
