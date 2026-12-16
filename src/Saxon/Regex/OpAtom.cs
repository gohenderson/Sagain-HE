// Ported from net/sf/saxon/regex/OpAtom.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Sort;
using Sagain.Regex.CharClass;
using Sagain.Str;
using Sagain.Z;

namespace Sagain.Regex;

/// <summary>A literal string.</summary>
internal sealed class OpAtom : Operation
{
    private readonly int _len;

    internal OpAtom(UnicodeString atom)
    {
        Atom = atom;
        _len = atom.Length32;
    }

    internal UnicodeString Atom { get; }

    public override int GetMatchLength() => _len;

    public override int MatchesEmptyString() => _len == 0 ? MatchesZlsAnywhere : MatchesZlsNever;

    public override ICharacterClass GetInitialCharacterClass(bool caseBlind)
    {
        if (_len == 0)
        {
            return EmptyCharacterClass.Instance;
        }
        if (caseBlind)
        {
            var ch = Atom.CodePointAt(0);
            var variants = CaseVariants.GetCaseVariants(ch);
            if (variants.Length > 0)
            {
                IntSet set = new IntHashSet(variants.Length);
                set.Add(ch);
                foreach (var v in variants)
                {
                    set.Add(v);
                }
                return new IntSetCharacterClass(set);
            }
        }
        return new SingletonCharacterClass(Atom.CodePointAt(0));
    }

    public override bool IsAllowedWithinLookbehind() => true;

    public override IIntIterator IterateMatches(REMatcher matcher, int position)
    {
        var input = matcher.Search;
        if (position + _len > input.Length)
        {
            return EmptyIntIterator.Instance;
        }
        if (matcher.Program.Flags.IsCaseIndependent)
        {
            for (var i = 0; i < _len; i++)
            {
                if (!REMatcher.EqualCaseBlind(input.CodePointAt(position + i), Atom.CodePointAt(i)))
                {
                    return EmptyIntIterator.Instance;
                }
            }
        }
        else
        {
            for (var i = 0; i < _len; i++)
            {
                if (input.CodePointAt(position + i) != Atom.CodePointAt(i))
                {
                    return EmptyIntIterator.Instance;
                }
            }
        }
        return new IntSingletonIterator(position + _len);
    }

    public override string Display() => Atom.ToString();
}
