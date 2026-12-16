// Ported from net/sf/saxon/expr/PlaceHolder.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Parser;
using Sagain.Trace;

namespace Sagain.Expr;

/// <summary>
/// A <c>?</c> argument in a partial function application, such as <c>substring(?, 2)</c>: never
/// evaluated, it only marks where an argument of the new function goes.
/// </summary>
internal class PlaceHolder : PseudoExpression
{
    /// <summary>Creates the placeholder.</summary>
    /// <param name="placeHolderSequence">Its position among the placeholders of the call, from 0.</param>
    public PlaceHolder(int placeHolderSequence)
    {
        PlaceHolderSequence = placeHolderSequence;
    }

    /// <summary>Its position among the placeholders of the call, from 0.</summary>
    public int PlaceHolderSequence { get; }

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings) => new PlaceHolder(PlaceHolderSequence);

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        // no action
    }
}
