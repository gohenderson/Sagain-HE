// Ported from net/sf/saxon/resource/FailedResource.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Lib;
using Sagain.Om;
using Sagain.Trans;

namespace Sagain.Resource;

/// <summary>
/// A resource that couldn't be read: reading it raises the error. (Java <c>FailedResource</c>.)
/// </summary>
/// <param name="uri">The resource's URI.</param>
/// <param name="error">The error.</param>
internal class FailedResource(string? uri, XPathException error) : IResource
{
    /// <inheritdoc/>
    public string? ContentType => null;

    /// <inheritdoc/>
    public string? ResourceUri => uri;

    /// <inheritdoc/>
    /// <exception cref="XPathException">Always: the error.</exception>
    public IItem? GetItem() => throw Error;

    /// <summary>The error.</summary>
    public XPathException Error { get; } = error;
}
