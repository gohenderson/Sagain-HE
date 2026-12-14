// Ported from net/sf/saxon/trans/PackageLoaderHE.java (Saxon-HE 13.1): the expression loaders.
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using System.Numerics;
using Saxon.Api;
using Saxon.Event;
using Saxon.Expr;
using Saxon.Expr.Accum;
using Saxon.Expr.Compat;
using Saxon.Expr.Flwor;
using Saxon.Expr.Instruct;
using Saxon.Expr.Parser;
using Saxon.Expr.Sort;
using Saxon.Functions;
using Saxon.Functions.Hof;
using Saxon.Functions.Registry;
using Saxon.Lib;
using Saxon.Ma.Arrays;
using Saxon.Ma.JNode;
using Saxon.Ma.Map;
using Saxon.Om;
using Saxon.Pattern;
using Saxon.Pattern.NodeTest;
using Saxon.Pattern.QName;
using Saxon.Query;
using Saxon.Serialize;
using Saxon.Str;
using Saxon.Style;
using Saxon.Sxpath;
using Saxon.Trace;
using Saxon.Trans.Packages;
using Saxon.Trans.Rules;
using Saxon.Tree.Util;
using Saxon.Tree.Wrapper;
using Saxon.Type;
using Saxon.Type.Coercion;
using Saxon.Type.GNode;
using Saxon.Value;
using Saxon.Z;

namespace Saxon.Trans;

internal partial class PackageLoaderHE
{
    // Saxon-HE's schema is the built-in one (Java MinimalSchema).
    private static ISchemaType? GetSchemaType(StructuredQName name) =>
        name.HasUri(NamespaceUri.Schema) ? BuiltInType.GetSchemaTypeByLocalName(name.LocalPart) : null;

    // An expression the port has no class for.
    private static XPathException NotPorted(string what) =>
        new("Cannot load " + what + ": not supported by Sagain-HE", SaxonErrorCode.SXPK0002);

    private static string Flags(INodeInfo element) => element.GetAttributeValue(NamespaceUri.Null, "flags") ?? "";

    private static string? Att(INodeInfo element, string name) => element.GetAttributeValue(NamespaceUri.Null, name);

