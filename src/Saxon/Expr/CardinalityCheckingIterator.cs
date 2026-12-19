// Ported from net/sf/saxon/expr/CardinalityCheckingIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Tree.Iter;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>
/// Checks that a sequence has the required cardinality as it is read: the first two items are
/// read ahead when the iterator is created, so a wrong number of items fails at once.
/// </summary>
internal sealed class CardinalityCheckingIterator : ISequenceIterator
{
    private readonly ISequenceIterator _base;
    private readonly ILocation? _locator;
    private readonly IItem? _first;
    private readonly IItem? _second;
    private int _position;

    /// <summary>Creates the iterator, checking the first two items.</summary>
    /// <param name="base">The sequence.</param>
    /// <param name="requiredCardinality">The required cardinality.</param>
    /// <param name="roleSupplier">Describes the sequence's role, for error messages.</param>
    /// <param name="locator">Where the check is, for error messages.</param>
    /// <exception cref="XPathException">The sequence has the wrong number of items.</exception>
    public CardinalityCheckingIterator(ISequenceIterator @base, int requiredCardinality,
                                       Func<RoleDiagnostic> roleSupplier, ILocation? locator)
    {
        _base = @base ?? throw new ArgumentNullException(nameof(@base));
        if (roleSupplier is null)
        {
            throw new ArgumentNullException(nameof(roleSupplier));
        }
        _locator = locator;
        _first = @base.Next();
        if (_first is null)
        {
            var role = roleSupplier();
            if (!Value.Cardinality.AllowsZero(requiredCardinality))
            {
                throw TypeError("An empty sequence is not allowed as the " + role.Message, role.ErrorCode);
            }
        }
        else
        {
            if (requiredCardinality == StaticProperty.Empty)
            {
                var role = roleSupplier();
                throw TypeError("The only value allowed for the " + role.Message + " is an empty sequence", role.ErrorCode);
            }
            _second = @base.Next();
            if (_second is not null && !Value.Cardinality.AllowsMany(requiredCardinality))
            {
                var role = roleSupplier();
                throw TypeError("A sequence of more than one item {" +
                                CardinalityChecker.DepictSequenceStart(new TwoItemIterator(_first, _second), 2) +
                                "} is not allowed as the " + role.Message, role.ErrorCode);
            }
        }
    }

    /// <inheritdoc/>
    public IItem? Next()
    {
        if (_position < 2)
        {
            if (_position == 0)
            {
                var current = _first;
                _position = _first is null ? -1 : 1;
                return current;
            }
            if (_position == 1)
            {
                var current = _second;
                _position = _second is null ? -1 : 2;
                return current;
            }
            // _position == -1: the end has been reached.
            return null;
        }
        var nextBase = _base.Next();
        if (nextBase is null)
        {
            _position = -1;
        }
        else
        {
            _position++;
        }
        return nextBase;
    }

    /// <inheritdoc/>
    public void Dispose() => _base.Dispose();

    private XPathException TypeError(string message, string errorCode) =>
        new(message, errorCode, _locator)
        {
            IsTypeError = !errorCode.StartsWith("FORG", StringComparison.Ordinal),
        };
}
