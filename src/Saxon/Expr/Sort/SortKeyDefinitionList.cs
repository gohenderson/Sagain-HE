// Ported from net/sf/saxon/expr/sort/SortKeyDefinitionList.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Collections;
using Saxon.Expr.Parser;
using Saxon.Trace;

namespace Saxon.Expr.Sort;

/// <summary>The sort keys of a sort, held as one operand.</summary>
/// <param name="sortKeyDefinitions">The sort keys, most significant first.</param>
internal class SortKeyDefinitionList(SortKeyDefinition[] sortKeyDefinitions) : PseudoExpression, IEnumerable<SortKeyDefinition>
{
    private readonly SortKeyDefinition[] _sortKeyDefinitions = sortKeyDefinitions ?? throw new ArgumentNullException(nameof(sortKeyDefinitions));

    /// <inheritdoc/>
    public override IEnumerable<Operand> Operands() =>
        _sortKeyDefinitions.Select(skd => new Operand(this, skd, OperandRole.Inspect)).ToList();

    /// <inheritdoc/>
    public override bool IsLiftable(bool forStreaming) => false;

    /// <summary>How many sort keys there are.</summary>
    public int Size => _sortKeyDefinitions.Length;

    /// <summary>The sort key at a position.</summary>
    /// <param name="i">The position, from 0.</param>
    public SortKeyDefinition GetSortKeyDefinition(int i) => _sortKeyDefinitions[i];

    /// <inheritdoc/>
    public IEnumerator<SortKeyDefinition> GetEnumerator() => ((IEnumerable<SortKeyDefinition>)_sortKeyDefinitions).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings) =>
        new SortKeyDefinitionList(_sortKeyDefinitions.Select(s => s.CopyDefinition(rebindings)).ToArray());

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        foreach (var skd in _sortKeyDefinitions)
        {
            skd.Export(output);
        }
    }
}
