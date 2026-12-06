// Ported from net/sf/saxon/functions/registry/XPath30FunctionSet.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Expr;
using Saxon.Type;
using Saxon.Type.GNode;
using Saxon.Value;

namespace Saxon.Functions.Registry;

/// <summary>The signatures, and implementations, of the functions XPath 3.0 adds to XPath 2.0's.</summary>
/// <remarks>
/// The functions that need what isn't ported yet (higher-order functions, regular
/// expressions, formatting, parsing and serializing XML, resources and sorting) are
/// registered as <see cref="BuiltInFunctionSet.NotPorted"/>.
/// </remarks>
public sealed class XPath30FunctionSet : BuiltInFunctionSet
{
    /// <summary>The function set.</summary>
    public static XPath30FunctionSet Instance { get; } = new();

    private XPath30FunctionSet()
    {
        ImportFunctionSet(XPath20FunctionSet.Instance);

        Register("analyze-string", 2, NotPorted("regular expressions"));

        Register("analyze-string", 3, NotPorted("regular expressions"));

        Register("apply", 2, NotPorted("higher-order functions and arrays"));

        Register("available-environment-variables", 0, NotPorted("the environment variable resolver"));

        Register("data", 0, e => e.Populate(() => new ContextItemAccessorFunction(), BuiltInAtomicType.AnyAtomic, Star, CItem | Late));

        Register("document-uri", 0, NotPorted("the document pool"));

        Register("element-with-id", 1, e => e.Populate(() => new SuperId.ElementWithId(), NodeKindType.Element, Star, CItem | Late | Uo)
                .Arg(0, BuiltInAtomicType.String, Star, Empty));

        Register("element-with-id", 2, e => e.Populate(() => new SuperId.ElementWithId(), NodeKindType.Element, Star, Uo)
                .Arg(0, BuiltInAtomicType.String, Star, Empty)
                .Arg(1, AnyXNodeType.Instance, One, null));

        Register("environment-variable", 1, NotPorted("the environment variable resolver"));

        Register("filter", 2, NotPorted("higher-order functions"));

        Register("fold-left", 3, NotPorted("higher-order functions"));

        Register("fold-right", 3, NotPorted("higher-order functions"));

        Register("for-each", 2, NotPorted("higher-order functions"));

        Register("for-each-pair", 3, NotPorted("higher-order functions"));

        Register("format-date", 2, NotPorted("date formatting"));

        Register("format-date", 5, NotPorted("date formatting"));

        Register("format-dateTime", 2, NotPorted("date formatting"));

        Register("format-dateTime", 5, NotPorted("date formatting"));

        Register("format-integer", 2, NotPorted("number formatting"));

        Register("format-integer", 3, NotPorted("number formatting"));

        Register("format-number", 2, NotPorted("number formatting"));

        Register("format-number", 3, NotPorted("number formatting"));

        Register("format-time", 2, NotPorted("date formatting"));

        Register("format-time", 5, NotPorted("date formatting"));

        Register("function-arity", 1, NotPorted("function items"));

        Register("function-lookup", 2, NotPorted("function items"));

        Register("function-name", 1, NotPorted("function items"));

        Register("generate-id", 0, e => e.Populate(() => new ContextItemAccessorFunction(), BuiltInAtomicType.String, One, CItem | Late));

        Register("generate-id", 1, e => e.Populate(() => new GenerateId_1(), BuiltInAtomicType.String, One, 0)
                .Arg(0, AnyXNodeType.Instance, Opt | Ins, StringValue.EmptyString));

        Register("has-children", 0, e => e.Populate(() => new ContextItemAccessorFunction(), BuiltInAtomicType.Boolean,
                 One, CItem | Late));

        Register("has-children", 1, e => e.Populate(() => new HasChildren_1(), BuiltInAtomicType.Boolean,
                 One, 0)
                .Arg(0, AnyXNodeType.Instance, Opt | Ins, null));

        Register("head", 1, e =>
        {
            return e.Populate(() => new HeadFn(), AnyItemType.Instance,
                              Opt, Filter)
                    .Arg(0, AnyItemType.Instance, Star | Tra, null);
        });

        Register("innermost", 1, e => e.Populate(() => new Innermost(), AnyXNodeType.Instance,
                                                 Star, 0)
                .Arg(0, AnyXNodeType.Instance, Star | Nav, null));

        Register("nilled", 0, e => e.Populate(() => new ContextItemAccessorFunction(), BuiltInAtomicType.Boolean, Opt, CItem | Late));

        Register("node-name", 0, e => e.Populate(() => new ContextItemAccessorFunction(), BuiltInAtomicType.QName, Opt, CItem | Late));

        Register("outermost", 1, e => e.Populate(() => new Outermost(), AnyXNodeType.Instance, Star, AsArg0 | Filter)
                .Arg(0, AnyXNodeType.Instance, Star | Tra, null));

        Register("parse-xml", 1, NotPorted("a parser for strings"));

        Register("parse-xml-fragment", 1, NotPorted("a parser for strings"));

        Register("path", 0, NotPorted("maps and JNodes, for its XPath 4.0 options"));

        Register("path", 1, NotPorted("maps and JNodes, for its XPath 4.0 options"));

        Register("round", 2, e => e.Populate(() => new Round(), NumericType.Instance, Opt, AsNumArg0)
                .Arg(0, NumericType.Instance, Opt, Empty)
                .Arg(1, BuiltInAtomicType.Integer, One, null));

        Register("serialize", 1, NotPorted("serialization"));

        Register("sort", 1, NotPorted("sorting"));

        Register("string-join", 1, e => e.Populate(() => new StringJoin(), BuiltInAtomicType.String, One, 0)
                .Arg(0, BuiltInAtomicType.AnyAtomic, Star, StringValue.EmptyString));

        Register("tail", 1, e => e.Populate(() => new TailFn(), AnyItemType.Instance, Star, AsArg0 | Filter)
                .Arg(0, AnyItemType.Instance, Star | Tra, null));

        Register("unparsed-text", 1, NotPorted("resource resolvers"));

        Register("unparsed-text", 2, NotPorted("resource resolvers"));

        Register("unparsed-text-available", 1, NotPorted("resource resolvers"));

        Register("unparsed-text-available", 2, NotPorted("resource resolvers"));

        Register("unparsed-text-lines", 1, NotPorted("resource resolvers"));

        Register("unparsed-text-lines", 2, NotPorted("resource resolvers"));

        Register("uri-collection", 0, NotPorted("collections"));

        Register("uri-collection", 1, NotPorted("collections"));
    }
}
