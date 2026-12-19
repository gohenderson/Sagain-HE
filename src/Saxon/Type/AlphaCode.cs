// Ported from net/sf/saxon/type/AlphaCode.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using System.Text;
using Sagain.Expr;
using Sagain.Lib;
using Sagain.Ma.Arrays;
using Sagain.Ma.JNode;
using Sagain.Ma.Map;
using Sagain.Om;
using Sagain.Pattern;
using Sagain.Pattern.QName;
using Sagain.Type.GNode;
using Sagain.Value;

namespace Sagain.Type;

/// <summary>
/// The alphacode of a sequence type or item type: a compact, context-independent string for it,
/// used by <c>explain</c> and in SEF files (Java <c>AlphaCode</c>).
/// </summary>
/// <remarks>
/// <para>The first character is the occurrence indicator (<c>*</c>, <c>+</c>, <c>?</c>, <c>0</c>
/// or <c>1</c>), then the item type's primary code (<see cref="IItemType.BasicAlphaCode"/>), chosen
/// so that one type's code is a prefix of another's exactly when it's a supertype; then, separated
/// by spaces, the parts that say more: <c>n</c> a name, <c>c</c> a content type, <c>k[..]</c> a key
/// type, <c>v[..]</c> a value type, <c>r[..]</c> a result type, <c>a[..]</c> argument types,
/// <c>m[..]</c> member types, <c>e[..]</c> a document's element type, <c>f[..]</c> record fields and
/// <c>s{..}</c> enumeration values.</para>
/// <para>Reading an alphacode back as a type (<see cref="ToSequenceType"/>,
/// <see cref="ToItemType"/>) is for loading SEF files. As in Saxon-HE, the only schema is the
/// built-in one, so a name outside the XML Schema namespace is an unknown type, and
/// <c>schema-element()</c> and <c>schema-attribute()</c> become plain element and attribute
/// tests. Not ported: <c>fromXdmMap</c> (for Saxonica's own XX compiler), and the cases for Saxon-PE's types (singleton enumeration types, JNode types with a
/// selector or value type) and for schema-aware node tests (<c>SchemaNodeTest</c>), which
/// Saxon-HE never makes.</para>
/// </remarks>
internal static class AlphaCode
{
    private const string SchemaPrefix = "Q{" + NamespaceConstant.Schema + "}";

    private sealed class AlphaCodeTree
    {
        public string Principal = "";
        public string Cardinality = "1";
        public string? Name;
        public string? Content;
        public bool Nillable;
        public List<string>? EnumValues;
        public List<AlphaCodeTree>? Members;
        public AlphaCodeTree? ElementType;
        public AlphaCodeTree? KeyType;
        public AlphaCodeTree? ValueType;
        public AlphaCodeTree? ResultType;
        public List<AlphaCodeTree>? ArgTypes;
        public List<string>? FieldNames;
        public HashSet<string>? OptionalFieldNames;
        public bool HasVennOperands;
    }

    /// <summary>The alphacode of an item type, with no occurrence indicator.</summary>
    /// <param name="type">The item type.</param>
    /// <returns>The alphacode.</returns>
    public static string FromItemType(IItemType type)
    {
        if (type is null)
        {
            throw new ArgumentNullException(nameof(type));
        }
        var tree = MakeTree(type);
        var sb = new StringBuilder();
        AlphaCodeFromTree(tree, false, sb);
        return sb.ToString().Trim();
    }

    /// <summary>The alphacode of a sequence type, starting with its occurrence indicator.</summary>
    /// <param name="type">The sequence type.</param>
    /// <returns>The alphacode.</returns>
    public static string FromSequenceType(SequenceType type)
    {
        if (type is null)
        {
            throw new ArgumentNullException(nameof(type));
        }
        if (ReferenceEquals(type, SequenceType.EmptySequence))
        {
            return "0";
        }
        var s = FromItemType(type.PrimaryType);
        return type.Cardinality == StaticProperty.ExactlyOne
            ? "1" + s
            : Value.Cardinality.GetOccurrenceIndicator(type.Cardinality) + s;
    }

