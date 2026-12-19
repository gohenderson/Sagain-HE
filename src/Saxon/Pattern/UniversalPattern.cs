// Ported from net/sf/saxon/pattern/UniversalPattern.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Type;

namespace Sagain.Pattern;

/// <summary>The pattern <c>.</c>, which matches any item.</summary>
internal class UniversalPattern : MatchPattern
{
    /// <summary>Creates the pattern, with priority -1.</summary>
    public UniversalPattern() => SetPriority(-1);

    /// <inheritdoc/>
    public override bool Matches(IItem item, IXPathContext context) => true;

    /// <inheritdoc/>
    public override UType UType => UType.Any;

    /// <inheritdoc/>
    public override IItemType ItemType => AnyItemType.Instance;

    /// <inheritdoc/>
    public override string Reconstruct() => ".";

    /// <inheritdoc/>
    protected override bool EqualsExpression(Expression other) => other is UniversalPattern;

    /// <inheritdoc/>
    protected override int ComputeHashCode() => 0x7aeccea8;

    /// <inheritdoc/>
    public override MatchPattern CopyPattern(RebindingMap rebindings) => this;

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("p.any");
        output.EndElement();
    }
}
