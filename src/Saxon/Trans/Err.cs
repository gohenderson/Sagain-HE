// Ported from net/sf/saxon/trans/Err.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Globalization;
using System.Text;
using Saxon.Om;
using Saxon.Serialize.CharCode;
using Saxon.Str;
using Saxon.Value;

namespace Saxon.Trans;

/// <summary>Helpers for showing values and names in error messages.</summary>
/// <remarks>
/// Not yet ported: depicting nodes and lazily evaluated sequences, <c>wrap(Expression)</c>,
/// <c>describeVisibility</c> and <c>show(Location)</c>, which need <c>om</c>, <c>expr</c>
/// and <c>s9api</c>.
/// </remarks>
public static class Err
{
    /// <summary>The value is an element name: shown as <c>&lt;name&gt;</c>.</summary>
    public const int Element = 1;

    /// <summary>The value is an attribute name: shown as <c>@name</c>.</summary>
    public const int Attribute = 2;

    /// <summary>The value is a function name: shown as <c>name()</c>.</summary>
    public const int Function = 3;

    /// <summary>The value is a value: shown in quotes.</summary>
    public const int Value = 4;

    /// <summary>The value is a variable name: shown as <c>$name</c>.</summary>
    public const int Variable = 5;

    /// <summary>The value is anything else: shown in braces.</summary>
    public const int General = 6;

    /// <summary>The value is a URI: shown abbreviated.</summary>
    public const int Uri = 7;

    /// <summary>The value is an EQName: shown with its URI abbreviated.</summary>
    public const int EQName = 8;

    private static readonly UnicodeString UEllipsis = Latin1.Of("...");

    /// <summary>A string for an error message, in braces, with control characters escaped.</summary>
    public static string Wrap(UnicodeString? cs) => Wrap(cs, General);

    /// <summary>A string for an error message, in braces, with control characters escaped.</summary>
    public static string Wrap(string? cs) => Wrap(cs, General);

    /// <summary>A string for an error message, shown as <paramref name="valueType"/> says (<see cref="Value"/> and so on).</summary>
    public static string Wrap(string? cs, int valueType) => Wrap(cs is null ? null : StringView.Of(cs), valueType);

    /// <summary>A string for an error message, shown as <paramref name="valueType"/> says (<see cref="Value"/> and so on).</summary>
    public static string Wrap(UnicodeString? cs, int valueType)
    {
        if (cs is null)
        {
            return "(NULL)";
        }
        var sb = new StringBuilder(64);
        var len = 0;
        foreach (var c in cs.CodePoints())
        {
            len++;
            switch (c)
            {
                case '\n':
                    sb.Append("\\n");
                    break;
                case '\t':
                    sb.Append("\\t");
                    break;
                case '\r':
                    sb.Append("\\r");
                    break;
                default:
                    if (c < 32)
                    {
                        sb.Append("\\x");
                        sb.Append(c.ToString("x", CultureInfo.InvariantCulture));
                    }
                    else
                    {
                        StringTool.AppendCodePoint(sb, c);
                    }
                    break;
            }
        }
        string s;
        if (valueType is Element or Attribute)
        {
            s = sb.ToString();
            if (s.StartsWith("{", StringComparison.Ordinal))
            {
                s = "Q" + s;
            }
            if (s.StartsWith("Q{", StringComparison.Ordinal))
            {
                try
                {
                    var qn = StructuredQName.FromEQName40(sb.ToString());
                    var uri = AbbreviateUri(qn.NamespaceUri);
                    s = "Q{" + uri + "}" + qn.LocalPart;
                }
#pragma warning disable CA1031 // The Java catches any exception here, and shows the name as it is.
                catch (Exception)
#pragma warning restore CA1031
                {
                    s = sb.ToString();
                }
            }
        }
        else if (valueType == Uri)
        {
            s = AbbreviateUri(sb.ToString());
        }
        else if (valueType == EQName)
        {
            s = AbbreviateEQName(sb.ToString());
        }
        else
        {
            // The Java cuts at 30 UTF-16 code units, after counting code points.
            s = len > 30 ? sb.ToString(0, 30) + "..." : sb.ToString();
        }
        return valueType switch
        {
            Element => "<" + s + ">",
            Attribute => "@" + s,
            Function => s + "()",
            Variable => "$" + s,
            Value => "\"" + s + "\"",
            EQName => s,
            _ => "{" + s + "}",
        };
    }

