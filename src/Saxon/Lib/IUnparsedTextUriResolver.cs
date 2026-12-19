// Ported from net/sf/saxon/lib/UnparsedTextURIResolver.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Trans;

namespace Sagain.Lib;

/// <summary>Reads the text resources of <c>unparsed-text()</c> and its relatives.</summary>
internal interface IUnparsedTextUriResolver
{
    /// <summary>Opens a text resource.</summary>
    /// <param name="absoluteUri">The resource's absolute URI (a string here: the Java passes a <c>java.net.URI</c>).</param>
    /// <param name="encoding">The encoding asked for, or null to infer it.</param>
    /// <param name="config">The configuration.</param>
    /// <param name="fallback">Whether characters that can't be decoded become U+FFFD.</param>
    /// <returns>A reader of the text, or null to read it with the configuration's resource resolver.</returns>
    /// <exception cref="XPathException">It can't be read.</exception>
    TextReader? Resolve(string absoluteUri, string? encoding, Configuration config, bool fallback);
}
