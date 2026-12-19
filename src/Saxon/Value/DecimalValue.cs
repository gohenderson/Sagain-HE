// Ported from net/sf/saxon/value/DecimalValue.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Numerics;
using Sagain.Type;

namespace Sagain.Value;

/// <summary>
/// An xs:decimal. Decimals that are also integers are <see cref="IntegerValue"/>s; every other
/// decimal is a <see cref="BigDecimalValue"/>.
/// </summary>
internal abstract class DecimalValue : NumericValue
{
    /// <summary>Creates a decimal with the given type.</summary>
    protected DecimalValue(IAtomicMetadata typeLabel)
        : base(typeLabel)
    {
    }

    /// <summary>The value as a decimal; never fails for a decimal.</summary>
    public abstract override BigDecimal ToBigDecimal();
}
