// Ported from net/sf/saxon/regex/charclass/PredicateCharacterClass.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Z;

namespace Sagain.Regex.CharClass;

/// <summary>A character class given by a test on each code point.</summary>
internal sealed class PredicateCharacterClass(Func<int, bool> predicate) : ICharacterClass
{
    private readonly Func<int, bool> _predicate = predicate ?? throw new ArgumentNullException(nameof(predicate));

    /// <inheritdoc/>
    public bool Test(int value) => _predicate(value);

    /// <inheritdoc/>
    public bool IsDisjoint(ICharacterClass other) => other is InverseCharacterClass && other.IsDisjoint(this);

    /// <summary>Null: the members aren't known.</summary>
    public IntSet? GetIntSet() => null;
}
