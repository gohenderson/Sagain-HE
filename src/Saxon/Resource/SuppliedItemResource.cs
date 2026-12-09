// Ported from net/sf/saxon/resource/SuppliedItemResource.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Lib;
using Saxon.Om;

namespace Saxon.Resource;

/// <summary>
/// A resource whose item is supplied by a function, for an <see cref="ExplicitCollection"/>.
/// (Java <c>SuppliedItemResource</c>.)
/// </summary>
/// <param name="itemSupplier">What gives the item, each time it is asked.</param>
/// <param name="resourceUri">The resource's URI.</param>
public class SuppliedItemResource(Func<IItem?> itemSupplier, string? resourceUri) : IResource
{
    /// <inheritdoc/>
    public string? ResourceUri => resourceUri;

    /// <inheritdoc/>
    public IItem? GetItem() => itemSupplier();

    /// <inheritdoc/>
    public string? ContentType => null;
}
