// Ported from net/sf/saxon/type/PrimitiveUType.java (Saxon-HE 13.1).
// Copyright (c) 2013-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Sagain.Type;

/// <summary>
/// The primitive types that <see cref="UType"/>s are made of: seven node kinds, JNodes,
/// functions, the primitive atomic types and external objects. The value of each is its bit
/// in a <see cref="UType"/>.
/// </summary>
internal enum PrimitiveUType
{
    /// <summary>Document nodes.</summary>
    Document = 0,

    /// <summary>Element nodes.</summary>
    Element = 1,

    /// <summary>Attribute nodes.</summary>
    Attribute = 2,

    /// <summary>Text nodes.</summary>
    Text = 3,

    /// <summary>Comment nodes.</summary>
    Comment = 4,

    /// <summary>Processing instruction nodes.</summary>
    Pi = 5,

    /// <summary>Namespace nodes.</summary>
    Namespace = 6,

    /// <summary>JNodes.</summary>
    JNode = 7,

    /// <summary>Function items, maps and arrays.</summary>
    Function = 8,

    /// <summary>xs:string.</summary>
    String = 9,

    /// <summary>xs:boolean.</summary>
    Boolean = 10,

    /// <summary>xs:decimal (and xs:integer).</summary>
    Decimal = 11,

    /// <summary>xs:float.</summary>
    Float = 12,

    /// <summary>xs:double.</summary>
    Double = 13,

    /// <summary>xs:duration.</summary>
    Duration = 14,

    /// <summary>xs:dateTime.</summary>
    DateTime = 15,

    /// <summary>xs:time.</summary>
    Time = 16,

    /// <summary>xs:date.</summary>
    Date = 17,

    /// <summary>xs:gYearMonth.</summary>
    GYearMonth = 18,

    /// <summary>xs:gYear.</summary>
    GYear = 19,

    /// <summary>xs:gMonthDay.</summary>
    GMonthDay = 20,

    /// <summary>xs:gDay.</summary>
    GDay = 21,

    /// <summary>xs:gMonth.</summary>
    GMonth = 22,

    /// <summary>xs:hexBinary.</summary>
    HexBinary = 23,

    /// <summary>xs:base64Binary.</summary>
    Base64Binary = 24,

    /// <summary>xs:anyURI.</summary>
    AnyUri = 25,

    /// <summary>xs:QName.</summary>
    QName = 26,

    /// <summary>xs:NOTATION.</summary>
    Notation = 27,

    /// <summary>xs:untypedAtomic.</summary>
    UntypedAtomic = 28,

    /// <summary>External objects.</summary>
    Extension = 30,
}

/// <summary>
/// The Java enum's methods: C# enums can't have them. New in the port, from
/// <c>PrimitiveUType.java</c>.
/// </summary>
internal static class PrimitiveUTypeExtensions
{
    /// <summary>The bit for this type in a <see cref="UType"/> (Java <c>getBit()</c>).</summary>
    public static int GetBit(this PrimitiveUType type) => (int)type;

    /// <summary>The type as Saxon displays it: "element", "decimal", "anyURI" and so on (Java <c>toString()</c>).</summary>
    public static string ToDisplayString(this PrimitiveUType type) => type switch
    {
        PrimitiveUType.Document => "document",
        PrimitiveUType.Element => "element",
        PrimitiveUType.Attribute => "attribute",
        PrimitiveUType.Text => "text",
        PrimitiveUType.Comment => "comment",
        PrimitiveUType.Pi => "processing-instruction",
        PrimitiveUType.Namespace => "namespace",
        PrimitiveUType.JNode => "JNode",
        PrimitiveUType.Function => "function",
        PrimitiveUType.String => "string",
        PrimitiveUType.Boolean => "boolean",
        PrimitiveUType.Decimal => "decimal",
        PrimitiveUType.Float => "float",
        PrimitiveUType.Double => "double",
        PrimitiveUType.Duration => "duration",
        PrimitiveUType.DateTime => "dateTime",
        PrimitiveUType.Time => "time",
        PrimitiveUType.Date => "date",
        PrimitiveUType.GYearMonth => "gYearMonth",
        PrimitiveUType.GYear => "gYear",
        PrimitiveUType.GMonthDay => "gMonthDay",
        PrimitiveUType.GDay => "gDay",
        PrimitiveUType.GMonth => "gMonth",
        PrimitiveUType.HexBinary => "hexBinary",
        PrimitiveUType.Base64Binary => "base64Binary",
        PrimitiveUType.AnyUri => "anyURI",
        PrimitiveUType.QName => "QName",
        PrimitiveUType.Notation => "NOTATION",
        PrimitiveUType.UntypedAtomic => "untypedAtomic",
        PrimitiveUType.Extension => "external object",
        _ => "???",
    };
}
