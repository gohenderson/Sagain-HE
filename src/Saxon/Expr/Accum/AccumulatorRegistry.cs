// Ported from net/sf/saxon/expr/accum/AccumulatorRegistry.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using System.Collections.Concurrent;
using Sagain.Functions;
using Sagain.Om;
using Sagain.Style;
using Sagain.Value;

namespace Sagain.Expr.Accum;

/// <summary>The accumulators declared in a package, by name.</summary>
internal class AccumulatorRegistry
{
    /// <summary>The accumulators, by name.</summary>
    protected ConcurrentDictionary<StructuredQName, Accumulator> AccumulatorsByName { get; } = new();

    /// <summary>
    /// The accumulators named in a <c>use-accumulators</c> attribute: a list of names, or
    /// <c>#all</c>.
    /// </summary>
    /// <param name="useAccumulatorsAtt">The attribute's value.</param>
    /// <param name="styleElement">The element it's on, for reporting errors (XTSE3300).</param>
    public ISet<Accumulator> GetUsedAccumulators(string useAccumulatorsAtt, StyleElement styleElement)
    {
        if (styleElement is null)
        {
            throw new ArgumentNullException(nameof(styleElement));
        }
        var accumulators = new HashSet<Accumulator>();
        var attNames = Whitespace.Trim(useAccumulatorsAtt) ?? "";
        var tokens = System.Text.RegularExpressions.Regex.Split(attNames, "[ \t\r\n]+");
        if (tokens.Length == 1 && tokens[0] == "#all")
        {
            foreach (var acc in AllAccumulators)
            {
                accumulators.Add(acc);
            }
        }
        else if (tokens.Length == 1 && tokens[0].Length == 0)
        {
            // no accumulators
        }
        else
        {
            var names = new List<StructuredQName>(tokens.Length);
            foreach (var token in tokens)
            {
                if (token == "#all")
                {
                    styleElement.CompileErrorInAttribute(
                        "If use-accumulators contains the token '#all', it must be the only token", "XTSE3300", "use-accumulators");
                    break;
                }
                var name = styleElement.MakeQName(token, "XTSE3300", "use-accumulators");
                if (names.Contains(name))
                {
                    // The attribute name is misspelt (sic) in the Java too; it only labels the location.
                    styleElement.CompileErrorInAttribute(
                        "Duplicate QName in use-accumulators attribute: " + token, "XTSE3300", "use-accumuators");
                    break;
                }
                var acc = GetAccumulator(name);
                if (acc is null)
                {
                    styleElement.CompileErrorInAttribute("Unknown accumulator name: " + token, "XTSE3300", "use-accumulators");
                    break;
                }
                names.Add(name);
                accumulators.Add(acc);
            }
        }
        return accumulators;
    }

    /// <summary>Registers an accumulator.</summary>
    /// <param name="acc">The accumulator.</param>
    public void AddAccumulator(Accumulator acc)
    {
        if ((acc ?? throw new ArgumentNullException(nameof(acc))).AccumulatorName is { } name)
        {
            AccumulatorsByName[name] = acc;
        }
    }

    /// <summary>The accumulator of a name, or null.</summary>
    /// <param name="name">The name.</param>
    public Accumulator? GetAccumulator(StructuredQName name) =>
        AccumulatorsByName.TryGetValue(name ?? throw new ArgumentNullException(nameof(name)), out var acc) ? acc : null;

    /// <summary>All the accumulators.</summary>
    public IEnumerable<Accumulator> AllAccumulators => AccumulatorsByName.Values;

    /// <summary>
    /// The value of an accumulator for a node being streamed, or null if the node isn't being
    /// streamed (always, in Saxon-HE).
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="accumulator">The accumulator.</param>
    /// <param name="phase">Before or after the node.</param>
    public virtual ISequence? GetStreamingAccumulatorValue(INodeInfo node, Accumulator accumulator, AccumulatorFn.Phase phase) => null;
}
