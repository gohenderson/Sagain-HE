// Ported from net/sf/saxon/functions/hof/RandomNumberGenerator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Ma.Map;
using Sagain.Numerics;
using Sagain.Om;
using Sagain.Str;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Functions.Hof;

/// <summary>
/// The function <c>fn:random-number-generator()</c>, with no arguments or a seed: a map with a
/// random <c>number</c>, a <c>next</c> function that gives the next such map, and a
/// <c>permute</c> function that shuffles a sequence. The numbers are Java's
/// <c>java.util.Random</c>'s (<see cref="JavaRandom"/>), so a seed gives the Java's answers.
/// </summary>
internal class RandomNumberGenerator : SystemFunction
{
    /// <summary>
    /// The result type: <c>record(number as xs:double, next as function() as map(xs:string, item()),
    /// permute as function(item()*) as item()*, *)</c> (the precise type of <c>next</c> is recursive).
    /// </summary>
    public static readonly RecordType ReturnType = RecordType.Extensible(
        new RecordType.Field("number", BuiltInAtomicType.Double.One(), false),
        new RecordType.Field("next",
            SequenceType.MakeOne(new SpecificFunctionType(
                SequenceType.MakeOne(new MapType(BuiltInAtomicType.String, SequenceType.SingleItem)))),
            false),
        new RecordType.Field("permute",
            SequenceType.MakeOne(new SpecificFunctionType(SequenceType.AnySequence, SequenceType.AnySequence)),
            false));

    private static readonly Shape GeneratorShape = new(new Twine8("number"), new Twine8("next"), new Twine8("permute"));

    private static ShapedMap Generator(long seed)
    {
        var random = new JavaRandom(seed);
        var number = random.NextDouble();
        var nextSeed = random.NextLong();
        return GeneratorShape.Make(
            new DoubleValue(number),
            new SimpleLazyFunction(() => Generator(nextSeed), SequenceType.MakeOne(ReturnType)),
            new SimpleUnaryFunction(input =>
            {
                using var iterator = input.Iterate();
                var output = new List<IItem>();
                var rand = new JavaRandom(nextSeed);
                while (iterator.Next() is { } item)
                {
                    output.Insert(rand.NextInt(output.Count + 1), item);
                }
                return new SequenceExtent<IItem>(output);
            }, SequenceType.AnySequence, SequenceType.AnySequence));
    }

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        long seed;
        if (arguments.Length == 0)
        {
            // the seed must be the same throughout an execution scope
            seed = context.CurrentDateTime.RandomSeed();
        }
        else
        {
            var val = (AtomicValue?)arguments[0].Head();
            // See Saxon bug 7143: the hash code of the string value is the same in every run.
            seed = val is null ? context.CurrentDateTime.RandomSeed() : val.UnicodeStringValue.GetHashCode();
        }
        return Generator(seed);
    }
}
