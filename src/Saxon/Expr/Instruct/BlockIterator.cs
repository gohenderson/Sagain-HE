// Ported from net/sf/saxon/expr/instruct/BlockIterator.java and
// net/sf/saxon/expr/instruct/Block.java (BlockElaborator.BlockIterator) (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;

namespace Sagain.Expr.Instruct;

/// <summary>Iterates over the results of the operands of a <see cref="Block"/>, one after another.</summary>
internal class BlockIterator : AbstractBlockIterator
{
    private readonly IReadOnlyList<Operand> _operanda;
    private readonly IXPathContext _context;

    /// <summary>Creates the iterator.</summary>
    /// <param name="operanda">The block's operands.</param>
    /// <param name="context">The dynamic context.</param>
    public BlockIterator(IReadOnlyList<Operand> operanda, IXPathContext context)
        : base((operanda ?? throw new ArgumentNullException(nameof(operanda))).Count)
    {
        _operanda = operanda;
        _context = context;
    }

    /// <inheritdoc/>
    public override ISequenceIterator GetNthChildIterator(int n) => _operanda[n].ChildExpression.Iterate(_context);
}