    static PackageLoaderHE()
    {
        foreach (var c in new[] { "switch" })
        {
            LicensableConstructs[c] = "EE";
        }
        foreach (var c in new[] { "assign", "do", "javaCall", "while" })
        {
            LicensableConstructs[c] = "PE";
        }

        EMap["acFnRef"] = (loader, element) =>
        {
            var name = loader.GetQNameAttribute(element, "name")!;
            var type = GetSchemaType(name);
            INamespaceResolver? resolver = null;
            var flags = Flags(element);
            if (flags.IndexOf('l') >= 0)
            {
                if (type is IListType lt)
                {
                    if (lt.IsNamespaceSensitive)
                    {
                        resolver = loader.MakeRetainedStaticContext(element).NamespaceMap;
                    }
                    return new FunctionLiteral(new ListConstructorFunction(lt, resolver, flags.IndexOf('e') >= 0));
                }
                throw new XPathException("No list type " + name.EQName + " found");
            }
            if (type is IAtomicType at)
            {
                if (at.IsNamespaceSensitive)
                {
                    resolver = loader.MakeRetainedStaticContext(element).NamespaceMap;
                }
                return new FunctionLiteral(new AtomicConstructorFunction(at, resolver));
            }
            throw new XPathException("No atomic type " + name.EQName + " found");
        };

        EMap["among"] = (loader, element) => new SingletonIntersectExpression(
            loader.GetFirstChildExpression(element)!, OperatorSymbol.Intersect, loader.GetSecondChildExpression(element)!);

        EMap["analyzeString"] = (loader, element) =>
        {
            var instr = new AnalyzeString(
                loader.GetExpressionWithRole(element, "select")!,
                loader.GetExpressionWithRole(element, "regex")!,
                loader.GetExpressionWithRole(element, "flags")!,
                loader.GetExpressionWithRole(element, "matching"),
                loader.GetExpressionWithRole(element, "nonMatching"),
                null);
            // the Java finds the retained static context here (its loader sets it afterwards);
            // the port gives it the one the loader is about to set
            instr.SetRetainedStaticContextLocally(loader._contextStack.Peek());
            instr.PrecomputeRegex(loader.Configuration, []);
            return instr;
        };

        EMap["and"] = (loader, element) => new AndExpression(
            loader.GetFirstChildExpression(element)!, loader.GetSecondChildExpression(element)!);

        EMap["applyImports"] = (loader, element) =>
        {
            var inst = new ApplyImports();
            inst.ActualParams = loader.LoadWithParams(element, inst, false);
            inst.TunnelParams = loader.LoadWithParams(element, inst, true);
            return inst;
        };

        EMap["applyT"] = (loader, element) =>
        {
            var pack = loader.PackStack.Peek();
            var select = loader.GetFirstChildExpression(element)!;
            var modeAtt = loader.GetQNameAttribute(element, "mode");
            var mode = (SimpleMode)pack.RuleManager!.ObtainMode(modeAtt, true)!;
            var flags = Flags(element);
            var inst = new ApplyTemplates(select, flags.IndexOf('c') >= 0, flags.IndexOf('t') >= 0, flags.IndexOf('i') >= 0,
                flags.IndexOf('d') >= 0, mode, pack.RuleManager);
            var sep = loader.GetExpressionWithRole(element, "separator");
            if (sep is not null)
            {
                inst.SeparatorExpression = sep;
            }
            inst.ActualParams = loader.LoadWithParams(element, inst, false);
            inst.TunnelParams = loader.LoadWithParams(element, inst, true);
            inst.BindingSlot = loader.GetIntegerAttribute(element, "bSlot");
            return inst;
        };

        EMap["arith"] = (loader, element) =>
        {
            var lhs = loader.GetFirstChildExpression(element)!;
            var rhs = loader.GetSecondChildExpression(element)!;
            var code = Att(element, "calc")!;
            var calc = Calculator.ReconstructCalculator(code);
            var token = Calculator.GetArithmeticOperatorSymbol(Calculator.OperatorFromCode(code[1]));
            return new ArithmeticExpression(lhs, token, rhs) { Calculator = calc };
        };

        EMap["arith10"] = (loader, element) =>
        {
            var lhs = loader.GetFirstChildExpression(element)!;
            var rhs = loader.GetSecondChildExpression(element)!;
            var code = Att(element, "calc")!;
            var calc = Calculator.ReconstructCalculator(code);
            var token = Calculator.GetArithmeticOperatorSymbol(Calculator.OperatorFromCode(code[1]));
            return new ArithmeticExpression10(lhs, token, rhs) { Calculator = calc };
        };

        EMap["array"] = (loader, element) =>
        {
            var values = new List<IGroundedValue>();
            foreach (var c in GetChildExpressionList(loader, element))
            {
                values.Add(((Literal)c).GroundedValue);
            }
            return Literal.MakeLiteral(new SimpleArrayItem(values));
        };

        EMap["arrayBlock"] = (loader, element) => new SquareArrayConstructor(GetChildExpressionList(loader, element));

        EMap["atomic"] = (loader, element) =>
        {
            var valAtt = Att(element, "val")!;
            var type = loader.ParseAlphaCodeForItemType(element, "type");
            return type switch
            {
                IAtomicType at => Literal.MakeLiteral(at.GetStringConverter(loader._config.ConversionRules)
                    .ConvertString(StringView.Of(valAtt).Tidy()).AsAtomic()),
                EnumerationUnionType => Literal.MakeLiteral(new StringValue(valAtt)),
                _ => throw new InvalidOperationException("Unrecognized atomic type: " + type),
            };
        };

        EMap["atomSing"] = (loader, element) =>
        {
            var body = loader.GetFirstChildExpression(element)!;
            var savedRole = Att(element, "diag");
            return new SingletonAtomizer(body, () => RoleDiagnostic.Reconstruct(savedRole!), Att(element, "card") == "?");
        };

        EMap["att"] = (loader, element) =>
        {
            var displayName = Att(element, "name")!;
            string[] parts;
            try
            {
                parts = NameChecker.GetQNameParts(displayName);
            }
            catch (QNameException err)
            {
                throw new XPathException(err.Message);
            }
            var uri = Att(element, "nsuri") ?? "";
            var name = new StructuredQName(parts[0], NamespaceUri.Of(uri), parts[1]);
            var attName = new FingerprintedQName(name, loader._config.NamePool);
            var validation = Validation.Skip;
            var valAtt = Att(element, "validation");
            if (valAtt is not null)
            {
                validation = Validation.GetCode(valAtt);
            }
            var schemaType = loader.GetTypeAttribute(element, "type");
            if (schemaType is not null)
            {
                validation = Validation.ByType;
            }
            var content = loader.GetFirstChildExpression(element)!;
            var att = new FixedAttribute(attName, validation, (ISimpleType?)schemaType);
            att.Select = content;
            return att;
        };

        EMap["attVal"] = (loader, element) =>
            new AttributeGetter(new FingerprintedQName(loader.GetQNameAttribute(element, "name")!, loader._config.NamePool));

        EMap["axis"] = (loader, element) =>
        {
            var axis = AxisInfo.GetAxisNumber(Att(element, "name")!);
            return new AxisExpression(axis, loader.ParseAlphaCodeForNodeTest(element, "nodeTest", axis));
        };

        EMap["axisGet"] = (loader, element) =>
        {
            // JNodes aren't ported
            throw new XPathException("Cannot load an axisGet expression: JNodes are not supported", SaxonErrorCode.SXPK0002);
        };

        EMap["break"] = (loader, element) => new BreakInstr();

        EMap["callT"] = (loader, element) =>
        {
            var pack = loader.PackStack.Peek();
            var name = loader.GetQNameAttribute(element, "name")!;
            var target = pack.GetComponent(new SymbolicName(StandardNames.XslTemplate, name));
            var t = target is null ? new NamedTemplate(name) : (NamedTemplate)target.Actor;
            var flags = Flags(element);
            var inst = new CallTemplate(t, name, flags.IndexOf('t') >= 0, flags.IndexOf('d') >= 0);
            var actuals = loader.LoadWithParams(element, inst, false);
            var tunnels = loader.LoadWithParams(element, inst, true);
            inst.SetActualParameters(actuals, tunnels);
            inst.BindingSlot = loader.GetIntegerAttribute(element, "bSlot");
            loader.AddComponentFixup(inst);
            return inst;
        };

        EMap["callable"] = (loader, element) =>
        {
            var tag = Att(element, "tag");
            var fn = tag switch
            {
                "mapConstructorDuplicatesAction" => MapItem.MapConstructorDuplicatesAction,
                "xslMapDuplicatesAction" => MapItem.XslMapDuplicatesAction,
                // xsl:record is XSLT 4.0, Saxon-PE's
                "xslRecordDuplicatesAction" => throw NotPorted("xsl:record (XSLT 4.0)"),
                _ => throw new InvalidOperationException("Unknown callable function tag: " + tag),
            };
            return Literal.MakeLiteral(fn);
        };

        EMap["cast"] = (loader, element) =>
        {
            // an "as" attribute with an item type's alphacode, or a "to" attribute naming a schema type
            var body = loader.GetFirstChildExpression(element)!;
            var flags = Att(element, "flags")!;
            var allowEmpty = flags.IndexOf('e') >= 0;
            var toAtt = Att(element, "to");
            var typeName = toAtt is null ? null : StructuredQName.FromEQName40(toAtt);
            var itemType = Att(element, "as") is null ? null : loader.ParseAlphaCode(element, "as").PrimaryType;
            var resolver = element.AllNamespaces;
            if (flags.IndexOf('a') >= 0)
            {
                return new CastExpression(body, (IAtomicType)itemType!, allowEmpty);
            }
            if (flags.IndexOf('l') >= 0)
            {
                var type = toAtt is not null ? GetSchemaType(typeName!) : (ISchemaType?)itemType;
                return new StaticFunctionCall(new ListConstructorFunction((IListType)type!, resolver, allowEmpty), [body]);
            }
            if (flags.IndexOf('u') >= 0)
            {
                var type = toAtt is not null ? (IUnionType)GetSchemaType(typeName!)! : (IUnionType)itemType!;
                return new StaticFunctionCall(new UnionConstructorFunction(type, resolver, allowEmpty), [body]);
            }
            throw new InvalidOperationException("Unknown simple type variety " + flags);
        };

        EMap["castable"] = (loader, element) =>
        {
            var body = loader.GetFirstChildExpression(element)!;
            var flags = Att(element, "flags")!;
            var allowEmpty = flags.IndexOf('e') >= 0;
            var resolver = element.AllNamespaces;
            if (flags.IndexOf('a') >= 0)
            {
                return new CastableExpression(body, (IAtomicType)loader.ParseAlphaCode(element, "as").PrimaryType, allowEmpty);
            }
            if (flags.IndexOf('l') >= 0)
            {
                var type = GetSchemaType(StructuredQName.FromEQName40(Att(element, "as")!));
                return new StaticFunctionCall(new ListCastableFunction((IListType)type!, resolver, allowEmpty), [body]);
            }
            if (flags.IndexOf('u') >= 0)
            {
                var type = Att(element, "as") is { } asAtt
                    ? (IUnionType)GetSchemaType(StructuredQName.FromEQName40(asAtt))!
                    : (IUnionType)loader.ParseAlphaCode(element, "to").PrimaryType;
                return new StaticFunctionCall(new UnionCastableFunction(type, resolver, allowEmpty), [body]);
            }
            throw new InvalidOperationException("Unknown simple type variety " + flags);
        };

        EMap["check"] = (loader, element) =>
        {
            var body = loader.GetFirstChildExpression(element)!;
            var cardAtt = Att(element, "card");
            var c = cardAtt switch
            {
                "?" => StaticProperty.AllowsZeroOrOne,
                "*" => StaticProperty.AllowsZeroOrMore,
                "+" => StaticProperty.AllowsOneOrMore,
                "°" or "0" => StaticProperty.AllowsZero,
                "1" => StaticProperty.ExactlyOne,
                _ => throw new InvalidOperationException("Occurrence indicator: '" + cardAtt + "'"),
            };
            var savedRole = Att(element, "diag");
            return CardinalityChecker.MakeCardinalityChecker(body, c, () => RoleDiagnostic.Reconstruct(savedRole!));
        };

        EMap["choose"] = (loader, element) =>
        {
            var conditions = new List<Expression>();
            var actions = new List<Expression>();
            var odd = true;
            foreach (var child in Children(element))
            {
                (odd ? conditions : actions).Add(loader.LoadExpression(child)!);
                odd = !odd;
            }
            return new Choose(conditions.ToArray(), actions.ToArray());
        };

        EMap["coercer"] = (loader, element) =>
        {
            var type = loader.ParseAlphaCode(element, "type");
            var target = loader.GetFirstChildExpression(element)!;
            var savedRole = Att(element, "diag");
            var flags = Att(element, "flags");
            return SequenceCoercer.MakeSequenceCoercer(target, type, () => RoleDiagnostic.Reconstruct(savedRole!),
                flags is not null && flags.IndexOf('4') >= 0);
        };

        EMap["coercedFn"] = (loader, element) =>
        {
            var type = loader.ParseItemTypeAttribute(element, "type");
            var target = loader.GetFirstChildExpression(element);
            CoercedFunction coercedFn;
            if (target is UserFunctionReference ufr)
            {
                coercedFn = new CoercedFunction((SpecificFunctionType)type);
                var name = ufr.SymbolicName;
                loader.AddCompletionAction(() => coercedFn.SetTargetFunction(loader.UserFunctions[name]));
            }
            else if (target is Literal lit)
            {
                coercedFn = new CoercedFunction((IFunctionItem)lit.GroundedValue, (SpecificFunctionType)type, true, false);
            }
            else
            {
                throw new InvalidOperationException("Unexpected target of coercedFn");
            }
            return Literal.MakeLiteral(coercedFn);
        };

        EMap["coerceToGNode"] = (loader, element) => throw NotPorted("coerceToGNode (GNodeSequenceConverter, XPath 4.0)");

        EMap["comment"] = (loader, element) => new Comment { Select = loader.GetFirstChildExpression(element)! };

        // The port's optimizer doesn't make CompareToIntegerConstant: the value comparison it
        // stands for does the same.
        EMap["compareToInt"] = (loader, element) =>
        {
            var i = BigInteger.Parse(Att(element, "val")!, CultureInfo.InvariantCulture);
            return new ValueComparison(loader.GetFirstChildExpression(element)!,
                ParseValueComparisonOperator(Att(element, "op")), Literal.MakeLiteral(IntegerValue.MakeIntegerValue((long)i)));
        };

        // The port's optimizer doesn't make CompareToStringConstant: the value comparison it
        // stands for (with the codepoint collation) does the same.
        EMap["compareToString"] = (loader, element) =>
            new ValueComparison(loader.GetFirstChildExpression(element)!,
                ParseValueComparisonOperator(Att(element, "op")), Literal.MakeLiteral(new StringValue(Att(element, "val")!)));

        EMap["compAtt"] = (loader, element) =>
        {
            var name = loader.GetExpressionWithRole(element, "name")!;
            var ns = loader.GetExpressionWithRole(element, "namespace");
            var content = loader.GetExpressionWithRole(element, "select")!;
            var (validation, schemaType) = loader.ValidationAttributes(element);
            var att = new ComputedAttribute(name, ns, validation, (ISimpleType?)schemaType, false);
            att.Select = content;
            return att;
        };

        EMap["compElem"] = (loader, element) =>
        {
            var name = loader.GetExpressionWithRole(element, "name")!;
            var ns = loader.GetExpressionWithRole(element, "namespace");
            var content = loader.GetExpressionWithRole(element, "content")!;
            var (validation, schemaType) = loader.ValidationAttributes(element);
            var inst = new ComputedElement(name, ns, schemaType, validation, true, false);
            var flags = Att(element, "flags");
            if (flags is not null)
            {
                inst.SetInheritanceFlags(flags);
            }
            inst.ContentExpression = content;
            return inst.Simplify();
        };

        // The port's optimizer doesn't make ConditionalSorter, which sorts into document order only
        // when its condition is true: sorting every time gives the same result.
        EMap["conditionalSort"] = (loader, element) =>
        {
            loader.GetFirstChildExpression(element);
            return loader.GetSecondChildExpression(element)!;
        };

        EMap["condCont"] = (loader, element) => new WherePopulated(loader.GetFirstChildExpression(element)!);

        EMap["condSeq"] = (loader, element) => new ConditionalBlock(GetChildExpressionArray(loader, element));

        EMap["consume"] = (loader, element) =>
            // streaming is Saxon-EE's
            throw new LicenseException("Requested feature (streaming) requires Saxon-EE", LicenseException.WrongConfiguration);

        EMap["convert"] = (loader, element) =>
        {
            var body = loader.GetFirstChildExpression(element)!;
            var fromType = loader.ParseAlphaCodeForItemType(element, "from");
            var toType = loader.ParseAlphaCodeForItemType(element, "to");
            var asc = new AtomicSequenceConverter(body, (IPlainType)toType);
            var flags = Att(element, "flags");
            var allow40 = loader.TopLevelPackage!.HostLanguageVersion >= 40;
            if (flags == "p")
            {
                asc.Converter = TypeChecker.MakePromotingConverter(fromType, toType.PrimitiveType,
                    loader._config.ConversionRules, allow40);
            }
            else if (flags == "d")
            {
                // Saxon bug 5968
                asc.Converter = new Converter.DownCastingConverter((IAtomicType)toType, loader._config.ConversionRules);
            }
            else
            {
                asc.Converter = asc.AllocateConverter(loader._config, false, fromType);
            }
            var diag = Att(element, "diag");
            if (diag is not null)
            {
                asc.SetRoleDiagnostic(() => RoleDiagnostic.Reconstruct(diag));
            }
            return asc;
        };

        EMap["copy"] = (loader, element) =>
        {
            var (validation, schemaType) = loader.ValidationAttributes(element);
            var sType = Att(element, "sit");
            var inst = new CopyInstr(false, false, schemaType, validation);
            inst.ContentExpression = loader.GetFirstChildExpression(element)!;
            var flags = Att(element, "flags")!;
            inst.IsCopyNamespaces = flags.IndexOf('c') >= 0;
            inst.IsBequeathNamespacesToChildren = flags.IndexOf('i') >= 0;
            inst.IsInheritNamespacesFromParent = flags.IndexOf('n') >= 0;
            if (sType is not null)
            {
                inst.SetSelectItemType(AlphaCode.ToSequenceType(sType, loader.Configuration).PrimaryType);
            }
            return inst;
        };

        EMap["copyOf"] = (loader, element) =>
        {
            var select = loader.GetFirstChildExpression(element)!;
            var flags = Flags(element);
            var (validation, schemaType) = loader.ValidationAttributes(element);
            var inst = new CopyOf(select, flags.IndexOf('c') >= 0, validation, schemaType, flags.IndexOf('d') >= 0);
            inst.IsCopyAccumulators = flags.IndexOf('m') >= 0;
            // the flags "l" (copy line numbers) and "u" (copy for XQuery Update) aren't ported:
            // the port's CopyOf never sets them
            inst.SetSchemaAware(flags.IndexOf('s') >= 0);
            return inst;
        };

        EMap["currentGroup"] = (loader, element) => new CurrentGroupCall();

        EMap["currentGroupingKey"] = (loader, element) => new CurrentGroupingKeyCall();

        EMap["curriedFunc"] = (loader, element) =>
        {
            var target = loader.GetFirstChildExpression(element)!;
            var targetFn = (IFunctionItem)((Literal)target).GroundedValue;
            var args = loader.GetChild(element, 1)!;
            var argList = new List<ISequence?>();
            foreach (var child in Children(args))
            {
                argList.Add(child.LocalPart == "x" ? null : ((Literal)loader.LoadExpression(child)!).GroundedValue);
            }
            var argValues = argList.ToArray();
            // The Java passes no map of the placeholders (null), so the function fails when it's
            // used: a Java bug not kept (SAXON-BUGS.md). The placeholders are the arguments
            // exported as "x", in order.
            var unbound = new List<int>();
            for (var i = 0; i < argValues.Length; i++)
            {
                if (argValues[i] is null)
                {
                    unbound.Add(i);
                }
            }
            var unboundArgMap = unbound.ToArray();
            return Literal.MakeLiteral(new CurriedFunction(targetFn, argValues, unboundArgMap));
        };

        EMap["cvUntyped"] = (loader, element) =>
        {
            var body = loader.GetFirstChildExpression(element)!;
            var toType = (IPlainType)loader.ParseAlphaCodeForItemType(element, "to");
            if (((ISimpleType)toType).IsNamespaceSensitive)
            {
                return UntypedSequenceConverter.MakeUntypedSequenceRejector(loader._config, body, toType);
            }
            var cv = UntypedSequenceConverter.MakeUntypedSequenceConverter(loader._config, body, toType);
            var diag = Att(element, "diag");
            if (diag is not null)
            {
                cv.SetRoleDiagnostic(() => RoleDiagnostic.Reconstruct(diag));
            }
            return cv;
        };

        EMap["data"] = (loader, element) =>
        {
            var diag = Att(element, "diag");
            return new Atomizer(loader.GetFirstChildExpression(element)!,
                diag is null ? null : () => RoleDiagnostic.Reconstruct(diag));
        };

        EMap["dbl"] = (loader, element) =>
            Literal.MakeLiteral(new DoubleValue(StringToDouble.Instance.StringToNumber(StringView.Of(Att(element, "val")!).Tidy())));

        EMap["dec"] = (loader, element) =>
        {
            var av = BigDecimalValue.MakeDecimalValue(Att(element, "val")!, false).AsAtomic();
            if (av is IntegerValue iv)
            {
                av = new BigDecimalValue(iv.ToBigDecimal());
            }
            return Literal.MakeLiteral(av);
        };

        EMap["doc"] = (loader, element) =>
        {
            var (validation, schemaType) = loader.ValidationAttributes(element);
            var flags = Att(element, "flags");
            var constantText = Att(element, "text");
            var body = loader.GetFirstChildExpression(element)!;
            var inst = new DocumentInstr(flags is not null && flags.IndexOf('t') >= 0,
                constantText is null ? null : StringView.Tidy(constantText));
            inst.ContentExpression = body;
            inst.SetValidationAction(validation, schemaType);
            return inst;
        };

        EMap["docOrder"] = (loader, element) =>
            new DocumentSorter(loader.GetFirstChildExpression(element)!, Att(element, "intra") == "1");

        EMap["dot"] = (loader, element) =>
        {
            var cie = new ContextItemExpression();
            var type = loader.ParseAlphaCode(element, "type").PrimaryType;
            var maybeAbsent = Att(element, "flags") == "a";
            var info = loader.Configuration.MakeContextItemStaticInfo(type,
                maybeAbsent ? Optionality.Optional : Optionality.Required);
            if (maybeAbsent)
            {
                info = info.WithStatusUnknown();
            }
            cie.StaticInfo = info;
            return cie;
        };

        EMap["dott"] = (loader, element) => new ContextValueExpression();

        EMap["dynCall"] = (loader, element) =>
        {
            var children = GetChildExpressionList(loader, element);
            return new DynamicFunctionCall(children[0], children.GetRange(1, children.Count - 1));
        };

        EMap["elem"] = (loader, element) =>
        {
            var displayName = Att(element, "name")!;
            string[] parts;
            try
            {
                parts = NameChecker.GetQNameParts(displayName);
            }
            catch (QNameException err)
            {
                throw new XPathException(err.Message);
            }
            var name = new StructuredQName(parts[0], NamespaceUri.Of(Att(element, "nsuri")!), parts[1]);
            var elemName = new FingerprintedQName(name, loader._config.NamePool);
            var ns = Att(element, "namespaces");
            var bindings = NamespaceMap.Empty;
            if (!string.IsNullOrEmpty(ns))
            {
                foreach (var pair in ns!.Split(' '))
                {
                    var eq = pair.IndexOf('=');
                    if (eq >= 0)
                    {
                        var prefix = pair.Substring(0, eq);
                        if (prefix == "#")
                        {
                            prefix = "";
                        }
                        var uri = pair.Substring(eq + 1);
                        if (uri == "~")
                        {
                            uri = Lib.NamespaceConstant.GetUriForConventionalPrefix(prefix)!;
                        }
                        bindings = bindings.Put(prefix, NamespaceUri.Of(uri));
                    }
                    else
                    {
                        var prefix = pair == "#" ? "" : pair;
                        bindings = bindings.Put(prefix, loader._contextStack.Peek().GetUriForPrefix(prefix, true)!);
                    }
                }
            }
            var (validation, schemaType) = loader.ValidationAttributes(element);
            var content = loader.GetFirstChildExpression(element)!;
            var elem = new FixedElement(elemName, bindings, true, true, schemaType, validation);
            var flags = Att(element, "flags");
            if (flags is not null)
            {
                elem.SetInheritanceFlags(flags);
            }
            elem.ContentExpression = content;
            return elem;
        };

        EMap["empty"] = (loader, element) => Literal.MakeLiteral(EmptySequence.Instance);

        EMap["emptyTextNodeRemover"] = (loader, element) => new EmptyTextNodeRemover(loader.GetFirstChildExpression(element)!);

        EMap["error"] = (loader, element) =>
            new ErrorExpression(Att(element, "message")!, Att(element, "code") ?? "XXXX9999", Att(element, "isTypeErr") == "1");

        EMap["evaluate"] = (loader, element) =>
        {
            var required = loader.ParseAlphaCode(element, "as");
            var xpath = loader.GetExpressionWithRole(element, "xpath")!;
            var contextItem = loader.GetExpressionWithRole(element, "cxt");
            var baseUri = loader.GetExpressionWithRole(element, "baseUri");
            var namespaceContext = loader.GetExpressionWithRole(element, "nsCxt");
            var schemaAware = loader.GetExpressionWithRole(element, "sa");
            var dynamicParams = loader.GetExpressionWithRole(element, "wp");
            var optionsOp = loader.GetExpressionWithRole(element, "options");
            var inst = new EvaluateInstr(xpath, required, contextItem, baseUri, namespaceContext, schemaAware);
            if (optionsOp is not null)
            {
                inst.SetOptionsExpression(optionsOp);
            }
            // schNS (imported schema namespaces) is ignored, as in the Java
            var nonTunnelParams = new List<WithParam>();
            var slotNumber = 0;
            foreach (var wp in Children(element))
            {
                if (wp.LocalPart != "withParam")
                {
                    continue;
                }
                var withParam = new WithParam
                {
                    VariableQName = loader.GetQNameAttribute(wp, "name")!,
                    SlotNumber = slotNumber++,
                    RequiredType = loader.ParseAlphaCode(wp, "as"),
                };
                withParam.SetSelectExpression(inst, loader.GetFirstChildExpression(wp)!);
                nonTunnelParams.Add(withParam);
            }
            inst.ActualParams = nonTunnelParams;
            if (dynamicParams is not null)
            {
                inst.DynamicParams = dynamicParams;
            }
            return inst;
        };

        EMap["every"] = (loader, element) => LoadQuantified(loader, element, QuantifiedExpression.Qualifier.Every);
        EMap["some"] = (loader, element) => LoadQuantified(loader, element, QuantifiedExpression.Qualifier.Some);

        EMap["except"] = (loader, element) => new VennExpression(
            loader.GetFirstChildExpression(element)!, OperatorSymbol.Except, loader.GetSecondChildExpression(element)!);

        EMap["false"] = (loader, element) => Literal.MakeLiteral(BooleanValue.False);

        EMap["filter"] = (loader, element) =>
        {
            var fe = new FilterExpression(loader.GetFirstChildExpression(element)!, loader.GetSecondChildExpression(element)!);
            fe.SetFlags(Att(element, "flags")!);
            return fe;
        };

        // the filter of arrays and maps (value?[filter]) is XPath 4.0, Saxon-PE's
        EMap["filterAM"] = (loader, element) => throw NotPorted("filterAM (FilterExpressionAM, XPath 4.0)");

        EMap["first"] = (loader, element) => FirstItemExpression.MakeFirstItemExpression(loader.GetFirstChildExpression(element)!);

        EMap["fn"] = (loader, element) =>
        {
            var rsc = loader.MakeRetainedStaticContext(element);
            loader._contextStack.Push(rsc);
            var args = GetChildExpressionArray(loader, element);
            var name = Att(element, "name")!;
            if (name == "_STRING-JOIN_2.0")
            {
                // in files exported by Saxon 9.7
                name = "string-join";
            }
            if (rsc.Configuration.IsDisabledFunction(NamespaceUri.Fn.QName(name)))
            {
                throw new XPathException("System function " + name + " has been disabled", "XPST0017");
            }
            Expression e;
            try
            {
                e = SystemFunction.MakeCall(name, rsc, args)!;
            }
            catch (ArgumentException)
            {
                throw new XPathException("Unknown system function " + name + "#" + args.Length);
            }
            if (e is SystemFunctionCall sfc)
            {
                var fn = sfc.TargetFunction;
                fn.RetainedStaticContext = rsc;
                fn.ImportAttributes(AttributesByLocalName(element));
                loader.AddCompletionAction(() => fn.FixArguments(sfc.GetArguments()));
            }
            loader._contextStack.Pop();
            return e;
        };

        // The port coerces function items another way (IFunctionItemType).
        EMap["fnCoercer"] = (loader, element) => throw NotPorted("fnCoercer (FunctionSequenceCoercer)");

        EMap["fnRef"] = (loader, element) =>
        {
            // Java asks for a Saxon-PE license here ("higher order functions"), though Saxon-HE
            // has them: a Java bug not kept (SAXON-BUGS.md)
            var name = Att(element, "name")!;
            var arity = loader.GetIntegerAttribute(element, "arity");
            var rsc = loader.MakeRetainedStaticContext(element);
            SystemFunction? f = null;
            if (name.StartsWith("Q{", StringComparison.Ordinal))
            {
                var qName = StructuredQName.FromEQName40(name);
                if (rsc.Configuration.IsDisabledFunction(qName))
                {
                    throw new XPathException("Function " + name + " has been disabled", "XPST0017");
                }
                var uri = qName.NamespaceUri;
                if (uri == NamespaceUri.Math)
                {
                    f = MathFunctionSet.GetInstance(40).MakeFunction(qName.LocalPart, arity);
                }
                else if (uri == NamespaceUri.MapFunctions)
                {
                    f = MapFunctionSet.GetInstance(40).MakeFunction(qName.LocalPart, arity);
                }
                else if (uri == NamespaceUri.ArrayFunctions)
                {
                    f = ArrayFunctionSet.GetInstance(40).MakeFunction(qName.LocalPart, arity);
                }
                else if (uri == NamespaceUri.Saxon)
                {
                    // Java Configuration.bindSaxonExtensionFunction, in Saxon-HE
                    throw new NotSupportedException("The extension function saxon:" + qName.LocalPart + "#" + arity + " requires Saxon-PE or higher");
                }
                else if (uri == NamespaceUri.ExpathBinary)
                {
                    f = loader.MakeEXPathBinaryFunction(qName, arity);
                }
                else if (uri == NamespaceUri.ExpathFile)
                {
                    f = loader.MakeEXPathFileFunction(qName, arity);
                }
                if (f is not null)
                {
                    f.RetainedStaticContext = rsc;
                }
            }
            else
            {
                f = SystemFunction.MakeFunction(name, rsc, arity);
            }
            if (f is null)
            {
                throw new XPathException("Unknown system function " + name + "#" + arity, SaxonErrorCode.SXPK0002);
            }
            return new FunctionLiteral(f);
        };

        EMap["follows"] = (loader, element) => new IdentityComparison(
            loader.GetFirstChildExpression(element)!, OperatorSymbol.Follows, loader.GetSecondChildExpression(element)!);

        EMap["follows-or-is"] = (loader, element) => new IdentityComparison(
            loader.GetFirstChildExpression(element)!, OperatorSymbol.FollowsOrIs, loader.GetSecondChildExpression(element)!);

        EMap["for"] = (loader, element) =>
        {
            var select = loader.GetFirstChildExpression(element)!;
            var forEx = new ForExpression();
            forEx.Sequence = select;
            forEx.RequiredType = loader.ParseAlphaCode(element, "as");
            forEx.SlotNumber = loader.GetIntegerAttribute(element, "slot");
            forEx.VariableQName = loader.GetQNameAttribute(element, "var")!;
            loader.LocalBindings.Push(forEx);
            var posName = loader.GetQNameAttribute(element, "pos");
            if (posName is not null)
            {
                var posVar = new LocalVariableBinding(posName, SequenceType.SingleInteger)
                {
                    SlotNumber = loader.GetIntegerAttribute(element, "posSlot"),
                };
                forEx.PositionVariable = posVar;
                loader.LocalBindings.Push(posVar);
            }
            var action = loader.GetSecondChildExpression(element)!;
            loader.LocalBindings.Pop();
            if (posName is not null)
            {
                loader.LocalBindings.Pop();
            }
            forEx.Action = action;
            return forEx;
        };

        EMap["forEach"] = (loader, element) =>
        {
            var lhs = loader.GetFirstChildExpression(element)!;
            var rhs = loader.GetSecondChildExpression(element)!;
            // saxon:threads is Saxon-EE's: Saxon-HE evaluates the instruction in one thread
            // (Java Optimizer.generateMultithreadedInstruction), so the port drops it
            var threads = loader.GetExpressionWithRole(element, "threads");
            var forEach = new ForEach(lhs, rhs);
            if (loader.GetExpressionWithRole(element, "separator") is not null)
            {
                // XSLT 4.0's separator attribute needs Saxon-PE
                throw NotPorted("the separator of xsl:for-each (XSLT 4.0)");
            }
            if (threads is null)
            {
                forEach.ContainsTailCall = Flags(element).IndexOf('t') >= 0;
            }
            return forEach;
        };

        EMap["forEachGroup"] = (loader, element) =>
        {
            var algorithmAtt = Att(element, "algorithm");
            var algo = algorithmAtt switch
            {
                "by" => ForEachGroup.GroupBy,
                "adjacent" => ForEachGroup.GroupAdjacent,
                "starting" => ForEachGroup.GroupStarting,
                "ending" => ForEachGroup.GroupEnding,
                "split" => ForEachGroup.GroupSplitWhen,
                _ => throw new InvalidOperationException("Unknown grouping algorithm: " + algorithmAtt),
            };
            var flags = Flags(element);
            var select = loader.GetExpressionWithRole(element, "select")!;
            Expression key = algo == ForEachGroup.GroupBy || algo == ForEachGroup.GroupAdjacent || algo == ForEachGroup.GroupSplitWhen
                ? loader.GetExpressionWithRole(element, "key")!
                : loader.GetPatternWithRole(element, "match")!;
            var sortKeys = loader.LoadSortKeyDefinitions(element);
            var collationNameExp = loader.GetExpressionWithRole(element, "collation");
            var content = loader.GetExpressionWithRole(element, "content")!;
            IStringCollator? collator = null;
            if (collationNameExp is StringLiteral sl)
            {
                collator = loader._config.GetCollation(sl.Stringify());
            }
            var feg = new ForEachGroup(select, content, algo, key, collator, collationNameExp,
                sortKeys.Size == 0 ? null : sortKeys);
            feg.IsComposite = flags.IndexOf('c') >= 0;
            feg.IsInFork = flags.IndexOf('k') >= 0;
            return feg;
        };

        EMap["fork"] = (loader, element) => new Fork(GetChildExpressionArray(loader, element));

        EMap["gc"] = (loader, element) =>
        {
            var op = GetOperator(Att(element, "op"));
            var gc = new GeneralComparison20(loader.GetFirstChildExpression(element)!, op, loader.GetSecondChildExpression(element)!);
            gc.AtomicComparer = loader.MakeAtomicComparer(Att(element, "comp")!, element);
            return gc;
        };

        EMap["gc10"] = (loader, element) =>
        {
            var op = GetOperator(Att(element, "op"));
            var gc = new GeneralComparison10(loader.GetFirstChildExpression(element)!, op, loader.GetSecondChildExpression(element)!);
            gc.AtomicComparer = loader.MakeAtomicComparer(Att(element, "comp")!, element);
            return gc;
        };

        EMap["gVarRef"] = (loader, element) =>
        {
            var reference = new GlobalVariableReference(loader.GetQNameAttribute(element, "name")!);
            reference.BindingSlot = loader.GetIntegerAttribute(element, "bSlot");
            loader.AddComponentFixup(reference);
            return reference;
        };

        EMap["homCheck"] = (loader, element) => new HomogeneityChecker(loader.GetFirstChildExpression(element)!);

        EMap["ifCall"] = (loader, element) =>
        {
            var args = GetChildExpressionArray(loader, element);
            var name = loader.GetQNameAttribute(element, "name")!;
            if (loader.Configuration.IsDisabledFunction(name))
            {
                throw new XPathException("Function " + name.EQName + " has been disabled", "XPST0017");
            }
            Expression? exp = null;
            if (name.HasUri(NamespaceUri.Math))
            {
                exp = MathFunctionSet.GetInstance(40).MakeFunction(name.LocalPart, args.Length).MakeFunctionCall(args);
            }
            else if (name.HasUri(NamespaceUri.MapFunctions))
            {
                exp = MapFunctionSet.GetInstance(40).MakeFunction(name.LocalPart, args.Length).MakeFunctionCall(args);
            }
            else if (name.HasUri(NamespaceUri.ArrayFunctions))
            {
                exp = ArrayFunctionSet.GetInstance(40).MakeFunction(name.LocalPart, args.Length).MakeFunctionCall(args);
            }
            else if (name.HasUri(NamespaceUri.Saxon))
            {
                if (name.LocalPart == "apply")
                {
                    // the old saxon:apply, for dynamic function calls: fn:apply
                    exp = XPath30FunctionSet.Instance.MakeFunction("apply", 2).MakeFunctionCall(args);
                    exp.SetRetainedStaticContext(loader.MakeRetainedStaticContext(element));
                }
                else if (VendorFunctionSetHE.Instance.IsAvailable(new SymbolicName.F(name, args.Length), 40))
                {
                    // Java asks for a Saxon-PE license here, even for Saxon-HE's own vendor
                    // functions (such as saxon:dynamic-error-info, which $err:code in xsl:catch
                    // becomes): a Java bug not kept (SAXON-BUGS.md)
                    exp = VendorFunctionSetHE.Instance.MakeFunction(name.LocalPart, args.Length).MakeFunctionCall(args);
                }
                else
                {
                    loader.NeedsPELicense("Saxon extension functions");
                }
            }
            if (exp is not null)
            {
                exp.SetRetainedStaticContext(loader.MakeRetainedStaticContext(element));
                return exp;
            }
            var sName = new SymbolicName.F(name, args.Length);
            var type = loader.ParseAlphaCode(element, "type");
            var ic = new IndependentContext(loader._config);
            var rsc = loader.MakeRetainedStaticContext(element);
            var vn = loader.TopLevelPackage!.HostLanguageVersion;
            ic.BaseUri = rsc.StaticBaseUriString;
            ic.PackageData = rsc.PackageData;
            ic.SetXPathLanguageLevel(vn);
            ic.DefaultElementNamespace = rsc.DefaultElementNamespace;
            ic.SetNamespaceResolver(rsc);
            ic.IsInBackwardsCompatibleMode = rsc.IsBackwardsCompatibility;
            ic.DefaultCollationName = rsc.DefaultCollationName;
            if (rsc.DecimalFormatManager is not null)
            {
                ic.DecimalFormatManager = rsc.DecimalFormatManager;
            }
            var reasons = new List<string>();
            exp = loader._config.IntegratedFunctionLibrary.Bind(sName, args, null, ic, reasons)
                ?? loader._config.GetBuiltInExtensionLibraryList(vn).Bind(sName, args, null, ic, reasons);
            if (exp is SystemFunctionCall sfc)
            {
                var fn = sfc.TargetFunction;
                fn.RetainedStaticContext = loader.MakeRetainedStaticContext(element);
                fn.ImportAttributes(AttributesByLocalName(element));
            }
            if (exp is null)
            {
                var msg = new System.Text.StringBuilder("IntegratedFunctionCall to " + sName + " not found");
                foreach (var reason in reasons)
                {
                    msg.Append(". ").Append(reason);
                }
                throw new XPathException(msg.ToString());
            }
            if (exp is IntegratedFunctionCall ifc)
            {
                ifc.Function.SupplyStaticContext(ic, -1, args);
                ifc.SetResultType(type);
            }
            return exp;
        };

        EMap["inlineFn"] = (loader, element) => new UserFunctionReference(loader.ReadFunction(loader.GetChild(element, 0)!));

        EMap["instance"] = (loader, element) =>
            new InstanceOfExpression(loader.GetFirstChildExpression(element)!, loader.ParseAlphaCode(element, "of"));

        EMap["int"] = (loader, element) =>
            Literal.MakeLiteral(IntegerValue.MakeIntegerValue(BigInteger.Parse(Att(element, "val")!, CultureInfo.InvariantCulture)));

        EMap["intersect"] = (loader, element) => new VennExpression(
            loader.GetFirstChildExpression(element)!, OperatorSymbol.Intersect, loader.GetSecondChildExpression(element)!);

        EMap["intRangeTest"] = (loader, element) => new IntegerRangeTest(
            loader.GetFirstChildExpression(element)!, loader.GetSecondChildExpression(element)!,
            loader.GetNthChildExpression(element, 2)!);

        EMap["is"] = (loader, element) =>
        {
            var comp = new IdentityComparison(loader.GetFirstChildExpression(element)!, OperatorSymbol.Is,
                loader.GetSecondChildExpression(element)!);
            if (Att(element, "op") == "is-g")
            {
                comp.IsGenerateIdEmulation = true;
            }
            return comp;
        };

        EMap["is-not"] = (loader, element) => new IdentityComparison(
            loader.GetFirstChildExpression(element)!, OperatorSymbol.IsNot, loader.GetSecondChildExpression(element)!);

        EMap["isLast"] = (loader, element) => new IsLastExpression(Att(element, "test") == "1");

        EMap["iterate"] = (loader, element) => new IterateInstr(
            loader.GetExpressionWithRole(element, "select")!,
            (LocalParamBlock)loader.GetExpressionWithRole(element, "params")!,
            loader.GetExpressionWithRole(element, "action")!,
            loader.GetExpressionWithRole(element, "on-completion"));

        EMap["jnodeRoot"] = (loader, element) =>
            // JNodes aren't ported
            throw new XPathException("Cannot load a JNode: JNodes are not supported", SaxonErrorCode.SXPK0002);

        EMap["lastOf"] = (loader, element) => new LastItemExpression(loader.GetFirstChildExpression(element)!);

        EMap["let"] = (loader, element) =>
        {
            var let = new LetExpression();
            let.Sequence = loader.GetFirstChildExpression(element)!;
            let.RequiredType = loader.ParseAlphaCode(element, "as");
            let.SlotNumber = loader.GetIntegerAttribute(element, "slot");
            let.VariableQName = loader.GetQNameAttribute(element, "var")!;
            var flags = Att(element, "flags");
            if (flags is not null)
            {
                let.NeedsEagerEvaluation = flags.IndexOf('e') >= 0;
                let.NeedsLazyEvaluation = flags.IndexOf('l') >= 0;
            }
            loader.LocalBindings.Push(let);
            var action = loader.GetSecondChildExpression(element)!;
            loader.LocalBindings.Pop();
            let.Action = action;
            return let;
        };

        EMap["literal"] = (loader, element) =>
        {
            var children = new List<IItem>();
            foreach (var child in Children(element))
            {
                children.Add(((Literal)loader.LoadExpression(child)!).GroundedValue.Head()!);
            }
            return Literal.MakeLiteral(SequenceExtent.MakeSequenceExtent(children));
        };

        EMap["lookup"] = (loader, element) => new LookupExpression(
            loader.GetFirstChildExpression(element)!, loader.GetSecondChildExpression(element)!);

        EMap["lookupAll"] = (loader, element) =>
        {
            // the type attribute is read and not used, as in the Java
            var typeAtt = Att(element, "type");
            if (typeAtt is not null)
            {
                AlphaCode.ToSequenceType(typeAtt, loader.Configuration);
            }
            return new LookupAllExpression(loader.GetFirstChildExpression(element)!);
        };

        EMap["map"] = (loader, element) =>
        {
            var version = loader.PackStack.Peek().HostLanguageVersion;
            var map = AbstractFixedMap.GetBuilder(version);
            AtomicValue? key = null;
            foreach (var child in GetChildExpressionList(loader, element))
            {
                if (key is null)
                {
                    key = (AtomicValue)((Literal)child).GroundedValue;
                }
                else
                {
                    map.Put(key, ((Literal)child).GroundedValue);
                    key = null;
                }
            }
            return Literal.MakeLiteral(map.GetCompletedMap());
        };

        EMap["merge"] = (loader, element) =>
        {
            var inst = new MergeInstr();
            var list = new List<MergeInstr.MergeSource>();
            foreach (var msElem in ExportChildren(element, "mergeSrc"))
            {
                var ms = new MergeInstr.MergeSource(inst);
                var mergeSourceName = Att(msElem, "name");
                if (mergeSourceName is not null)
                {
                    ms.SourceName = mergeSourceName;
                }
                var (validation, schemaType) = loader.ValidationAttributes(msElem);
                ms.Validation = validation;
                if (schemaType is not null)
                {
                    ms.SchemaType = schemaType;
                }
                // Java prepareForStreaming does nothing in Saxon-HE
                ms.SetStreamable(Att(msElem, "flags") == "s");
                ms.BaseUri = loader.MakeRetainedStaticContext(element).StaticBaseUriString;
                var accNameList = new List<StructuredQName>();
                foreach (var token in Tokens(Att(msElem, "accum") ?? ""))
                {
                    accNameList.Add(StructuredQName.FromEQName40(token));
                }
                var pack = loader.PackStack.Peek();
                loader.AddCompletionAction(() =>
                {
                    var accList = new HashSet<Accumulator>();
                    foreach (var sn in accNameList)
                    {
                        foreach (var test in pack.AccumulatorRegistry!.AllAccumulators)
                        {
                            if (sn.Equals(test.AccumulatorName))
                            {
                                accList.Add(test);
                            }
                        }
                    }
                    ms.Accumulators = accList;
                });
                var forEachItem = loader.GetExpressionWithRole(msElem, "forEachItem");
                if (forEachItem is not null)
                {
                    ms.InitForEachItem(inst, forEachItem);
                }
                var forEachStream = loader.GetExpressionWithRole(msElem, "forEachStream");
                if (forEachStream is not null)
                {
                    ms.InitForEachStream(inst, forEachStream);
                }
                var selectRows = loader.GetExpressionWithRole(msElem, "selectRows");
                if (selectRows is not null)
                {
                    ms.InitRowSelect(inst, selectRows);
                }
                ms.MergeKeyDefinitions = loader.LoadSortKeyDefinitions(msElem);
                list.Add(ms);
            }
            inst.Init(list.ToArray(), loader.GetExpressionWithRole(element, "action")!);
            loader.AddCompletionAction(inst.FixupGroupReferences);
            return inst;
        };

        EMap["mergeAdj"] = (loader, element) => new AdjacentTextNodeMerger(loader.GetFirstChildExpression(element)!);

        EMap["message"] = (loader, element) => new MessageInstr(
            loader.GetExpressionWithRole(element, "select")!,
            loader.GetExpressionWithRole(element, "terminate")!,
            loader.GetExpressionWithRole(element, "error")!);

        EMap["minus"] = (loader, element) => new NegateExpression(loader.GetFirstChildExpression(element)!);

        EMap["multiSubscript"] = (loader, element) => throw NotPorted("multiSubscript (Saxon-EE's optimizer)");

        EMap["namespace"] = (loader, element) =>
        {
            var inst = new NamespaceConstructor(loader.GetFirstChildExpression(element)!);
            inst.Select = loader.GetSecondChildExpression(element)!;
            return inst;
        };

        EMap["nextIteration"] = (loader, element) =>
        {
            var inst = new NextIteration();
            var parameters = new List<WithParam>();
            foreach (var wp in ExportChildren(element, "withParam"))
            {
                var flags = Att(wp, "flags");
                var withParam = new WithParam
                {
                    VariableQName = loader.GetQNameAttribute(wp, "name")!,
                    SlotNumber = loader.GetIntegerAttribute(wp, "slot"),
                    RequiredType = SequenceType.AnySequence,
                };
                withParam.SetSelectExpression(inst, loader.GetFirstChildExpression(wp)!);
                withParam.RequiredType = loader.ParseAlphaCode(wp, "as");
                withParam.IsTypeChecked = flags is not null && flags.IndexOf('c') >= 0;
                parameters.Add(withParam);
            }
            inst.Parameters = parameters.ToArray();
            return inst;
        };

        EMap["nextMatch"] = (loader, element) =>
        {
            var inst = new NextMatch(Flags(element).IndexOf('t') >= 0);
            inst.ActualParams = loader.LoadWithParams(element, inst, false);
            inst.TunnelParams = loader.LoadWithParams(element, inst, true);
            return inst;
        };

        EMap["node"] = (loader, element) =>
        {
            var kind = loader.GetIntegerAttribute(element, "kind");
            var content = Att(element, "content")!;
            var baseUri = Att(element, "baseURI");
            INodeInfo node;
            switch (kind)
            {
                case SaxonType.Document:
                case SaxonType.Element:
                    {
                        node = loader._config.BuildDocumentTree(new StringReader(content), baseUri).RootNode;
                        if (kind == SaxonType.Element)
                        {
                            node = VirtualCopy.MakeVirtualCopy((INodeInfo?)node.IterateChildAxis(NodeKindType.Element).Next()
                                ?? throw new InvalidOperationException("Sequence contains no elements"));
                        }
                        break;
                    }
                case SaxonType.Text:
                case SaxonType.Comment:
                    {
                        var o = new Orphan(loader.Configuration);
                        o.SetNodeKind((short)kind);
                        o.SetStringValue(StringView.Tidy(content));
                        node = o;
                        break;
                    }
                default:
                    {
                        var o = new Orphan(loader.Configuration);
                        o.SetNodeKind((short)kind);
                        o.SetStringValue(StringView.Tidy(content));
                        var local = Att(element, "localName");
                        if (local is not null)
                        {
                            o.SetNodeName(new FingerprintedQName(Att(element, "prefix") ?? "",
                                NamespaceUri.Of(Att(element, "ns")!), local));
                        }
                        node = o;
                        break;
                    }
            }
            return Literal.MakeLiteral(node);
        };

        EMap["nodeNum"] = (loader, element) => new NumberInstruction(
            loader.GetExpressionWithRole(element, "select")!,
            GetLevelCode(Att(element, "level")),
            loader.GetPatternWithRole(element, "count"),
            loader.GetPatternWithRole(element, "from"));

        EMap["numSeqFmt"] = (loader, element) =>
        {
            var value = loader.GetExpressionWithRole(element, "value");
            var format = loader.GetExpressionWithRole(element, "format") ?? new StringLiteral("1");
            var flags = Att(element, "flags");
            var ni = new NumberSequenceFormatter(value, format,
                loader.GetExpressionWithRole(element, "gpSize"),
                loader.GetExpressionWithRole(element, "gpSep"),
                loader.GetExpressionWithRole(element, "letterValue"),
                loader.GetExpressionWithRole(element, "ordinal"),
                loader.GetExpressionWithRole(element, "startAt")!,
                loader.GetExpressionWithRole(element, "lang"),
                null, // made by the NumberSequenceFormatter where it can be
                flags is not null && flags.IndexOf('1') >= 0);
            ni.PreallocateNumberer(loader._config);
            return ni;
        };

        EMap["onEmpty"] = (loader, element) => new OnEmptyExpr(loader.GetFirstChildExpression(element)!);

        EMap["onNonEmpty"] = (loader, element) => new OnNonEmptyExpr(loader.GetFirstChildExpression(element)!);

        EMap["or"] = (loader, element) => new OrExpression(
            loader.GetFirstChildExpression(element)!, loader.GetSecondChildExpression(element)!);

        EMap["origF"] = (loader, element) =>
        {
            var name = loader.GetQNameAttribute(element, "name")!;
            var packKey = Att(element, "pack")!;
            var declPack = loader.GetPackage(packKey) ?? throw new XPathException("Unknown package key " + packKey);
            var target = declPack.GetComponent(new SymbolicName.F(name, loader.GetIntegerAttribute(element, "arity")));
            return new FunctionLiteral(new OriginalFunction(target!));
        };

        EMap["origFC"] = (loader, element) =>
        {
            var name = loader.GetQNameAttribute(element, "name")!;
            var packKey = Att(element, "pack")!;
            var declPack = loader.GetPackage(packKey) ?? throw new XPathException("Unknown package key " + packKey);
            var args = GetChildExpressionArray(loader, element);
            var target = declPack.GetComponent(new SymbolicName.F(name, args.Length));
            return new StaticFunctionCall(new OriginalFunction(target!), args);
        };

        EMap["param"] = (loader, element) =>
        {
            var param = new LocalParam
            {
                VariableQName = loader.GetQNameAttribute(element, "name")!,
                SlotNumber = loader.GetIntegerAttribute(element, "slot"),
            };
            param.SetLocation(element.SaveLocation());
            var select = loader.GetExpressionWithRole(element, "select");
            if (select is not null)
            {
                param.SelectExpression = select;
            }
            var convert = loader.GetExpressionWithRole(element, "conversion");
            if (convert is not null)
            {
                param.Conversion = convert;
            }
            param.RequiredType = loader.ParseAlphaCode(element, "as");
            var flags = Att(element, "flags");
            if (flags is not null)
            {
                param.IsTunnelParam = flags.IndexOf('t') >= 0;
                param.IsRequiredParam = flags.IndexOf('r') >= 0;
                param.IsImplicitlyRequiredParam = flags.IndexOf('i') >= 0;
            }
            loader.LocalBindings.Push(param);
            return param;
        };

        EMap["params"] = (loader, element) =>
        {
            var parameters = new List<LocalParam>();
            foreach (var child in Children(element))
            {
                parameters.Add((LocalParam)loader.LoadExpression(child)!);
            }
            return new LocalParamBlock(parameters.ToArray());
        };

        EMap["partialApply"] = (loader, element) =>
        {
            var children = new List<INodeInfo>(Children(element));
            var baseExp = loader.LoadExpression(children[0])!;
            var args = new Expression?[children.Count - 1];
            for (var i = 1; i < children.Count; i++)
            {
                var child = children[i];
                args[i - 1] = child.LocalPart == "null"
                    ? new PlaceHolder(loader.GetIntegerAttribute(child, "at"))
                    : loader.LoadExpression(child);
            }
            return new DynamicPartialApply(baseExp, args!);
        };

        EMap["pipe"] = (loader, element) => throw NotPorted("pipe (ContextValueSetter, XPath 4.0)");

        EMap["precedes"] = (loader, element) => new IdentityComparison(
            loader.GetFirstChildExpression(element)!, OperatorSymbol.Precedes, loader.GetSecondChildExpression(element)!);

        EMap["precedes-or-is"] = (loader, element) => new IdentityComparison(
            loader.GetFirstChildExpression(element)!, OperatorSymbol.PrecedesOrIs, loader.GetSecondChildExpression(element)!);

        EMap["procInst"] = (loader, element) =>
        {
            var inst = new Expr.Instruct.ProcessingInstruction(loader.GetFirstChildExpression(element)!);
            inst.Select = loader.GetSecondChildExpression(element)!;
            return inst;
        };

        EMap["qName"] = (loader, element) =>
        {
            var preAtt = Att(element, "pre") ?? "";
            var uriAtt = Att(element, "uri") ?? "";
            var locAtt = Att(element, "loc")!;
            IAtomicType type = BuiltInAtomicType.QName;
            if (Att(element, "type") is not null)
            {
                type = (IAtomicType)loader.ParseItemTypeAttribute(element, "type");
            }
            QualifiedNameValue val = type.PrimitiveType == StandardNames.XsQName
                ? new QNameValue(preAtt, NamespaceUri.Of(uriAtt), locAtt, type, false)
                : new NotationValue(preAtt, NamespaceUri.Of(uriAtt), locAtt, type);
            return Literal.MakeLiteral(val);
        };

        EMap["range"] = (loader, element) => Literal.MakeLiteral(
            new IntegerRange(loader.GetLongAttribute(element, "from"), 1, loader.GetLongAttribute(element, "to")));

        EMap["resultDoc"] = (loader, element) =>
        {
            loader.PackStack.Peek().CreatesSecondaryResultDocuments = true;
            Expression? href = null;
            Expression? format = null;
            Expression? content = null;
            var globalProps = Att(element, "global");
            var localProps = Att(element, "local");
            var globals = globalProps is null ? new OutputProperties() : ImportProperties(globalProps);
            var locals = localProps is null ? new OutputProperties() : ImportProperties(localProps);
            var dynamicProperties = new Dictionary<StructuredQName, Expression>();
            foreach (var child in Children(element))
            {
                var exp = loader.LoadExpression(child)!;
                var role = Att(child, "role");
                switch (role)
                {
                    case "href": href = exp; break;
                    case "format": format = exp; break;
                    case "content": content = exp; break;
                    default: dynamicProperties[StructuredQName.FromEQName40(role!)] = exp; break;
                }
            }
            var validation = Validation.Skip;
            var valAtt = Att(element, "validation");
            if (valAtt is not null)
            {
                validation = Validation.GetCode(valAtt);
            }
            ISchemaType? schemaType = null;
            var typeAtt = loader.GetQNameAttribute(element, "type");
            if (typeAtt is not null)
            {
                schemaType = GetSchemaType(typeAtt);
                validation = Validation.ByType;
            }
            var instr = new ResultDocument(globals, locals, href, format, validation, schemaType,
                dynamicProperties, loader.PackStack.Peek().CharacterMapIndex);
            instr.ContentExpression = content!;
            if (Att(element, "flags") == "a")
            {
                instr.IsAsynchronous = true;
            }
            return instr;
        };

        EMap["root"] = (loader, element) => new RootExpression();

        EMap["saxonDoctype"] = (loader, element) =>
        {
            loader.NeedsPELicense("saxon:doctype");
            return null!;
        };

        EMap["sequence"] = (loader, element) => new Block(GetChildExpressionArray(loader, element));

        EMap["slash"] = (loader, element) =>
        {
            var lhs = loader.GetFirstChildExpression(element)!;
            var rhs = loader.GetSecondChildExpression(element)!;
            var simpleAtt = Att(element, "simple");
            if (simpleAtt == "1")
            {
                return new SimpleStepExpression(lhs, rhs);
            }
            var se = new SlashExpression(lhs, rhs);
            if (simpleAtt == "2")
            {
                se.IsContextFree = true;
            }
            return se;
        };

        EMap["sort"] = (loader, element) => new SortExpression(
            loader.GetFirstChildExpression(element)!, loader.LoadSortKeyDefinitions(element));

        EMap["sourceDoc"] = (loader, element) =>
        {
            var valSpecified = loader.GetIntegerAttribute(element, "validation");
            var validation = valSpecified == int.MinValue ? Validation.Skip : valSpecified;
            if (loader.GetQNameAttribute(element, "schemaType") is not null
                || validation is not (Validation.Skip or Validation.Strip or Validation.Preserve))
            {
                // schema validation is Saxon-EE's
                loader.NeedsEELicense("schema-awareness");
            }
            // The Java keeps the parse options; the port's SourceDocument keeps only the space
            // stripping rule, and the other options (line numbering "l", attribute defaults
            // "a", DTD validation "d", XInclude "i") are the configuration's, as when the port
            // compiles the stylesheet.
            var flags = Att(element, "flags");
            var stripping = flags is not null && flags.IndexOf('S') >= 0 ? AllElementsSpaceStrippingRule.Instance : null;
            var body = loader.GetExpressionWithRole(element, "body")!;
            var href = loader.GetExpressionWithRole(element, "href")!;
            var inst = new SourceDocument(href, body, stripping, null);
            if (flags is not null && flags.IndexOf('s') >= 0)
            {
                loader.AddCompletionAction(() => inst.SpaceStrippingRule = loader.TopLevelPackage!.SpaceStrippingRule);
            }
            ProcessAccumulatorList(loader, inst, Att(element, "accum"));
            return inst;
        };

        EMap["str"] = (loader, element) => StringLiteral.MakeLiteral(new StringValue(Att(element, "val")!));

        EMap["subscript"] = (loader, element) => new SubscriptExpression(
            loader.GetFirstChildExpression(element)!, loader.GetSecondChildExpression(element)!);

        EMap["supplied"] = (loader, element) =>
        {
            var reference = new SuppliedParameterReference(loader.GetIntegerAttribute(element, "slot"));
            var sType = Att(element, "sType");
            if (sType is not null)
            {
                reference.SetSuppliedType(AlphaCode.ToSequenceType(sType, loader.Configuration));
            }
            return reference;
        };

        EMap["tail"] = (loader, element) => new TailExpression(
            loader.GetFirstChildExpression(element)!, loader.GetIntegerAttribute(element, "start"));

        EMap["tailCallLoop"] = (loader, element) =>
            new TailCallLoop(loader._currentFunction!, loader.GetFirstChildExpression(element)!);

        EMap["to"] = (loader, element) => new RangeExpression(
            loader.GetFirstChildExpression(element)!, loader.GetSecondChildExpression(element)!);

        EMap["treat"] = (loader, element) =>
        {
            var type = loader.ParseAlphaCodeForItemType(element, "as");
            var savedRole = Att(element, "diag");
            return new ItemChecker(loader.GetFirstChildExpression(element)!, type, () => RoleDiagnostic.Reconstruct(savedRole!));
        };

        EMap["true"] = (loader, element) => Literal.MakeLiteral(BooleanValue.True);

        EMap["try"] = (loader, element) =>
        {
            var tryCatch = new TryCatch(loader.GetFirstChildExpression(element)!);
            if (Att(element, "flags") == "r")
            {
                tryCatch.RollbackOutput = true;
            }
            var pool = loader.Configuration.NamePool;
            foreach (var catchElement in ExportChildren(element, "catch"))
            {
                var test = ParseQNameTestList(Att(catchElement, "errors")!, pool);
                tryCatch.AddCatchExpression(test, loader.GetFirstChildExpression(catchElement)!);
            }
            return tryCatch;
        };

        EMap["ufCall"] = (loader, element) =>
        {
            var args = GetChildExpressionArray(loader, element);
            var call = new UserFunctionCall();
            call.SetFunctionName(loader.GetQNameAttribute(element, "name")!);
            call.SetArguments(args);
            call.BindingSlot = loader.GetIntegerAttribute(element, "bSlot");
            // Java ignores tailCall, so a loaded function's tail calls aren't tail calls and deep
            // tail recursion fails (SXLM0001): a Java bug not kept (SAXON-BUGS.md)
            call.TailCallKind = Att(element, "tailCall") switch
            {
                "self" => UserFunctionCall.SelfTailCall,
                "foreign" => UserFunctionCall.ForeignTailCall,
                _ => UserFunctionCall.NotTailCall,
            };
            loader.AddComponentFixup(call);
            return call;
        };

        EMap["ufRef"] = (loader, element) =>
        {
            var name = loader.GetQNameAttribute(element, "name")!;
            var call = new UserFunctionReference(new SymbolicName.F(name, loader.GetIntegerAttribute(element, "arity")));
            call.BindingSlot = loader.GetIntegerAttribute(element, "bSlot");
            loader.AddComponentFixup(call);
            return call;
        };

        EMap["union"] = (loader, element) => new VennExpression(
            loader.GetFirstChildExpression(element)!, OperatorSymbol.Union, loader.GetSecondChildExpression(element)!);

        EMap["useAS"] = (loader, element) =>
        {
            var use = new UseAttributeSet(loader.GetQNameAttribute(element, "name")!, Att(element, "flags") == "s");
            use.BindingSlot = loader.GetIntegerAttribute(element, "bSlot");
            loader.AddComponentFixup(use);
            return use;
        };

        EMap["valueOf"] = (loader, element) =>
        {
            var flags = Flags(element);
            var result = new ValueOf(loader.GetFirstChildExpression(element)!, flags.IndexOf('d') >= 0, flags.IndexOf('e') >= 0);
            if (loader.GetExpressionWithRole(element, "cdata") is not null)
            {
                // XSLT 4.0's cdata option needs Saxon-PE
                throw NotPorted("the cdata option of xsl:value-of (XSLT 4.0)");
            }
            return result;
        };

        EMap["varRef"] = (loader, element) =>
        {
            var name = loader.GetQNameAttribute(element, "name")!;
            var binding = FindLocalBinding(loader.LocalBindings, name)
                ?? throw new XPathException("No binding found for local variable " + name);
            return new LocalVariableReference(binding) { SlotNumber = loader.GetIntegerAttribute(element, "slot") };
        };

        EMap["vc"] = (loader, element) =>
        {
            var op = ParseValueComparisonOperator(Att(element, "op"));
            var vc = new ValueComparison(loader.GetFirstChildExpression(element)!, op, loader.GetSecondChildExpression(element)!);
            var onEmptyAtt = Att(element, "onEmpty");
            if (onEmptyAtt is not null)
            {
                vc.ResultWhenEmpty = BooleanValue.Get(onEmptyAtt == "1");
            }
            return vc;
        };
    }

