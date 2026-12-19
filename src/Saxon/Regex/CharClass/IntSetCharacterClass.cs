// Ported from net/sf/saxon/regex/charclass/IntSetCharacterClass.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Z;

namespace Sagain.Regex.CharClass;

/// <summary>A character class given by a set of code points.</summary>
internal sealed class IntSetCharacterClass(IntSet intSet) : ICharacterClass
{
    private readonly IntSet _intSet = intSet ?? throw new ArgumentNullException(nameof(intSet));

    /// <inheritdoc/>
    public IntSet GetIntSet() => _intSet;

    /// <inheritdoc/>
    public bool Test(int value) => _intSet.Contains(value);

    /// <inheritdoc/>
    public bool IsDisjoint(ICharacterClass other) => other switch
    {
        IntSetCharacterClass set => _intSet.Intersect(set._intSet).IsEmpty,
        InverseCharacterClass => other.IsDisjoint(this),
        _ => false,
    };
}