    private static AlphaCodeTree MakeTree(SequenceType sequenceType)
    {
        var tree = MakeTree(sequenceType.PrimaryType);
        if (sequenceType.Cardinality != StaticProperty.ExactlyOne)
        {
            tree.Cardinality = Value.Cardinality.GetOccurrenceIndicator(sequenceType.Cardinality);
        }
        return tree;
    }

    private static AlphaCodeTree MakeTree(IItemType primary)
    {
        var result = new AlphaCodeTree { Principal = primary.BasicAlphaCode };
        switch (primary)
        {
            case EnumerationUnionType enumType:
                result.Principal = "ASE";
                result.EnumValues = [];
                foreach (var v in enumType.Values)
                {
                    result.EnumValues.Add(v.ToString());
                }
                break;
            case IAtomicType at when !at.IsBuiltInType:
                result.Name = at.EQName;
                break;
            case IUnionType union:
                {
                    var name = union.TypeName;
                    if (name.HasUri(NamespaceUri.Schema))
                    {
                        // the built-in union types xs:numeric and xs:error
                        result.Name = "~" + name.LocalPart;
                    }
                    else if (name.HasUri(NamespaceUri.Anonymous))
                    {
                        // Saxon's anonymous union types, union(A, B, C)
                        try
                        {
                            var members = new List<AlphaCodeTree>();
                            foreach (var member in union.PlainMemberTypes)
                            {
                                members.Add(MakeTree(member));
                            }
                            result.Members = members;
                        }
                        catch (MissingComponentException)
                        {
                            // no action
                        }
                    }
                    else
                    {
                        result.Name = name.EQName;
                    }
                    break;
                }
            case ChoiceItemType choice:
                result.Members = [];
                foreach (var alternative in choice.Alternatives)
                {
                    result.Members.Add(MakeTree(alternative));
                }
                break;
            case NamedXNodeType named:
                if (!ReferenceEquals(named.AllowedNodeNames, AnyQNameTest.Instance))
                {
                    result.Name = named.AllowedNodeNames.ExportQNameTest();
                }
                result.Content = named.ContentType.EQName;
                result.Nillable = named.IsNillable;
                break;
            case DocumentNodeType doc:
                result.ElementType = MakeTree(doc.ElementTest);
                break;
            case ArrayItemType array:
                if (!ReferenceEquals(array.MemberType, SequenceType.AnySequence))
                {
                    result.ValueType = MakeTree(array.MemberType);
                }
                break;
            case RecordType rec:
                if (rec.Name is not null)
                {
                    result.Name = rec.Name.EQName;
                }
                else
                {
                    result.OptionalFieldNames = [];
                    result.FieldNames = [];
                    result.ArgTypes = [];
                    foreach (var s in rec.FieldNames)
                    {
                        result.FieldNames.Add(s);
                        result.ArgTypes.Add(MakeTree(rec.GetFieldType(s)!));
                        if (rec.IsOptionalField(s))
                        {
                            result.OptionalFieldNames.Add(s);
                        }
                    }
                }
                break;
            case MapType map:
                if (!ReferenceEquals(map.KeyType, BuiltInAtomicType.AnyAtomic))
                {
                    result.KeyType = MakeTree(map.KeyType);
                }
                if (!ReferenceEquals(map.ValueType, SequenceType.AnySequence))
                {
                    result.ValueType = MakeTree(map.ValueType);
                }
                break;
            case IFunctionItemType fn:
                {
                    if (!ReferenceEquals(fn.ResultType, SequenceType.AnySequence))
                    {
                        result.ResultType = MakeTree(fn.ResultType);
                    }
                    if (fn.ArgumentTypes is { } argTypes)
                    {
                        result.ArgTypes = [];
                        foreach (var argType in argTypes)
                        {
                            result.ArgTypes.Add(MakeTree(argType));
                        }
                    }
                    break;
                }
            case ExternalObjectType ext:
                result.Name = ext.Name;
                break;
        }
        return result;
    }

    private static string AbbreviateEQName(string eqName) =>
        eqName.StartsWith(SchemaPrefix, StringComparison.Ordinal) ? "~" + eqName.Substring(SchemaPrefix.Length) : eqName;

