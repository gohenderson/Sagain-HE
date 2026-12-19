// Ported from net/sf/saxon/regex/charclass/CharacterClass.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Z;

namespace Sagain.Regex.CharClass;

/// <summary>A set of characters (code points) in a regular expression.</summary>
internal interface ICharacterClass : IIntPredicateProxy
{
    /// <summary>
    /// Whether this class and another certainly have no character in common. False means
    /// they may share one: the test is allowed to miss disjoint classes, never to claim one wrongly.
    /// </summary>
    bool IsDisjoint(ICharacterClass other);

    /// <summary>The characters as a set, or null if that isn't known.</summary>
    IntSet? GetIntSet();
}
