// Ported from net/sf/saxon/expr/parser/OptimizerOptions.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;

namespace Saxon.Expr.Parser;

/// <summary>
/// Which optimizations are enabled: a set of flags, each also written as a letter (for
/// example "lvmt", the full set in Saxon-HE).
/// </summary>
public sealed class OptimizerOptions
{
    /// <summary>Loop lifting (letter l).</summary>
    public const int LoopLifting = 1;

    /// <summary>Extracting global variables (letter g).</summary>
    public const int ExtractGlobals = 2;

    /// <summary>Inlining variables (letter v).</summary>
    public const int InlineVariables = 4;

    /// <summary>Inlining functions (letter f).</summary>
    public const int InlineFunctions = 8;

    /// <summary>Indexing variables (letter x).</summary>
    public const int IndexVariables = 16;

    /// <summary>Creating keys (letter k).</summary>
    public const int CreateKeys = 32;

    /// <summary>No longer used: byte code generation (letter c).</summary>
    public const int ByteCodeNotUsed = 64;

    /// <summary>Common subexpression elimination (letter s).</summary>
    public const int CommonSubexpressions = 128;

    /// <summary>Miscellaneous rewrites (letter m).</summary>
    public const int Miscellaneous = 256;

    /// <summary>Optimizing <c>xsl:choose</c> into a switch (letter w).</summary>
    public const int Switch = 512;

    /// <summary>Just-in-time compilation of template rules (letter j).</summary>
    public const int Jit = 1024;

    /// <summary>Rule set optimization (letter r).</summary>
    public const int RuleSet = 2048;

    /// <summary>Caching regular expressions (letter e).</summary>
    public const int RegexCache = 4096;

    /// <summary>Replacing expressions that can only give an empty sequence (letter d).</summary>
    public const int VoidExpressions = 8192;

    /// <summary>Tail calls (letter t).</summary>
    public const int TailCalls = 16384;

    /// <summary>Constant folding (letter n).</summary>
    public const int ConstantFolding = 32768;

    /// <summary>Reordering predicates (letter p).</summary>
    public const int ReorderPredicates = 65536;

    /// <summary>The full set of optimizations in Saxon-HE: "lvmt".</summary>
    public static readonly OptimizerOptions FullHeOptimization = new("lvmt");

    /// <summary>Every optimization (Saxon-EE).</summary>
    public static readonly OptimizerOptions FullEeOptimization = new(-1);

    /// <summary>Creates the options from a set of flags.</summary>
    /// <param name="options">The flags, combined.</param>
    public OptimizerOptions(int options)
    {
        Options = options;
    }

    /// <summary>
    /// Creates the options from letters, such as "lvmt"; a leading "-" means every option
    /// except those listed.
    /// </summary>
    /// <param name="flags">The letters.</param>
    public OptimizerOptions(string flags)
    {
        if (flags is null)
        {
            throw new ArgumentNullException(nameof(flags));
        }
        var opt = 0;
        if (flags.StartsWith("-", StringComparison.Ordinal))
        {
            opt = -1;
            for (var i = 1; i < flags.Length; i++)
            {
                opt &= ~DecodeFlag(flags[i]);
            }
        }
        else
        {
            foreach (var c in flags)
            {
                opt |= DecodeFlag(c);
            }
        }
        Options = opt;
    }

    private static int DecodeFlag(char flag) => flag switch
    {
        'c' => ByteCodeNotUsed,
        'd' => VoidExpressions,
        'e' => RegexCache,
        'f' => InlineFunctions,
        'g' => ExtractGlobals,
        'j' => Jit,
        'k' => CreateKeys,
        'l' => LoopLifting,
        'm' => Miscellaneous,
        'n' => ConstantFolding,
        'p' => ReorderPredicates,
        'r' => RuleSet,
        's' => CommonSubexpressions,
        't' => TailCalls,
        'v' => InlineVariables,
        'w' => Switch,
        'x' => IndexVariables,
        _ => 0,
    };

    /// <summary>The options set in both.</summary>
    /// <param name="other">The other options.</param>
    public OptimizerOptions Intersect(OptimizerOptions other) =>
        new(Options & (other ?? throw new ArgumentNullException(nameof(other))).Options);

    /// <summary>The options set in either.</summary>
    /// <param name="other">The other options.</param>
    public OptimizerOptions Union(OptimizerOptions other) =>
        new(Options | (other ?? throw new ArgumentNullException(nameof(other))).Options);

    /// <summary>The options set here but not in <paramref name="other"/>.</summary>
    /// <param name="other">The other options.</param>
    public OptimizerOptions Except(OptimizerOptions other) =>
        new(Options & ~(other ?? throw new ArgumentNullException(nameof(other))).Options);

    /// <summary>The options as letters, in alphabetical order.</summary>
    public override string ToString()
    {
        var result = new StringBuilder();
        foreach (var (flag, letter) in Letters)
        {
            if (IsSet(flag))
            {
                result.Append(letter);
            }
        }
        return result.ToString();
    }

    private static readonly (int Flag, char Letter)[] Letters =
    {
        (VoidExpressions, 'd'), (RegexCache, 'e'), (InlineFunctions, 'f'), (ExtractGlobals, 'g'),
        (Jit, 'j'), (CreateKeys, 'k'), (LoopLifting, 'l'), (Miscellaneous, 'm'),
        (ConstantFolding, 'n'), (ReorderPredicates, 'p'), (RuleSet, 'r'), (CommonSubexpressions, 's'),
        (TailCalls, 't'), (InlineVariables, 'v'), (Switch, 'w'), (IndexVariables, 'x'),
    };

    /// <summary>Whether an option is set.</summary>
    /// <param name="option">The option, such as <see cref="LoopLifting"/>.</param>
    public bool IsSet(int option) => (Options & option) != 0;

    /// <summary>The flags, combined.</summary>
    public int Options { get; }
}
