// Ported from net/sf/saxon/regex/charclass/InverseCharacterClass.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Z;

namespace Sagain.Regex.CharClass;

/// <summary>The characters not in another class.</summary>
internal sealed class InverseCharacterClass(ICharacterClass complement) : ICharacterClass
{
    /// <summary>The class this is the inverse of.</summary>
    public ICharacterClass Complement { get; } = complement ?? throw new ArgumentNullException(nameof(complement));

    /// <inheritdoc/>
    public bool Test(int value) => !Complement.Test(value);

    /// <summary>True only for the class this is the inverse of.</summary>
    public bool IsDisjoint(ICharacterClass other) => other == Complement;

    /// <inheritdoc/>
    public IntSet? GetIntSet()
    {
        var comp = Complement.GetIntSet();
        return comp is null ? null : new IntComplementSet(Complement.GetIntSet()!);
    }
}
