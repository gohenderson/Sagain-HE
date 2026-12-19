// Ported from net/sf/saxon/expr/StringLiteral.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>A literal whose value is a single string.</summary>
internal class StringLiteral : Literal
{
    private readonly string _valueAsString;

    /// <summary>A string literal holding a string value (kept as a twine, for fast access by position).</summary>
    /// <param name="value">The value.</param>
    public StringLiteral(StringValue value)
        : base(Entwine(value))
    {
        _valueAsString = value.StringValue;
    }

    /// <summary>A string literal holding a string.</summary>
    /// <param name="value">The value.</param>
    public StringLiteral(UnicodeString value)
        : this(new StringValue(value))
    {
    }

    /// <summary>A string literal holding a .NET string.</summary>
    /// <param name="value">The value.</param>
    public StringLiteral(string value)
        : this(new StringValue(StringTool.FromCharSequence(value)))
    {
    }

    private static StringValue Entwine(StringValue value)
    {
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }
        var us = value.UnicodeStringValue;
        if (us is Twine8 or Twine16 or Twine24 or EmptyUnicodeString or UnicodeChar)
        {
            return value;
        }
        var twine = TwineBuilder.Make(value.StringLength32).Append(us).ToUnicodeString();
        return new StringValue(twine, value.ItemType);
    }

    /// <summary>The value, as a string value.</summary>
    public override IGroundedValue GroundedValue => (StringValue)base.GroundedValue;

    /// <summary>The value, as a string value.</summary>
    public StringValue StringValue => (StringValue)base.GroundedValue;

    /// <summary>The value, as a string.</summary>
    public UnicodeString UnicodeString => StringValue.UnicodeStringValue;

    /// <summary>The value, as a .NET string.</summary>
    public string Stringify() => _valueAsString;

    /// <inheritdoc/>
    public override Expression Copy(RebindingMap rebindings)
    {
        var stringLiteral = new StringLiteral(StringValue);
        ExpressionTool.CopyLocationInfo(this, stringLiteral);
        return stringLiteral;
    }

    /// <inheritdoc/>
    public override bool IsInstance(SequenceType req, TypeHierarchy th)
    {
        if (req is null)
        {
            throw new ArgumentNullException(nameof(req));
        }
        if ((req.Cardinality & StaticProperty.AllowsOne) == 0)
        {
            return false;
        }
        return req.PrimaryType.Matches(StringValue);
    }

    /// <inheritdoc/>
    public override string ToShortString() => "\"" + Err.Truncate30(UnicodeString) + "\"";
}