    /// <summary>An item for an error message (null gives "(*null*)").</summary>
    /// <remarks>
    /// A node is shown by its kind: <c>doc(...)</c>, <c>&lt;name&gt;</c>, <c>@name="value"</c>,
    /// <c>text{...}</c> and so on; any other item by its <see cref="IGroundedValue.ToShortString"/>.
    /// </remarks>
    public static string Depict(IItem? item)
    {
        if (item is null)
        {
            return "(*null*)";
        }
        if (item is INodeInfo node)
        {
            return node.NodeKind switch
            {
                Saxon.Type.SaxonType.Document => "doc(" + AbbreviateUri(node.SystemId) + ")",
                Saxon.Type.SaxonType.Element => "<" + node.DisplayName + ">",
                Saxon.Type.SaxonType.Attribute => "@" + node.DisplayName + "=\"" + node.UnicodeStringValue + "\"",
                Saxon.Type.SaxonType.Text => "text{" + Truncate30(node.UnicodeStringValue) + "}",
                Saxon.Type.SaxonType.Comment => "<!--...-->",
                Saxon.Type.SaxonType.ProcessingInstruction => "<?" + node.LocalPart + "...?>",
                Saxon.Type.SaxonType.Namespace => "xmlns:" + node.LocalPart + "=" + AbbreviateUri(node.StringValue),
                _ => "",
            };
        }
        return item.ToShortString();
    }

    /// <summary>A code point for an error message: <c>'c'(#x63)</c>, or just the hex code.</summary>
    public static string DepictCodepoint(int cp)
    {
        var hexCode = "#x" + cp.ToString("x", CultureInfo.InvariantCulture);
        if (cp is >= 20 and < Utf16CharacterSet.Surrogate1Min)
        {
            return "'" + (char)cp + "'(" + hexCode + ")";
        }
        return hexCode;
    }

    /// <summary>A sequence for an error message: "()", one item, or the first three and the count.</summary>
    /// <remarks>
    /// A closure shows its value once it has been evaluated, and says it hasn't been otherwise;
    /// any other sequence that isn't grounded shows as "(*lazily evaluated*)".
    /// </remarks>
    public static string DepictSequence(ISequence? seq)
    {
        if (seq is null)
        {
            return "(*null*)";
        }
        try
        {
            if (seq is IGroundedValue val)
            {
                if (val.Length == 0)
                {
                    return "()";
                }
                if (val.Length == 1)
                {
                    return Depict(seq.Head());
                }
                return DepictSequenceStart(val.Iterate(), 3, val.Length);
            }
            if (seq is SingletonClosure sc)
            {
                if (!sc.IsBuilt)
                {
                    return "(*not-yet-evaluated singleton*)";
                }
                return sc.AsItem() is { } item ? Depict(item) : "()";
            }
            if (seq is MemoClosure mc)
            {
                return mc.SequenceAsIs is { } built ? DepictSequence(built) : "(*not-yet-evaluated sequence*)";
            }
            return "(*lazily evaluated*)";
        }
#pragma warning disable CA1031 // The Java catches any exception here: a diagnostic mustn't fail.
        catch (Exception)
#pragma warning restore CA1031
        {
            return "(*unreadable*)";
        }
    }

