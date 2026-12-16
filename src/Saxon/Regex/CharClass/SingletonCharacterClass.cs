// Ported from net/sf/saxon/regex/charclass/SingletonCharacterClass.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Z;

namespace Sagain.Regex.CharClass;

/// <summary>A character class of one code point.</summary>
internal class SingletonCharacterClass(int codepoint) : ICharacterClass
{
    /// <inheritdoc/>
    public bool Test(int value) => value == Codepoint;

    /// <inheritdoc/>
    public bool IsDisjoint(ICharacterClass other) =>
        !(other ?? throw new ArgumentNullException(nameof(other))).Test(Codepoint);

    /// <summary>The code point.</summary>
    public int Codepoint { get; } = codepoint;

    /// <inheritdoc/>
    public IntSet GetIntSet() => new IntSingletonSet(Codepoint);
}
