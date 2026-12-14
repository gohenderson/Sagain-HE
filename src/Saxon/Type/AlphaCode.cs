// Ported from net/sf/saxon/type/AlphaCode.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Text;
using Saxon.Expr;
using Saxon.Lib;
using Saxon.Ma.Arrays;
using Saxon.Ma.Map;
using Saxon.Om;
using Saxon.Pattern.QName;
using Saxon.Type.GNode;
using Saxon.Value;

namespace Saxon.Type;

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
/// <para>Not ported yet: reading an alphacode back as a type (<c>toItemType</c>,
/// <c>toSequenceType</c>, <c>toQNameTest</c> and their parser), which only SEF loading needs.
/// Not ported: the cases for Saxon-PE's types (singleton enumeration types, JNode types with a
/// selector or value type) and for schema-aware node tests (<c>SchemaNodeTest</c>), which
/// Saxon-HE never makes.</para>
/// </remarks>
public static class AlphaCode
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
                result.EnumValues = enumType.Values.Select(v => v.ToString()).ToList();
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
                            result.Members = union.PlainMemberTypes.Select(MakeTree).ToList();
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
                result.Members = choice.Alternatives.Select(MakeTree).ToList();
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
                        result.ArgTypes = argTypes.Select(MakeTree).ToList();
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
            sb.Append(" s{").Append(string.Join("|", tree.EnumValues!.Select(EscapeEnumValue))).Append('}');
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