    private static QuantifiedExpression LoadQuantified(PackageLoaderHE loader, INodeInfo element, QuantifiedExpression.Qualifier op)
    {
        var qEx = new QuantifiedExpression();
        qEx.Operator = op;
        qEx.Sequence = loader.GetFirstChildExpression(element)!;
        qEx.RequiredType = loader.ParseAlphaCode(element, "as");
        qEx.SlotNumber = loader.GetIntegerAttribute(element, "slot");
        qEx.VariableQName = loader.GetQNameAttribute(element, "var")!;
        loader.LocalBindings.Push(qEx);
        var action = loader.GetSecondChildExpression(element)!;
        loader.LocalBindings.Pop();
        qEx.Action = action;
        return qEx;
    }

    // The validation and type attributes of an instruction that makes nodes.
    private (int Validation, ISchemaType? SchemaType) ValidationAttributes(INodeInfo element)
    {
        var validation = Validation.Skip;
        var valAtt = Att(element, "validation");
        if (valAtt is not null)
        {
            validation = Validation.GetCode(valAtt);
        }
        var schemaType = GetTypeAttribute(element, "type");
        if (schemaType is not null)
        {
            validation = Validation.ByType;
        }
        return (validation, schemaType);
    }

    private static IQNameTest ParseQNameTestList(string value, NamePool pool)
    {
        var list = new List<IQNameTest>();
        foreach (var t in value.Split(' '))
        {
            if (t == "*")
            {
                list.Add(AnyQNameTest.Instance);
            }
            else if (t.StartsWith("*:", StringComparison.Ordinal))
            {
                list.Add(new LocalQNameTest(t.Substring(2)));
            }
            else if (t.EndsWith("}*", StringComparison.Ordinal))
            {
                list.Add(new NamespaceQNameTest(NamespaceUri.Of(t.Substring(2, t.Length - 4))));
            }
            else
            {
                list.Add(new SpecificQNameTest(StructuredQName.FromEQName40(t), pool));
            }
        }
        return list.Count == 1 ? list[0] : new UnionQNameTest(list);
    }
}
