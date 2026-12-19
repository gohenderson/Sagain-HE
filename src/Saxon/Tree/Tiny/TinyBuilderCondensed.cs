// Ported from net/sf/saxon/tree/tiny/TinyBuilderCondensed.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;
using Sagain.Om;

namespace Sagain.Tree.Tiny;

/// <summary>
/// A tiny tree builder that saves space by sharing equal attribute values.
/// </summary>
/// <remarks>
/// Java's version also has a <c>textValues</c> table meant for sharing equal text nodes, but the
/// code that used it is commented out in Saxon-HE 13.1, so the table is left out here.
/// </remarks>
internal class TinyBuilderCondensed : TinyBuilder
{
    /// <summary>Creates a condensed tiny tree builder.</summary>
    /// <param name="pipe">The pipeline leading up to this builder.</param>
    public TinyBuilderCondensed(PipelineConfiguration pipe)
        : base(pipe)
    {
    }

    /// <inheritdoc/>
    protected override string TreeKind => "condensed tiny";

    /// <inheritdoc/>
    protected override string GetAttValue(AttributeInfo att) => string.Intern(base.GetAttValue(att));
}
