// Ported from net/sf/saxon/expr/parser/OperatorSymbol.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Sagain.Expr.Parser;

/// <summary>
/// The meaning of a token as an operator, once the parser has deciphered it from its context
/// (for example <c>*</c> as <see cref="Times"/>). Many symbols, but not all, are XPath operators.
/// </summary>
/// <remarks>The Java enum's <c>toString()</c> is <see cref="OperatorSymbolExtensions.ToDisplayString"/>.</remarks>
internal enum OperatorSymbol
{
#pragma warning disable CS1591 // The members are the operators their names say.
    And,
    Or,
    Plus,
    Times,
    Minus,
    Div,
    IDiv,
    Mod,
    Negate,
    EqualsSymbol,
    NE,
    LT,
    LE,
    GT,
    GE,
    FEQ,
    FNE,
    FLT,
    FLE,
    FGT,
    FGE,
    Is,
    IsNot,
    Precedes,
    Follows,
    PrecedesOrIs,
    FollowsOrIs,
    Union,
    Intersect,
    Except,
    Otherwise,
    Concat,
    To,
    CastAs,
    CastableAs,
    TreatAs,
    InstanceOf,
    FatArrow,
    MappingArrow,
    ThinArrow,
    MethodCall,
    Slash,
    SlashSlash,
    Bang,
    Lookup,
    AMFilter,
    NotAnOperator,
#pragma warning restore CS1591
}

/// <summary>The display form of an <see cref="OperatorSymbol"/> (Java <c>OperatorSymbol.toString()</c>).</summary>
internal static class OperatorSymbolExtensions
{
    /// <summary>The operator as written in XPath, for example <c>div</c> or <c>!=</c>.</summary>
    /// <param name="op">The operator.</param>
    public static string ToDisplayString(this OperatorSymbol op) => op switch
    {
        OperatorSymbol.And => "and",
        OperatorSymbol.Or => "or",
        OperatorSymbol.Plus => "+",
        OperatorSymbol.Times => "*",
        OperatorSymbol.Minus => "-",
        OperatorSymbol.Negate => "-",
        OperatorSymbol.Div => "div",
        OperatorSymbol.IDiv => "idiv",
        OperatorSymbol.Mod => "mod",
        OperatorSymbol.EqualsSymbol => "=",
        OperatorSymbol.NE => "!=",
        OperatorSymbol.LT => "<",
        OperatorSymbol.LE => "<=",
        OperatorSymbol.GT => ">",
        OperatorSymbol.GE => ">=",
        OperatorSymbol.FEQ => "eq",
        OperatorSymbol.FNE => "ne",
        OperatorSymbol.FLT => "lt",
        OperatorSymbol.FLE => "le",
        OperatorSymbol.FGT => "gt",
        OperatorSymbol.FGE => "ge",
        OperatorSymbol.Is => "is",
        OperatorSymbol.IsNot => "is-not",
        OperatorSymbol.Precedes => "<<",
        OperatorSymbol.Follows => ">>",
        OperatorSymbol.PrecedesOrIs => "precedes-or-is",
        OperatorSymbol.FollowsOrIs => "follows-or-is",
        OperatorSymbol.Union => "union",
        OperatorSymbol.Intersect => "intersect",
        OperatorSymbol.Except => "except",
        OperatorSymbol.Otherwise => "otherwise",
        OperatorSymbol.Concat => "||",
        OperatorSymbol.To => "to",
        OperatorSymbol.CastAs => "cast as",
        OperatorSymbol.CastableAs => "castable as",
        OperatorSymbol.InstanceOf => "instance of",
        OperatorSymbol.TreatAs => "treat as",
        OperatorSymbol.FatArrow => "=>",
        OperatorSymbol.ThinArrow => "->",
        OperatorSymbol.MappingArrow => "=!>",
        OperatorSymbol.MethodCall => "?>",
        OperatorSymbol.Slash => "/",
        OperatorSymbol.SlashSlash => "//",
        OperatorSymbol.Bang => "!",
        OperatorSymbol.Lookup => "?",
        OperatorSymbol.AMFilter => "?[]",
        _ => "<unknown op>",
    };
}
