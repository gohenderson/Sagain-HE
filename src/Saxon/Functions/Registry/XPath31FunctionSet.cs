// Ported from net/sf/saxon/functions/registry/XPath31FunctionSet.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Functions.Hof;
using Sagain.Ma.Json;
using Sagain.Ma.Map;
using Sagain.Om;
using Sagain.Pattern;
using Sagain.Type;
using Sagain.Type.GNode;
using Sagain.Value;

namespace Sagain.Functions.Registry;

/// <summary>The signatures, and implementations, of the functions of XPath 3.1 (without the higher-order function feature's).</summary>
internal sealed class XPath31FunctionSet : BuiltInFunctionSet
{
    /// <summary>The function set.</summary>
    public static XPath31FunctionSet Instance { get; } = new();

    private XPath31FunctionSet()
    {
        ImportFunctionSet(XPath20FunctionSet.Instance);
        ImportFunctionSet(XPath30FunctionSet.Instance);

        Register("collation-key", 1, e => e.Populate(() => new CollationKeyFn(), BuiltInAtomicType.Base64Binary, One, DColl)
                .Arg(0, BuiltInAtomicType.String, One, null));

        Register("collation-key", 2, e => e.Populate(() => new CollatingFunctionFree(), BuiltInAtomicType.Base64Binary, One, DColl)
                .Arg(0, BuiltInAtomicType.String, One, null)
                .Arg(1, BuiltInAtomicType.String, One, null));

        Register("contains-token", 2, e => e.Populate(() => new ContainsToken(), BuiltInAtomicType.Boolean, One, DColl)
                .Arg(0, BuiltInAtomicType.String, Star, null)
                .Arg(1, BuiltInAtomicType.String, One, null));

        Register("contains-token", 3, e => e.Populate(() => new CollatingFunctionFree(), BuiltInAtomicType.Boolean, One, Base)
                .Arg(0, BuiltInAtomicType.String, Star, null)
                .Arg(1, BuiltInAtomicType.String, One, null)
                .Arg(2, BuiltInAtomicType.String, One, null));

        // The copy-of function is defined in XSLT 3.0, but we choose to make it available also in XPath/XQuery

        Register("copy-of", 0, e => e.Populate(() => new CopyOfFn(), AnyItemType.Instance, Star, New));

        Register("copy-of", 1, e => e.Populate(() => new CopyOfFn(), AnyItemType.Instance, Star, New)
                .Arg(0, AnyItemType.Instance, Star | Abs, Empty));

        Register("default-language", 0, e => e.Populate(() => new DynamicContextAccessor.DefaultLanguage(), BuiltInAtomicType.Language, One, DLang));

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

        Register("json-doc", 1, e => e.Populate(() => new JsonDoc(), AnyItemType.Instance, Opt, Late)
                .Arg(0, BuiltInAtomicType.String, Opt, null));

        Register("json-doc", 2, e => e.Populate(() => new JsonDoc(), AnyItemType.Instance, Opt, Late)
                .Arg(0, BuiltInAtomicType.String, Opt, null)
                .Arg(1, MapType.AnyMapType, One, null)
                .SetOptionDetails(ParseJsonFn.MakeOptionsParameter(31)));

        Register("json-to-xml", 1, e => e.Populate(() => new JsonToXmlFn(), AnyItemType.Instance, Opt, Late | New)
                .Arg(0, BuiltInAtomicType.String, Opt, null));

        Register("json-to-xml", 2, e => e.Populate(() => new JsonToXmlFn(), AnyItemType.Instance, Opt, Late | New)
                .Arg(0, BuiltInAtomicType.String, Opt, null)
                .Arg(1, MapType.AnyMapType, One, null)
                .SetOptionDetails(JsonToXmlFn.MakeOptionsParameter(31)));

        Register("load-xquery-module", 1, e => e.Populate(() => new LoadXqueryModule(), MapType.AnyMapType, One, Late)
                .Arg(0, BuiltInAtomicType.String, One, null));

        Register("load-xquery-module", 2, e => e.Populate(() => new LoadXqueryModule(), MapType.AnyMapType, One, Late)
                .Arg(0, BuiltInAtomicType.String, One, null)
                .Arg(1, MapType.AnyMapType, One, Empty)
                .SetOptionDetails(LoadXqueryModule.MakeOptionsParameter(31)));

        Register("parse-ietf-date", 1, e => e.Populate(() => new ParseIetfDate(), BuiltInAtomicType.DateTime, Opt, 0)
                .Arg(0, BuiltInAtomicType.String, Opt, Empty));

        Register("parse-json", 1, e => e.Populate(() => new ParseJsonFn(), AnyItemType.Instance, Opt, 0)
                .Arg(0, BuiltInAtomicType.String, Opt, Empty));

        Register("parse-json", 2, e => e.Populate(() => new ParseJsonFn(), AnyItemType.Instance, Opt, 0)
                .Arg(0, BuiltInAtomicType.String, Opt, Empty)
                .Arg(1, MapType.AnyMapType, One, null)
                .SetOptionDetails(ParseJsonFn.MakeOptionsParameter(31)));

        Register("parse-xml", 1, e => e.Populate(() => new ParseXml(), new DocumentNodeType(NodeKindType.Element), Opt, Late | New)
                .Arg(0, BuiltInAtomicType.String, Opt, Empty));

        Register("random-number-generator", 0, e => e.Populate(() => new Hof.RandomNumberGenerator(), Hof.RandomNumberGenerator.ReturnType, One, Late));

        Register("random-number-generator", 1, e => e.Populate(() => new Hof.RandomNumberGenerator(), Hof.RandomNumberGenerator.ReturnType, One, Late)
                .Arg(0, BuiltInAtomicType.AnyAtomic, Opt, null));

        Register("parse-xml-fragment", 1, e => e.Populate(() => new ParseXmlFragment(), NodeKindType.Document, Opt, Late | New)
                .Arg(0, BuiltInAtomicType.String, Opt, Empty));

        Register("serialize", 2, e => e.Populate(() => new Serialize(), BuiltInAtomicType.String, One, 0)
                .Arg(0, AnyItemType.Instance, Star, null)
                .Arg(1, ChoiceItemType.Of(
                        new PortableNamedXNodeType(Type.SaxonType.Element, NamespaceUri.Output.QName("serialization-parameters")),
                        MapType.AnyMapType), Opt, null)
                // second argument declared as (element(output:serialization-parameters) | map(*))?
                .SetOptionDetails(Serialize.MakeOptionsParameter(31)));

        // The snapshot function is defined in XSLT 3.0, but we choose to make it available also in XPath/XQuery

        Register("snapshot", 0, e => e.Populate(() => new ContextItemAccessorFunction(), AnyItemType.Instance, Star, CItem | Late | New));

        Register("snapshot", 1, e => e.Populate(() => new SnapshotFn(), AnyXNodeType.Instance, Star, New)
                .Arg(0, AnyItemType.Instance, Star | Abs, Empty));

        Register("sort", 1, e => e.Populate(() => new Hof.Sort(), AnyItemType.Instance, Star, 0)
                .Arg(0, AnyItemType.Instance, Star, null));

        Register("sort", 2, e => e.Populate(() => new Hof.Sort(), AnyItemType.Instance, Star, 0)
                .Arg(0, AnyItemType.Instance, Star, null)
                .Arg(1, BuiltInAtomicType.String, Opt, null));

        var sortKeyType = new SpecificFunctionType([SequenceType.SingleItem], SequenceType.AtomicSequence);

        Register("sort", 3, e => e.Populate(() => new Hof.Sort(), AnyItemType.Instance, Star, 0)
                .Arg(0, AnyItemType.Instance, Star, null)
                .Arg(1, BuiltInAtomicType.String, Opt, null)
                .Arg(2, sortKeyType, One, null));

        Register("string-join", 1, e => e.Populate(() => new StringJoin(), BuiltInAtomicType.String, One, 0)
                .Arg(0, BuiltInAtomicType.AnyAtomic, Star, StringValue.EmptyString));

        Register("string-join", 2, e => e.Populate(() => new StringJoin(), BuiltInAtomicType.String, One, 0)
                .Arg(0, BuiltInAtomicType.AnyAtomic, Star, StringValue.EmptyString)
                .Arg(1, BuiltInAtomicType.String, One, null));

        Register("tokenize", 1, e => e.Populate(() => new Tokenize_1(), BuiltInAtomicType.String, Star, 0)
                .Arg(0, BuiltInAtomicType.String, Opt, Empty));

        Register("trace", 1, e => e.Populate(() => new Trace(), AnyItemType.Instance, Star, AsArg0 | Late)
                .Arg(0, AnyItemType.Instance, Star | Tra, null));

        Register("transform", 1, e => e.Populate(() => new TransformFn(), MapType.AnyMapType, One, Late)
                .Arg(0, MapType.AnyMapType, One, Empty)
                .SetOptionDetails(TransformFn.MakeOptionsParameter(31)));

        Register("xml-to-json", 1, e => e.Populate(() => new XmlToJsonFn(), BuiltInAtomicType.String, Opt, Late)
                .Arg(0, AnyXNodeType.Instance, Opt | Abs, Empty));

        Register("xml-to-json", 2, e => e.Populate(() => new XmlToJsonFn(), BuiltInAtomicType.String, Opt, Late)
                .Arg(0, AnyXNodeType.Instance, Opt | Abs, Empty)
                .Arg(1, MapType.AnyMapType, One | Abs, null)
                .SetOptionDetails(XmlToJsonFn.MakeOptionsParameter(31)));
    }
}
