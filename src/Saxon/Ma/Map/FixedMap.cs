// Ported from net/sf/saxon/ma/map/FixedMap.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Sort;
using Sagain.Om;
using Sagain.Value;

namespace Sagain.Ma.Map;

/// <summary>A fixed map with keys of any type.</summary>
internal class FixedMap : AbstractFixedMap
{
    private readonly AtomicValue[] _keyArray;

    /// <summary>Creates the map.</summary>
    /// <param name="keys">The keys, in order.</param>
    /// <param name="values">The values, in the same order.</param>
    /// <param name="index">The index from keys to positions, or null to build it when needed.</param>
    /// <param name="specVersion">The XPath version whose rules decide whether keys are the same.</param>
    protected internal FixedMap(AtomicValue[] keys, IGroundedValue[] values, Dictionary<IAtomicMatchKey, int>? index, int specVersion)
    {
        System.Diagnostics.Debug.Assert(keys.Length == values.Length);
        _keyArray = keys;
        Values = values;
        Index = index;
        SpecVersion = specVersion;
    }

    /// <inheritdoc/>
    protected internal override AtomicValue GetKey(int position) => _keyArray[position];
}
