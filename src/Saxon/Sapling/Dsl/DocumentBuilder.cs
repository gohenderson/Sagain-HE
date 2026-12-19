// Ported from net/sf/saxon/sapling/dsl/DocumentBuilder.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Sagain.Sapling.Dsl;

/// <summary>
/// The builder a <see cref="DocumentDsl"/> definition is given: it adds children to a sapling
/// document. Not to be confused with <see cref="Sagain.Api.DocumentBuilder"/>, which keeps its Java name
/// too.
/// </summary>
internal class DocumentBuilder : CommonBuilder<DocumentBuilder>
{
    private string? _defaultNamespace;

    /// <summary>Creates a builder that adds children to a document.</summary>
    /// <param name="document">The document to start from.</param>
    public DocumentBuilder(SaplingDocument document)
    {
        Result = document ?? throw new ArgumentNullException(nameof(document));
    }

    /// <summary>The document built so far. (Java <c>getResult()</c>.)</summary>
    public SaplingDocument Result { get; private set; }

    /// <inheritdoc/>
    public override void Append(SaplingNode node) => Result = Result.WithChild(node);

    /// <inheritdoc/>
    public override DocumentBuilder Builder() => this;

    /// <inheritdoc/>
    public override DocumentBuilder DefaultNs(string? uri)
    {
        _defaultNamespace = uri;
        return this;
    }

    /// <inheritdoc/>
    public override string? DefaultNamespace => _defaultNamespace;
}
