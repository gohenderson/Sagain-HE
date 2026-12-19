// Ported from net/sf/saxon/functions/registry/VendorFunctionSetHE.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Lib;
using Sagain.Ma.Map;
using Sagain.Ma.Zeno;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Type.GNode;
using Sagain.Value;

namespace Sagain.Functions.Registry;

/// <summary>Saxon's own functions in the <c>saxon:</c> namespace that Saxon-HE has.</summary>
internal sealed class VendorFunctionSetHE : BuiltInFunctionSet
{
    /// <summary>The function set.</summary>
    public static VendorFunctionSetHE Instance { get; } = new();

    private VendorFunctionSetHE()
    {
        // Test whether supplied argument is equal to an integer
        Register("is-whole-number", 1, e => e.Populate(() => new IsWholeNumberFn(), BuiltInAtomicType.Boolean, One, 0)
                .Arg(0, NumericType.Instance, Opt, Empty));

        // Evaluate the value of a try-catch variable such as $err:code
        Register("dynamic-error-info", 1, e => e.Populate(() => new DynamicErrorInfoFn(), AnyItemType.Instance, Star, Focus | Late | Side)
                .Arg(0, BuiltInAtomicType.String, One, null));

        // Variant of the doc() function with an options parameter
        Register("doc", 2, e => e.Populate(() => new SaxonDoc(), NodeKindType.Document, One, Late)
                .Arg(0, BuiltInAtomicType.String, One, null)
                .Arg(1, MapType.AnyMapType, One, Empty)
                .SetOptionDetails(SaxonDoc.MakeOptionsParameter(31)));

        // Ask whether the supplied element node has any local namespace declarations
        Register("has-local-namespaces", 1, e => e.Populate(() => new HasLocalNamespaces(), BuiltInAtomicType.Boolean, One, 0)
                .Arg(0, NodeKindType.Element, One, null));

        // Ask whether the supplied element node has consistent in scope namespaces throughout its subtree
        Register("has-uniform-namespaces", 1, e => e.Populate(() => new HasUniformNamespaces(), BuiltInAtomicType.Boolean, One, 0)
                .Arg(0, NodeKindType.Element, One, null));

        // Function analogous to map:contains except in the way it handles untyped key values
        Register("map-untyped-contains", 2, e => e.Populate(() => new MapUntypedContains(), BuiltInAtomicType.Boolean, One, 0)
                .Arg(0, MapType.AnyMapType, Star, null)
                .Arg(1, BuiltInAtomicType.AnyAtomic, One, null));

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

    /// <summary>
    /// <c>saxon:dynamic-error-info()</c>: the value of a variable such as <c>$err:code</c> in a
    /// <c>catch</c> clause.
    /// </summary>
    public class DynamicErrorInfoFn : SystemFunction
    {
        private static readonly Shape ErrorMapShape = new(
            new Twine8("code"),
            new Twine8("description"),
            new Twine8("value"),
            new Twine8("module"),
            new Twine8("line-number"),
            new Twine8("column-number"),
            new Twine8("additional"),
            new Twine8("stack-trace"));

        /// <inheritdoc/>
        /// <remarks>Treated as creative, to avoid loop-lifting (test case try-catch-err-code-variable-14).</remarks>
        public override int GetSpecialProperties(Expression[] arguments) => 0;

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
            var var = arguments[0].Head()!.StringValue;
            var error = context.CurrentException;
            if (error is null)
            {
                return EmptySequence.Instance;
            }
            var locator = error.Location;
            switch (var)
            {
                case "code":
                    return new QNameValue(
                        error.ErrorCodeQName ?? new StructuredQName("saxon", NamespaceUri.Saxon, "XXXX9999"),
                        BuiltInAtomicType.QName);
                case "description":
                    {
                        var s = error.Message;
                        if (error.InnerException is not null)
                        {
                            s += "(" + error.InnerException.Message + ")";
                        }
                        return new StringValue(s);
                    }
                case "value":
                    return error.ErrorObject ?? EmptySequence.Instance;
                case "module":
                    {
                        var module = locator?.SystemId;
                        return module is null ? EmptySequence.Instance : new StringValue(module);
                    }
                case "line-number":
                    {
                        var line = locator?.LineNumber ?? -1;
                        return line == -1 ? EmptySequence.Instance : new Int64Value(line);
                    }
                case "column-number":
                    {
                        // Bug 4144
                        if (locator is null)
                        {
                            return EmptySequence.Instance;
                        }
                        var column = locator is XPathParser.NestedLocation nested
                            ? nested.ContainingLocation.ColumnNumber
                            : locator.ColumnNumber;
                        return column == -1 ? EmptySequence.Instance : new Int64Value(column);
                    }
                case "stack-trace":
                    {
                        var errorContext = error.XPathContext;
                        return errorContext is null
                            ? EmptySequence.Instance
                            : new LazyString(() => StandardDiagnostics.StackTrace(errorContext));
                    }
                case "map":
                    {
                        var description = error.Message;
                        if (error.InnerException is not null)
                        {
                            description += "(" + error.InnerException.Message + ")";
                        }
                        if (locator is null)
                        {
                            // As the Java, which returns no map when the error has no location.
                            return EmptySequence.Instance;
                        }
                        var column = locator is XPathParser.NestedLocation nested
                            ? nested.ContainingLocation.ColumnNumber
                            : locator.ColumnNumber;
                        var errorContext = error.XPathContext;
                        IGroundedValue stackTrace = errorContext is null
                            ? EmptySequence.Instance
                            : new LazyString(() => StandardDiagnostics.StackTrace(errorContext));
                        return new ShapedMap(ErrorMapShape,
                            new QNameValue(
                                error.ErrorCodeQName ?? new StructuredQName("saxon", NamespaceUri.Saxon, "XXXX9999"),
                                BuiltInAtomicType.QName),
                            new StringValue(description),
                            (error.ErrorObject ?? EmptySequence.Instance).Materialize(),
                            new StringValue(locator.SystemId ?? ""),
                            new Int64Value(locator.LineNumber),
                            new Int64Value(column),
                            EmptySequence.Instance,
                            stackTrace);
                    }
                default:
                    return EmptySequence.Instance;
            }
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
