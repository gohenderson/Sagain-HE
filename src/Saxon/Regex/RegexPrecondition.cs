// Ported from net/sf/saxon/regex/RegexPrecondition.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Regex;

/// <summary>
/// Something that must match somewhere in the input (at a fixed position, or at or after a
/// minimum one) for the regular expression to match: a cheap test made before the real match.
/// </summary>
internal sealed class RegexPrecondition(Operation op, int fixedPos, int minPos)
{
    public Operation Operation { get; } = op;

    public int FixedPosition { get; } = fixedPos;

    public int MinPosition { get; } = minPos;
}
