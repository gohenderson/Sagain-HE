// Ported from net/sf/saxon/functions/IndexOf.java (Saxon-HE 13.1).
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

/// <summary>The function <c>fn:index-of()</c>, with the collation bound.</summary>
internal class IndexOf : CollatingFunctionFixed
{
    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        var seq = arguments[0].Iterate();
        var val = (AtomicValue)arguments[1].Head()!;
        if (val.IsNaN)
        {
            return EmptySequence.Instance;
        }
        return SequenceTool.ToLazySequence(new IndexIterator(seq, val, StringCollator!, context.ImplicitTimezone,
                                                             RetainedStaticContext.PackageData.HostLanguageVersion));
    }

    private sealed class IndexIterator : ISequenceIterator
    {
        private int _index;
        private readonly ISequenceIterator _base;
        private readonly Func<AtomicValue, bool> _matcher;

        public IndexIterator(ISequenceIterator @base, AtomicValue key, IStringCollator collator, int implicitTimezone, int specVersion)
        {
            _base = @base;
            var searchKey = key.GetXPathMatchKey(collator, implicitTimezone, specVersion);
            _matcher = av => Equals(av.GetXPathMatchKey(collator, implicitTimezone, specVersion), searchKey);
        }

        public void Dispose() => _base.Dispose();

        public IItem? Next()
        {
            AtomicValue? baseItem;
            while ((baseItem = (AtomicValue?)_base.Next()) is not null)
            {
                _index++;
                if (!baseItem.IsNaN && _matcher(baseItem))
                {
                    return new Int64Value(_index);
                }
            }
            return null;
        }
    }
}