    private static void AlphaCodeFromTree(AlphaCodeTree tree, bool withCardinality, StringBuilder sb)
    {
        if (withCardinality)
        {
            sb.Append(tree.Cardinality);
        }
        sb.Append(tree.Principal);
        if (tree.Principal == "ASE")
        {
            sb.Append(" s{");
            for (var i = 0; i < tree.EnumValues!.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append('|');
                }
                sb.Append(EscapeEnumValue(tree.EnumValues[i]));
            }
            sb.Append('}');
        }
        if (tree.Name is not null)
        {
            sb.Append(" n").Append(AbbreviateEQName(tree.Name.Replace(' ', '|')));
        }
        if (tree.Content is not null)
        {
            var display = AbbreviateEQName(tree.Content) + (tree.Nillable ? "?" : "");
            if (display != "~anyType?")
            {
                sb.Append(" c").Append(display);
            }
        }
        AppendSubtree(sb, " k[", tree.KeyType, false);
        AppendSubtree(sb, " v[", tree.ValueType, true);
        AppendSubtree(sb, " r[", tree.ResultType, true);
        AppendList(sb, " a[", tree.ArgTypes, true);
        AppendList(sb, " m[", tree.Members, false);
        AppendSubtree(sb, " e[", tree.ElementType, false);
        if (tree.FieldNames is not null)
        {
            sb.Append(" f[");
            var first = true;
            foreach (var s in tree.FieldNames)
            {
                if (!first)
                {
                    sb.Append(',');
                }
                first = false;
                sb.Append(EscapeNCName(s));
                if (tree.OptionalFieldNames!.Contains(s))
                {
                    sb.Append('?');
                }
            }
            sb.Append(']');
        }
    }

    private static void AppendSubtree(StringBuilder sb, string start, AlphaCodeTree? tree, bool withCardinality)
    {
        if (tree is not null)
        {
            sb.Append(start);
            AlphaCodeFromTree(tree, withCardinality, sb);
            sb.Append(']');
        }
    }

    private static void AppendList(StringBuilder sb, string start, List<AlphaCodeTree>? trees, bool withCardinality)
    {
        if (trees is not null)
        {
            sb.Append(start);
            for (var i = 0; i < trees.Count; i++)
            {
                if (i != 0)
                {
                    sb.Append(',');
                }
                AlphaCodeFromTree(trees[i], withCardinality, sb);
            }
            sb.Append(']');
        }
    }

    /// <summary>The sequence type an alphacode stands for (Java <c>toSequenceType</c>).</summary>
    /// <param name="input">The alphacode.</param>
    /// <param name="config">The configuration.</param>
    /// <returns>The sequence type.</returns>
    /// <exception cref="ArgumentException">The input isn't a valid alphacode.</exception>
    /// <exception cref="InvalidOperationException">The input isn't a valid alphacode.</exception>
    public static SequenceType ToSequenceType(string input, Configuration config)
    {
        if (input is null)
        {
            throw new ArgumentNullException(nameof(input));
        }
        if (config is null)
        {
            throw new ArgumentNullException(nameof(config));
        }
        var tree = new AlphaCodeParser(input).ParseType();
        return SequenceTypeFromTree(tree, config);
    }

    /// <summary>The item type an alphacode stands for (Java <c>toItemType</c>). The occurrence
    /// indicator may be left out, or be <c>1</c>.</summary>
    /// <param name="input">The alphacode.</param>
    /// <param name="config">The configuration.</param>
    /// <returns>The item type.</returns>
    /// <exception cref="ArgumentException">The input isn't a valid alphacode, or has another
    /// occurrence indicator.</exception>
    public static IItemType ToItemType(string input, Configuration config)
    {
        var st = ToSequenceType(input, config);
        if (st.Cardinality != StaticProperty.ExactlyOne)
        {
            throw new ArgumentException("Supplied alphacode has a cardinality other than 1");
        }
        return st.PrimaryType;
    }

    // Java's AlphaCodeParser with its TreeCallBack, which is the only callback Saxon-HE uses.
    private sealed class AlphaCodeParser(string input)
    {
        private int _position;

        private int NextChar() => _position >= input.Length ? -1 : input[_position++];

        private string NextToken()
        {
            var inBraces = 0;
            var start = _position;
            while (_position < input.Length)
            {
                var ch = input[_position++];
                switch (ch)
                {
                    case '{':
                        inBraces++;
                        break;
                    case '}':
                        inBraces--;
                        break;
                    case ']':
                    case ',':
                        if (inBraces == 0)
                        {
                            return input.Substring(start, --_position - start);
                        }
                        break;
                    case ' ':
                        if (inBraces == 0)
                        {
                            return input.Substring(start, _position - 1 - start);
                        }
                        break;
                }
            }
            return input.Substring(start, _position - start);
        }

        private void Expect(char c)
        {
            var d = NextChar();
            if (d != c)
            {
                throw new InvalidOperationException(
                    "Expected '" + c + "', found '" + (d == -1 ? "<eof>" : ((char)d).ToString()) + "'");
            }
        }

        private char At(int position)
        {
            if (position >= input.Length)
            {
                // Java's String.charAt fails here too
                throw new ArgumentException("Unexpected end of alphacode");
            }
            return input[position];
        }

        public AlphaCodeTree ParseType()
        {
            var tree = new AlphaCodeTree();
            var indicator = NextChar();
            if (indicator < 0)
            {
                tree.Cardinality = "1";
            }
            else if ("*+1?0".IndexOf((char)indicator) >= 0)
            {
                tree.Cardinality = ((char)indicator).ToString();
            }
            else
            {
                tree.Cardinality = "1";
                _position--;
            }
            tree.Principal = NextToken();

            while (_position < input.Length)
            {
                var c = input[_position];
                switch (c)
                {
                    case ']':
                    case ',':
                        return tree;
                    case ' ':
                        _position++;
                        break;
                    case 'n':
                        {
                            _position++;
                            var token = NextToken();
                            if (token.StartsWith("~", StringComparison.Ordinal))
                            {
                                token = SchemaPrefix + token.Substring(1);
                            }
                            tree.Name = token;
                            break;
                        }
                    case 'c':
                        {
                            _position++;
                            var token = NextToken();
                            if (token.StartsWith("~", StringComparison.Ordinal))
                            {
                                token = SchemaPrefix + token.Substring(1);
                            }
                            if (token.EndsWith("?", StringComparison.Ordinal))
                            {
                                tree.Nillable = true;
                                token = token.Substring(0, token.Length - 1);
                            }
                            tree.Content = token;
                            break;
                        }
                    case 'k':
                    case 'r':
                    case 'v':
                    case 'e':
                        {
                            _position++;
                            Expect('[');
                            var nested = ParseType();
                            Expect(']');
                            switch (c)
                            {
                                case 'k': tree.KeyType = nested; break;
                                case 'r': tree.ResultType = nested; break;
                                case 'v': tree.ValueType = nested; break;
                                default: tree.ElementType = nested; break;
                            }
                            break;
                        }
                    case 'a':
                    case 'm':
                    case 'i':
                    case 'u':
                    case 'd':
                        {
                            _position++;
                            Expect('[');
                            var nestedTypes = new List<AlphaCodeTree>();
                            if (At(_position) == ']')
                            {
                                _position++;
                            }
                            else
                            {
                                while (true)
                                {
                                    nestedTypes.Add(ParseType());
                                    if (At(_position) == ',')
                                    {
                                        _position++;
                                    }
                                    else
                                    {
                                        Expect(']');
                                        break;
                                    }
                                }
                            }
                            switch (c)
                            {
                                case 'a': tree.ArgTypes = nestedTypes; break;
                                case 'm': tree.Members = nestedTypes; break;
                                default: tree.HasVennOperands = true; break;
                            }
                            break;
                        }
                    case 'f':
                        {
                            // record field names, "?" after an optional one
                            _position++;
                            Expect('[');
                            var fieldNames = new List<string>();
                            var optional = new HashSet<string>();
                            var currName = new StringBuilder();
                            var escaped = false;
                            while (true)
                            {
                                var ch = At(_position++);
                                if (ch == '\\' && !escaped)
                                {
                                    escaped = true;
                                }
                                else if (ch == '?' && !escaped)
                                {
                                    optional.Add(currName.ToString());
                                }
                                else if (ch == ',' && !escaped)
                                {
                                    fieldNames.Add(currName.ToString());
                                    currName.Clear();
                                    escaped = false;
                                }
                                else if (ch == ']' && !escaped)
                                {
                                    fieldNames.Add(currName.ToString());
                                    tree.FieldNames = fieldNames;
                                    tree.OptionalFieldNames = optional;
                                    break;
                                }
                                else
                                {
                                    currName.Append(ch);
                                    escaped = false;
                                }
                            }
                            break;
                        }
                    case 's':
                        {
                            // enumeration values
                            _position++;
                            Expect('{');
                            var values = new List<string>();
                            var current = new StringBuilder();
                            var escaped = false;
                            while (true)
                            {
                                var ch = At(_position++);
                                if (escaped)
                                {
                                    escaped = false;
                                    current.Append(ch switch
                                    {
                                        's' => ' ',
                                        'n' => '\n',
                                        'r' => '\r',
                                        't' => '\t',
                                        '|' => '|',
                                        '\\' => '\\',
                                        '}' => '}',
                                        _ => throw new ArgumentException("Illegal escape sequence: " + ch),
                                    });
                                }
                                else if (ch == '\\')
                                {
                                    escaped = true;
                                }
                                else if (ch == '|')
                                {
                                    values.Add(current.ToString());
                                    current.Clear();
                                }
                                else if (ch == '}')
                                {
                                    values.Add(current.ToString());
                                    tree.EnumValues = values;
                                    break;
                                }
                                else
                                {
                                    current.Append(ch);
                                }
                            }
                            break;
                        }
                    default:
                        throw new InvalidOperationException("Expected one of n|c|t|k|r|v|a|u|s, found '" + c + "'");
                }
            }
            return tree;
        }
    }

    // Saxon-HE's schema is the built-in one (Java MinimalSchema).
    private static ISchemaType? GetSchemaType(StructuredQName name) =>
        name.HasUri(NamespaceUri.Schema) ? BuiltInType.GetSchemaTypeByLocalName(name.LocalPart) : null;

    private static SequenceType SequenceTypeFromTree(AlphaCodeTree tree, Configuration config)
    {
        var principal = tree.Principal;
        IItemType? itemType = null;
        if (principal.Length == 0)
        {
            itemType = AnyItemType.Instance;
        }
        else if (principal == "ASE")
        {
            itemType = EnumerationUnionType.Of((tree.EnumValues ?? []).ToArray());
        }
        else if (principal.StartsWith("A", StringComparison.Ordinal))
        {
            var builtIn = BuiltInAtomicType.FromAlphaCode(principal)
                ?? throw new ArgumentException("Unknown type " + principal);
            itemType = builtIn;
            if (tree.Name is not null)
            {
                var type = GetSchemaType(StructuredQName.FromEQName40(tree.Name));
                itemType = type as IPlainType
                    ?? throw new ArgumentException("Schema type " + tree.Name + " is not known");
            }
            else if (ReferenceEquals(builtIn, BuiltInAtomicType.AnyAtomic) && tree.Members is not null)
            {
                var members = new List<IItemType>();
                foreach (var m in tree.Members)
                {
                    var st = SequenceTypeFromTree(m, config);
                    if (st.PrimaryType.IsAtomicType)
                    {
                        members.Add(st.PrimaryType);
                    }
                }
                itemType = new LocalUnionType(members);
            }
        }
        else if (principal.StartsWith("N", StringComparison.Ordinal))
        {
            ISchemaType? contentType = null;
            if (tree.Content is not null)
            {
                contentType = GetSchemaType(StructuredQName.FromEQName40(tree.Content))
                    ?? throw new ArgumentException("Unknown type " + tree.Content);
            }
            if (tree.HasVennOperands)
            {
                // Java: UnsupportedOperationException ("TEMPORARILY"). Saxon 13.1 never writes
                // these, but Saxon 12's SEF files can have them.
                throw new NotSupportedException("Combined node tests in alphacodes are not supported");
            }
            var name = tree.Name;
            IQNameTest? qNameTest = name is null ? null : ParseNameTest(name, config);
            var qName = (qNameTest as SpecificQNameTest)?.StructuredQName;
            switch (principal)
            {
                case "N":
                    itemType = AnyXNodeType.Instance;
                    break;
                case "NT":
                    itemType = NodeKindType.Text;
                    break;
                case "NC":
                    itemType = NodeKindType.Comment;
                    break;
                case "NN":
                    itemType = qNameTest is null
                        ? NodeKindType.Namespace
                        : new NamedXNodeType(SaxonType.Namespace, qNameTest, config);
                    break;
                case "NP":
                    itemType = qNameTest is null
                        ? NodeKindType.ProcessingInstruction
                        : new NamedXNodeType(SaxonType.ProcessingInstruction, qNameTest, config);
                    break;
                case "ND":
                    if (tree.ElementType is null)
                    {
                        itemType = NodeKindType.Document;
                    }
                    else
                    {
                        var e = SequenceTypeFromTree(tree.ElementType, config).PrimaryType;
                        itemType = new DocumentNodeType((XNodeType)e);
                    }
                    break;
                case "NE":
                    if (contentType is null)
                    {
                        itemType = qNameTest is null
                            ? NodeKindType.Element
                            : new NamedXNodeType(SaxonType.Element, qNameTest, config);
                    }
                    else
                    {
                        itemType = new NamedXNodeType(SaxonType.Element, qNameTest, contentType, tree.Nillable, config);
                    }
                    break;
                case "NA":
                    if (contentType is null)
                    {
                        itemType = qNameTest is null
                            ? NodeKindType.Attribute
                            : new NamedXNodeType(SaxonType.Attribute, qNameTest, config);
                    }
                    else
                    {
                        itemType = new NamedXNodeType(SaxonType.Attribute, qNameTest, contentType, false, config);
                    }
                    break;
                case "NES":
                    // no element declarations in Saxon-HE's schema
                    itemType = new NamedXNodeType(SaxonType.Element,
                        qName ?? throw new ArgumentException("schema-element() needs a name"), config);
                    break;
                case "NAS":
                    itemType = new NamedXNodeType(SaxonType.Attribute,
                        qName ?? throw new ArgumentException("schema-attribute() needs a name"), config);
                    break;
                default:
                    itemType = AnyXNodeType.Instance;
                    break;
            }
        }
        else if (principal.StartsWith("G", StringComparison.Ordinal))
        {
            itemType = AnyGNodeType.Instance;
        }
        else if (principal == "J")
        {
            if (tree.ValueType is not null)
            {
                // JNode types with a value type (Java SpecificJNodeType) aren't ported
                throw new NotSupportedException("JNode types with a value type are not supported");
            }
            itemType = AnyJNodeType.Instance;
        }
        else if (principal == "JR")
        {
            // Java RootJNodeType isn't ported
            throw new NotSupportedException("JNode root types are not supported");
        }
        else if (principal.StartsWith("F", StringComparison.Ordinal))
        {
            if (principal == "FA")
            {
                itemType = tree.ValueType is null
                    ? ArrayItemType.AnyArrayType
                    : new ArrayItemType(SequenceTypeFromTree(tree.ValueType, config));
            }
            else if (principal.StartsWith("FM", StringComparison.Ordinal))
            {
                if (tree.Name is not null)
                {
                    var qn = StructuredQName.FromEQName40(tree.Name);
                    if (!qn.HasUri(NamespaceUri.Fn))
                    {
                        throw new ArgumentException("Named record type not in FN namespace");
                    }
                    // Saxon-HE's Configuration.getBuiltInRecordType has none
                    throw new ArgumentException("Unknown built-in record type " + tree.Name);
                }
                else if (tree.FieldNames is null)
                {
                    if (tree.KeyType is not null && tree.ValueType is not null)
                    {
                        var a = (IPlainType)SequenceTypeFromTree(tree.KeyType, config).PrimaryType;
                        var v = SequenceTypeFromTree(tree.ValueType, config);
                        itemType = new MapType(a, v);
                    }
                    else
                    {
                        itemType = MapType.AnyMapType;
                    }
                }
                else
                {
                    var argTypes = tree.ArgTypes ?? throw new ArgumentException("Record type without field types");
                    var fieldTypes = new List<SequenceType>(argTypes.Count);
                    foreach (var t in argTypes)
                    {
                        fieldTypes.Add(SequenceTypeFromTree(t, config));
                    }
                    var record = new RecordType();
                    record.SetDetails(tree.FieldNames, fieldTypes, tree.OptionalFieldNames ?? [], false);
                    itemType = record;
                }
            }
            else if (tree.ArgTypes is null)
            {
                itemType = AnyFunctionType.Instance;
            }
            else
            {
                var r = tree.ResultType is null ? SequenceType.AnySequence : SequenceTypeFromTree(tree.ResultType, config);
                var a = new SequenceType[tree.ArgTypes.Count];
                for (var i = 0; i < a.Length; i++)
                {
                    a[i] = SequenceTypeFromTree(tree.ArgTypes[i], config);
                }
                itemType = new SpecificFunctionType(a, r);
            }
        }
        else if (principal == "U")
        {
            var members = new List<IItemType>();
            var allAtomic = true;
            foreach (var m in tree.Members ?? [])
            {
                var primary = SequenceTypeFromTree(m, config).PrimaryType;
                members.Add(primary);
                if (!primary.IsAtomicType)
                {
                    allAtomic = false;
                }
            }
            itemType = allAtomic ? new LocalUnionType(members) : new ChoiceItemType(members);
        }
        else if (principal.StartsWith("X", StringComparison.Ordinal))
        {
            // Java looks the class up by name; the port's external objects are .NET objects, so
            // this is the .NET type of that name if there is one.
            var dotNetType = typeof(object);
            if (tree.Name is not null)
            {
                var typeName = StructuredQName.FromEQName40(tree.Name).LocalPart;
                dotNetType = System.Type.GetType(typeName, false) ?? typeof(object);
            }
            itemType = DotNetExternalObjectType.Of(dotNetType);
        }
        if (itemType is null)
        {
            throw new ArgumentException("Unknown alphacode " + principal);
        }
        return SequenceType.MakeSequenceType(itemType, Value.Cardinality.FromOccurrenceIndicator(tree.Cardinality));
    }

    private static IQNameTest ParseNameTest(string test, Configuration config)
    {
        if (test.IndexOf('|') >= 0)
        {
            var tests = new List<IQNameTest>();
            foreach (var t in test.Split(['|'], StringSplitOptions.RemoveEmptyEntries))
            {
                tests.Add(ParseNameTest(t, config));
            }
            return new UnionQNameTest(tests);
        }
        if (test.IndexOf('*') >= 0)
        {
            if (test.StartsWith("*:", StringComparison.Ordinal))
            {
                return new LocalQNameTest(test.Substring(2));
            }
            if (test.EndsWith("}*", StringComparison.Ordinal))
            {
                return new NamespaceQNameTest(NamespaceUri.Of(test.Substring(2, test.Length - 4)));
            }
            return AnyQNameTest.Instance;
        }
        return new SpecificQNameTest(StructuredQName.FromEQName40(test), config.NamePool);
    }

    // A name, with a backslash before each ASCII character not allowed in an NCName.
    private static string EscapeNCName(string ncName)
    {
        if (NameChecker.IsValidNCName(ncName))
        {
            return ncName;
        }
        var sb = new StringBuilder();
        foreach (var c in ncName)
        {
            if (c >= 128 || NameChecker.IsNCNameChar(c))
            {
                sb.Append(c);
            }
            else
            {
                sb.Append('\\').Append(c);
            }
        }
        return sb.ToString();
    }

    private static string EscapeEnumValue(string value)
    {
        var sb = new StringBuilder();
        foreach (var c in value)
        {
            switch (c)
            {
                case ' ': sb.Append("\\s"); break;
                case '\t': sb.Append("\\t"); break;
                case '\r': sb.Append("\\r"); break;
                case '\n': sb.Append("\\n"); break;
                case '|': sb.Append("\\|"); break;
                case '}': sb.Append("\\}"); break;
                case '\\': sb.Append("\\\\"); break;
                default: sb.Append(c); break;
            }
        }
        return sb.ToString();
    }
}