    /// <summary>The first <paramref name="max"/> items of a sequence, and how many there are, for an error message.</summary>
    public static string DepictSequenceStart(ISequenceIterator seq, int max, int actual)
    {
        if (seq is null)
        {
            throw new ArgumentNullException(nameof(seq));
        }
        var sb = new StringBuilder(64);
        var count = 0;
        sb.Append(" (");
        IItem? next;
        while ((next = seq.Next()) is not null)
        {
            if (count++ > 0)
            {
                sb.Append(", ");
            }
            if (count > max)
            {
                sb.Append("... [").Append(actual).Append("])");
                return sb.ToString();
            }
            sb.Append(Depict(next));
        }
        sb.Append(") ");
        return sb.ToString();
    }

    /// <summary>A string's first 30 code points, whitespace collapsed, with "..." if it was cut.</summary>
    public static UnicodeString Truncate30(UnicodeString cs)
    {
        if (cs is null)
        {
            throw new ArgumentNullException(nameof(cs));
        }
        if (cs.Length <= 30)
        {
            return Whitespace.CollapseWhitespace(cs);
        }
        return Whitespace.CollapseWhitespace(cs.Substring(0, 30)).Concat(UEllipsis);
    }

    /// <summary>A location as "file#line", for messages.</summary>
    /// <param name="loc">The location.</param>
    public static string Show(Api.ILocation loc) =>
        AbbreviateUri((loc ?? throw new ArgumentNullException(nameof(loc))).SystemId) + "#" + loc.LineNumber;

    /// <summary>A URI shortened to its last segment, for an error message (null gives "").</summary>
    public static string AbbreviateUri(string? uri)
    {
        if (uri is null)
        {
            return string.Empty;
        }
        var lastSlash = (uri.EndsWith("/", StringComparison.Ordinal) ? uri.Substring(0, uri.Length - 1) : uri).LastIndexOf('/');
        if (lastSlash < 0)
        {
            if (uri.Length > 15)
            {
                uri = "..." + uri.Substring(uri.Length - 15);
            }
            return uri;
        }
        return "..." + uri.Substring(lastSlash);
    }

    /// <summary>A namespace URI shortened to its last segment, for an error message.</summary>
    public static string AbbreviateUri(NamespaceUri uri)
    {
        if (uri is null)
        {
            throw new ArgumentNullException(nameof(uri));
        }
        return AbbreviateUri(uri.ToString());
    }

    /// <summary>An EQName with its URI shortened, for an error message.</summary>
    public static string AbbreviateEQName(string eqName)
    {
        if (eqName is null)
        {
            throw new ArgumentNullException(nameof(eqName));
        }
        try
        {
            if (eqName.StartsWith("{", StringComparison.Ordinal))
            {
                eqName = "Q" + eqName;
            }
            var sq = StructuredQName.FromEQName40(eqName);
            return "Q{" + AbbreviateUri(sq.NamespaceUri) + "}" + sq.LocalPart;
        }
#pragma warning disable CA1031 // The Java catches any exception here, and shows the name as it is.
        catch (Exception)
#pragma warning restore CA1031
        {
            return eqName;
        }
    }

    /// <summary>A genre for an error message: "an atomic value", "a node" and so on.</summary>
    public static string DescribeGenre(Genre genre) => genre switch
    {
        Genre.Any => "any item",
        Genre.Atomic => "an atomic value",
        Genre.XNode => "a node",
        Genre.JNode => "a JNode",
        Genre.Function => "a function",
        Genre.Map => "a map",
        Genre.Array => "an array",
        _ => "an external object",
    };

    /// <summary>"an" if a word starts with a, e, i, o, u or x, otherwise "a" (capitalized if <paramref name="caps"/>).</summary>
    public static string IndefiniteArticleFor(string s, bool caps)
    {
        if (s is null)
        {
            throw new ArgumentNullException(nameof(s));
        }
        if ("aeioux".IndexOf(s[0]) >= 0)
        {
            return caps ? "An" : "an";
        }
        return caps ? "A" : "a";
    }

    /// <summary>A visibility as written in a stylesheet: <c>public</c>, <c>private</c> and so on.</summary>
    /// <param name="vis">The visibility.</param>
    public static string DescribeVisibility(Visibility vis) =>
        vis.ToString().ToLowerInvariant();
}
