// Ported from net/sf/saxon/regex/OpNothing.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Z;

namespace Saxon.Regex;

/// <summary>Matches the empty string.</summary>
internal sealed class OpNothing : Operation
{
    public override IIntIterator IterateMatches(REMatcher matcher, int position) => new IntSingletonIterator(position);

    public override int MatchesEmptyString() => MatchesZlsAnywhere;

    public override int GetMatchLength() => 0;

    public override string Display() => "()";
}
