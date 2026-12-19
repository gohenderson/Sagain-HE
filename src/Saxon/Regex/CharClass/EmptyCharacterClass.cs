// Ported from net/sf/saxon/regex/charclass/EmptyCharacterClass.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Z;

namespace Sagain.Regex.CharClass;

/// <summary>The class of no characters.</summary>
internal sealed class EmptyCharacterClass : ICharacterClass
{
    private EmptyCharacterClass()
    {
    }

    /// <summary>The single instance (Java: <c>getInstance()</c>).</summary>
    public static EmptyCharacterClass Instance { get; } = new();

    /// <summary>The class of every character (Java: <c>getComplement()</c>).</summary>
    public static ICharacterClass Complement { get; } = new InverseCharacterClass(Instance);

    /// <inheritdoc/>
    public bool Test(int value) => false;

    /// <summary>True: the empty class has nothing in common with any class, itself included.</summary>
    public bool IsDisjoint(ICharacterClass other) => true;

    /// <inheritdoc/>
    public IntSet GetIntSet() => IntEmptySet.Instance;
}
