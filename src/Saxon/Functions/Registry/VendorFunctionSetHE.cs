// Ported from net/sf/saxon/functions/registry/VendorFunctionSetHE.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr;
using Saxon.Expr.Parser;
using Saxon.Ma.Zeno;
using Saxon.Om;
using Saxon.Trans;
using Saxon.Type;
using Saxon.Type.GNode;
using Saxon.Value;

namespace Saxon.Functions.Registry;

/// <summary>Saxon's own functions in the <c>saxon:</c> namespace that Saxon-HE has.</summary>
/// <remarks>
/// <c>saxon:dynamic-error-info</c> (for XSLT's and XQuery's try/catch), <c>saxon:doc#2</c> and
/// <c>saxon:map-untyped-contains</c> (which need maps) are registered as
/// <see cref="BuiltInFunctionSet.NotPorted"/>.
/// </remarks>
public sealed class VendorFunctionSetHE : BuiltInFunctionSet
{
    /// <summary>The function set.</summary>
    public static VendorFunctionSetHE Instance { get; } = new();

    private VendorFunctionSetHE()
    {
        // Test whether supplied argument is equal to an integer
        Register("is-whole-number", 1, e => e.Populate(() => new IsWholeNumberFn(), BuiltInAtomicType.Boolean, One, 0)
                .Arg(0, NumericType.Instance, Opt, Empty));

        // Evaluate the value of a try-catch variable such as $err:code
        Register("dynamic-error-info", 1, NotPorted("try/catch (XSLT and XQuery)"));

        // Variant of the doc() function with an options parameter
        Register("doc", 2, NotPorted("maps, for its options"));

        // Ask whether the supplied element node has any local namespace declarations
        Register("has-local-namespaces", 1, e => e.Populate(() => new HasLocalNamespaces(), BuiltInAtomicType.Boolean, One, 0)
                .Arg(0, NodeKindType.Element, One, null));

        // Ask whether the supplied element node has consistent in scope namespaces throughout its subtree
        Register("has-uniform-namespaces", 1, e => e.Populate(() => new HasUniformNamespaces(), BuiltInAtomicType.Boolean, One, 0)
                .Arg(0, NodeKindType.Element, One, null));

        // Function analogous to map:contains except in the way it handles untyped key values
        Register("map-untyped-contains", 2, NotPorted("maps"));

        Register("yes-no-boolean", 1, e => e.Populate(() => new YesNoBoolean(), BuiltInAtomicType.Boolean, One, 0)
                .Arg(0, BuiltInAtomicType.String, One, null));

        Register("concatenate-sequences", 2, e => e.Populate(() => new ConcatenateSequences(), AnyItemType.Instance, Star, 0)
                .Arg(0, AnyItemType.Instance, Star, null)
                .Arg(1, AnyItemType.Instance, Star, null));
    }

    /// <inheritdoc/>
    public override NamespaceUri Namespace => NamespaceUri.Saxon;

    /// <inheritdoc/>
    public override string ConventionalPrefix => "saxon";

    /// <summary><c>saxon:is-whole-number()</c>: whether a number equals an integer.</summary>
    public class IsWholeNumberFn : SystemFunction
    {
        /// <inheritdoc/>
        public override Expression? MakeOptimizedFunctionCall(ExpressionVisitor visitor, ContextItemStaticInfo contextInfo,
                                                              params Expression[] arguments)
        {
            if (arguments is null)
            {
                throw new ArgumentNullException(nameof(arguments));
            }
            if (ReferenceEquals(arguments[0].ItemType.PrimitiveItemType, BuiltInAtomicType.Integer))
            {
                return Literal.MakeLiteral(BooleanValue.True);
            }
            return null;
        }

        /// <inheritdoc/>
        public override ISequence Call(IXPathContext context, ISequence[] arguments)
        {
            if (arguments is null)
            {
                throw new ArgumentNullException(nameof(arguments));
            }
            var val = (NumericValue?)arguments[0].Head();
            return BooleanValue.Get(val is not null && val.IsWholeNumber);
        }
    }

    /// <summary><c>saxon:has-local-namespaces()</c>: whether an element declares namespaces of its own.</summary>
    public class HasLocalNamespaces : SystemFunction
    {
        /// <inheritdoc/>
        public override ISequence Call(IXPathContext context, ISequence[] arguments)
        {
            if (arguments is null)
            {
                throw new ArgumentNullException(nameof(arguments));
            }
            var child = (INodeInfo)arguments[0].Head()!;
            var parent = child.Parent;
            return BooleanValue.Get(
                parent is null || parent.NodeKind == SaxonType.Document ||
                !ReferenceEquals(child.AllNamespaces, ((INodeInfo)parent).AllNamespaces));
        }
    }

    /// <summary>
    /// <c>saxon:has-uniform-namespaces()</c>: whether an element's in-scope namespaces are the
    /// same throughout its subtree. As in the Java, for now always false.
    /// </summary>
    public class HasUniformNamespaces : SystemFunction
    {
        /// <inheritdoc/>
        public override ISequence Call(IXPathContext context, ISequence[] arguments) =>
            // The Java asks TinyElementImpl.hasUniformNamespaces(), which returns false for now.
            BooleanValue.False;
    }

    /// <summary><c>saxon:yes-no-boolean()</c>: a boolean from 0, 1, yes, no, true or false.</summary>
    public class YesNoBoolean : SystemFunction
    {
        /// <inheritdoc/>
        public override ISequence Call(IXPathContext context, ISequence[] arguments)
        {
            if (arguments is null)
            {
                throw new ArgumentNullException(nameof(arguments));
            }
            var supplied = arguments[0].Head()!.StringValue;
            return Whitespace.Trim(supplied) switch
            {
                "0" or "no" or "false" => BooleanValue.False,
                "1" or "yes" or "true" => BooleanValue.True,
                _ => throw new XPathException("Supplied value for boolean argument must be 0|false|no or 1|true|yes", "FORG0001"),
            };
        }
    }

    /// <summary><c>saxon:concatenate-sequences()</c>: two sequences, one after the other.</summary>
    public class ConcatenateSequences : SystemFunction
    {
        /// <inheritdoc/>
        public override ISequence Call(IXPathContext context, ISequence[] arguments)
        {
            if (arguments is null)
            {
                throw new ArgumentNullException(nameof(arguments));
            }
            var chain = new ZenoChain<IItem>();
            chain = chain.AddAll(arguments[0].Materialize().Iterate().AsEnumerable());
            chain = chain.AddAll(arguments[1].Materialize().Iterate().AsEnumerable());
            return new ZenoSequence(chain);
        }
    }
}
