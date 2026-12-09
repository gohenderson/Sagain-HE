// Ported from net/sf/saxon/functions/registry/XSLT30FunctionSet.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr;
using Saxon.Type;
using Saxon.Type.GNode;
using Saxon.Value;

namespace Saxon.Functions.Registry;

/// <summary>
/// The functions available in XSLT 3.0: XPath 3.1's and XSLT's own. Built-in functions that
/// the optimizer calls are made from this set, as in the Java.
/// </summary>
/// <remarks>XSLT functions not ported yet are registered as <see cref="BuiltInFunctionSet.NotPorted"/>.</remarks>
public sealed class Xslt30FunctionSet : BuiltInFunctionSet
{
    /// <summary>The function set.</summary>
    public static Xslt30FunctionSet Instance { get; } = new();

    private Xslt30FunctionSet()
    {
        ImportFunctionSet(XPath31FunctionSet.Instance);

        Register("accumulator-after", 1, e => e.Populate(() => new AccumulatorFn.AccumulatorAfter(), AnyItemType.Instance, Star, Late | CItem)
                .Arg(0, BuiltInAtomicType.String, One, null));

        Register("accumulator-before", 1, e => e.Populate(() => new AccumulatorFn.AccumulatorBefore(), AnyItemType.Instance, Star, Late | CItem)
                .Arg(0, BuiltInAtomicType.String, One, null));

        Register("available-system-properties", 0, e => e.Populate(() => new AvailableSystemProperties(), BuiltInAtomicType.QName, Star, Late));

        Register("current", 0, e => e.Populate(() => new Current(), AnyItemType.Instance, One, Late));

        Register("current-group", 0, e => e.Populate(() => new CurrentGroup(), AnyItemType.Instance, Star, Late));

        Register("current-grouping-key", 0, e => e.Populate(() => new CurrentGroupingKey(), BuiltInAtomicType.AnyAtomic, Star, Late));
        Register("current-output-uri", 0, e => e.Populate(() => new CurrentOutputUri(), BuiltInAtomicType.AnyUri, Opt, Late));

        Register("current-merge-group", 0, e => e.Populate(() => new CurrentMergeGroup(), AnyItemType.Instance, Star, Late));

        Register("current-merge-group", 1, e => e.Populate(() => new CurrentMergeGroup(), AnyItemType.Instance, Star, Late)
                .Arg(0, BuiltInAtomicType.String, One, null));

        Register("current-merge-key", 0, e => e.Populate(() => new CurrentMergeKey(), BuiltInAtomicType.AnyAtomic, Star, Late));

        Register("document", 1, e => e.Populate(() => new DocumentFn(), AnyXNodeType.Instance, Star, Base | Late | Uo)
                .Arg(0, AnyItemType.Instance, Star, null));

        Register("document", 2, e => e.Populate(() => new DocumentFn(), AnyXNodeType.Instance, Star, Base | Late | Uo)
                .Arg(0, AnyItemType.Instance, Star, null)
                .Arg(1, AnyXNodeType.Instance, One, null));

        Register("element-available", 1, e => e.Populate(() => new ElementAvailable(), BuiltInAtomicType.Boolean, One, Ns)
                .Arg(0, BuiltInAtomicType.String, One, null));

        Register("function-available", 1, e => e.Populate(() => new FunctionAvailable(), BuiltInAtomicType.Boolean, One, Ns | Late)
                .Arg(0, BuiltInAtomicType.String, One, null));

        Register("function-available", 2, e => e.Populate(() => new FunctionAvailable(), BuiltInAtomicType.Boolean, One, Ns | Late)
                .Arg(0, BuiltInAtomicType.String, One, null)
                .Arg(1, BuiltInAtomicType.Integer, One, null));

        Register("key", 2, e => e.Populate(() => new KeyFn(), AnyXNodeType.Instance, Star, CDoc | Ns | Late)
                .Arg(0, BuiltInAtomicType.String, One, null)
                .Arg(1, BuiltInAtomicType.AnyAtomic, Star, Empty));

        Register("key", 3, e => e.Populate(() => new KeyFn(), AnyXNodeType.Instance, Star, Ns | Late)
                .Arg(0, BuiltInAtomicType.String, One, null)
                .Arg(1, BuiltInAtomicType.AnyAtomic, Star, Empty)
                .Arg(2, AnyXNodeType.Instance, One, null));

        Register("regex-group", 1, e => e.Populate(() => new RegexGroup(), BuiltInAtomicType.String, One, Late | Side)
                .Arg(0, BuiltInAtomicType.Integer, One, null));
        // Mark it as having side-effects to prevent loop-lifting

        Register("stream-available", 1, e => e.Populate(() => new StreamAvailable(), BuiltInAtomicType.Boolean, One, Late)
                .Arg(0, BuiltInAtomicType.String, Opt, null));

        Register("system-property", 1, e => e.Populate(() => new SystemProperty(), BuiltInAtomicType.String, One, Ns | Late)
                .Arg(0, BuiltInAtomicType.String, One, null));

        Register("type-available", 1, e => e.Populate(() => new TypeAvailable(), BuiltInAtomicType.Boolean, One, Ns)
                .Arg(0, BuiltInAtomicType.String, One, null));

        Register("unparsed-entity-public-id", 1, e => e.Populate(() => new UnparsedEntity.UnparsedEntityPublicId(), BuiltInAtomicType.String, One, CDoc | Late)
                .Arg(0, BuiltInAtomicType.String, One, null));

        Register("unparsed-entity-public-id", 2, e => e.Populate(() => new UnparsedEntity.UnparsedEntityPublicId(), BuiltInAtomicType.String, One, 0)
                .Arg(0, BuiltInAtomicType.String, One, null)
                .Arg(1, AnyXNodeType.Instance, One, null));

        Register("unparsed-entity-uri", 1, e => e.Populate(() => new UnparsedEntity.UnparsedEntityUri(), BuiltInAtomicType.AnyUri, One, CDoc | Late)
                .Arg(0, BuiltInAtomicType.String, One, null));

        Register("unparsed-entity-uri", 2, e => e.Populate(() => new UnparsedEntity.UnparsedEntityUri(), BuiltInAtomicType.AnyUri, One, 0)
                .Arg(0, BuiltInAtomicType.String, One, null)
                .Arg(1, AnyXNodeType.Instance, One, null));
    }
}
