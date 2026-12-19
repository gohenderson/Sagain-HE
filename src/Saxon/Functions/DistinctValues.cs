// Ported from net/sf/saxon/functions/DistinctValues.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Sort;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:distinct-values()</c>, with the collation bound.</summary>
internal class DistinctValues : CollatingFunctionFixed
{
    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var specVersion = RetainedStaticContext.PackageData.HostLanguageVersion;
        return new LazySequence(new DistinctIterator(arguments[0].Iterate(), StringCollator!, context, specVersion));
    }

    /// <summary>An iterator over the distinct values of a sequence, in order of first appearance.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:Nested types should not be visible", Justification = "Keeps the Java's structure: DistinctValues.DistinctIterator.")]
    public class DistinctIterator : ISequenceIterator
    {
        private readonly ISequenceIterator _base;
        private readonly IStringCollator _collator;
        private readonly IXPathContext _context;
        private readonly HashSet<IAtomicMatchKey> _lookup = new();
        private Action? _onDuplicates;
        private readonly int _specVersion;

        /// <summary>Creates the iterator.</summary>
        /// <param name="base">The values.</param>
        /// <param name="collator">The collation for strings.</param>
        /// <param name="context">The dynamic context (for the implicit timezone).</param>
        /// <param name="specVersion">The XPath version times ten.</param>
        public DistinctIterator(ISequenceIterator @base, IStringCollator collator, IXPathContext context, int specVersion)
        {
            _base = @base ?? throw new ArgumentNullException(nameof(@base));
            _collator = collator ?? throw new ArgumentNullException(nameof(collator));
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _specVersion = specVersion;
        }

        /// <inheritdoc/>
        public IItem? Next()
        {
            var implicitTimezone = _context.ImplicitTimezone;
            while (true)
            {
                var nextBase = (AtomicValue?)_base.Next();
                if (nextBase is null)
                {
                    return null;
                }
                var key = nextBase.IsNaN
                    ? AtomicSortComparer.CollationKeyNaN
                    : nextBase.GetXPathMatchKey(_collator, implicitTimezone, _specVersion)!;
                if (_lookup.Add(key))
                {
                    return nextBase;
                }
                _onDuplicates?.Invoke();
            }
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            _base.Dispose();
            GC.SuppressFinalize(this);
        }

        /// <summary>Sets an action to take whenever a duplicate is found.</summary>
        /// <param name="onDuplicates">The action.</param>
        public void NotifyDuplicates(Action onDuplicates) => _onDuplicates = onDuplicates;
    }
}
