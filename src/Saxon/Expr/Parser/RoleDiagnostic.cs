// Ported from net/sf/saxon/expr/parser/RoleDiagnostic.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System;
using System.Globalization;
using System.Text;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr.Parser;

/// <summary>
/// Describes the role of an expression whose type is being checked (for example "the first
/// argument of f()"), so that a type error can say where it happened, and gives the error code.
/// </summary>
internal sealed class RoleDiagnostic
{
    /// <summary>A function argument.</summary>
    public const int Function = 0;
    /// <summary>An operand of a binary expression.</summary>
    public const int BinaryExpr = 1;
    /// <summary>The value in a type operation (cast, treat, instance of).</summary>
    public const int TypeOp = 2;
    /// <summary>The value of a variable.</summary>
    public const int Variable = 3;
    /// <summary>An attribute or content of an XSLT instruction.</summary>
    public const int Instruction = 4;
    /// <summary>A function's result.</summary>
    public const int FunctionResult = 5;
    /// <summary>A sort key.</summary>
    public const int OrderBy = 6;
    /// <summary>A template's result.</summary>
    public const int TemplateResult = 7;
    /// <summary>A parameter's value.</summary>
    public const int Param = 8;
    /// <summary>The operand of unary minus.</summary>
    public const int UnaryExpr = 9;
    /// <summary>An operand of an updating expression.</summary>
    public const int UpdatingExpr = 10;
    /// <summary>The result of xsl:evaluate.</summary>
    public const int EvaluateResult = 12;
    /// <summary>The context item.</summary>
    public const int ContextItem = 13;
    /// <summary>The context item of an axis step.</summary>
    public const int AxisStep = 14;
    /// <summary>An option's value.</summary>
    public const int Option = 15;
    /// <summary>A character map's substitute value.</summary>
    public const int CharacterMapExpansion = 16;
    /// <summary>The value in a "for member" expression.</summary>
    public const int ForMember = 17;
    /// <summary>A named sub-expression.</summary>
    public const int Subexpression = 18;
    /// <summary>A match pattern.</summary>
    public const int MatchPattern = 19;
    /// <summary>Anything else: the operation string is the whole description.</summary>
    public const int Misc = 20;
    /// <summary>The target of a dynamic function call.</summary>
    public const int DynamicFunction = 21;
    /// <summary>An argument of a partial function application.</summary>
    public const int PartialApply = 22;
    /// <summary>An entry in a map constructor.</summary>
    public const int MapConstructor = 23;

    private readonly int _kind;
    private readonly string _operation;
    private readonly int _operand;

    /// <summary>Creates a role description, with error code XPTY0004.</summary>
    /// <param name="kind">One of the constants, such as <see cref="Function"/>.</param>
    /// <param name="operation">The name of the function, operator or variable.</param>
    /// <param name="operand">The operand or argument number, from 0.</param>
    public RoleDiagnostic(int kind, string operation, int operand)
    {
        _kind = kind;
        _operation = operation ?? throw new ArgumentNullException(nameof(operation));
        _operand = operand;
    }

    /// <summary>Creates a role description with a given error code.</summary>
    /// <param name="kind">One of the constants, such as <see cref="Function"/>.</param>
    /// <param name="operation">The name of the function, operator or variable.</param>
    /// <param name="operand">The operand or argument number, from 0.</param>
    /// <param name="errorCode">The error code for a mismatch.</param>
    public RoleDiagnostic(int kind, string operation, int operand, string errorCode)
        : this(kind, operation, operand)
    {
        ErrorCode = errorCode;
    }

    private string _errorCode = "XPTY0004";

    /// <summary>The error code for a mismatch (XPTY0004 by default); setting null leaves it unchanged.</summary>
    public string ErrorCode
    {
        get => _errorCode;
        set
        {
            if (value is not null)
            {
                _errorCode = value;
            }
        }
    }

    /// <summary>Whether a mismatch is a type error (rather than a dynamic error, FORG* or XPDY0050).</summary>
    public bool IsTypeError =>
        !_errorCode.StartsWith("FORG", StringComparison.Ordinal) && _errorCode != "XPDY0050";

    /// <summary>The role, in words, such as "first argument of f()".</summary>
    public string Message
    {
        get
        {
            var name = _operation;
            switch (_kind)
            {
                case Function:
                    if (name == "saxon:call" || name == "saxon:apply")
                    {
                        return _operand == 0
                            ? "target of the dynamic function call"
                            : Ordinal(_operand) + " argument of the dynamic function call";
                    }
                    return Ordinal(_operand + 1) + " argument of " +
                           (name.Length == 0 ? "the anonymous function" : name + "()");
                case BinaryExpr:
                    return Ordinal(_operand + 1) + " operand of '" + name + '\'';
                case UnaryExpr:
                    return "operand of '-'";
                case TypeOp:
                    return "value in '" + name + "' expression";
                case Variable:
                    return name == "saxon:context-item" ? "context item" : "supplied value for variable $" + name;
                case Instruction:
                    {
                        var slash = name.IndexOf('/');
                        var attributeName = "";
                        if (slash >= 0)
                        {
                            attributeName = name.Substring(slash + 1);
                            name = name.Substring(0, slash);
                        }
                        var a = attributeName == "#content" ? "content of " : "@" + attributeName + " attribute of ";
                        return a + (name == "LRE" ? "a literal result element" : name);
                    }
                case Subexpression:
                    {
                        var slash = name.IndexOf('/');
                        var operandName = "";
                        if (slash >= 0)
                        {
                            operandName = name.Substring(slash + 1);
                            name = name.Substring(0, slash);
                        }
                        return operandName + " sub-expression of the " + name + " expression";
                    }
                case FunctionResult:
                    return name.Length == 0 ? "result of the anonymous function" : "result of a call to " + name;
                case TemplateResult:
                    return "result of template " + name;
                case OrderBy:
                    return Ordinal(_operand + 1) + " sort key";
                case Param:
                    return "value of parameter $" + name;
                case UpdatingExpr:
                    return "value of the " + Ordinal(_operand + 1) + " operand of " + name + " expression";
                case EvaluateResult:
                    return "result of the expression {" + name + "} evaluated by xsl:evaluate";
                case ContextItem:
                    return "context item";
                case AxisStep:
                    return "context item for the " + AxisInfo.AxisName[_operand] + " axis";
                case Option:
                    return "value of the " + name + " option";
                case CharacterMapExpansion:
                    return "substitute value for character '" + name + "' in the character map";
                case ForMember:
                    return "'for member $" + name + "' expression";
                case MatchPattern:
                    return "match pattern";
                case DynamicFunction:
                    return "target of a dynamic function call {" + name + "}";
                case Misc:
                    return _operation;
                case PartialApply:
                    if (name == "saxon:call" || name == "saxon:apply")
                    {
                        return _operand == 0
                            ? "target of the partial function application"
                            : Ordinal(_operand) + " argument of the partial function application";
                    }
                    return Ordinal(_operand + 1) + " argument of the partial application of " +
                           (name.Length == 0 ? "the anonymous function" : name + "()");
                case MapConstructor:
                    return Ordinal(_operand) + " entry in the map constructor";
                default:
                    return "";
            }
        }
    }

    /// <summary>"The required item type of the (role) is (type)".</summary>
    /// <param name="requiredItemType">The required item type.</param>
    public string ComposeRequiredMessage(IItemType requiredItemType) =>
        "The required item type of the " + Message + " is " + requiredItemType;

    /// <summary>The message for a supplied value of the wrong item type.</summary>
    /// <param name="requiredItemType">The required item type.</param>
    /// <param name="suppliedItemType">The supplied item type.</param>
    public string ComposeErrorMessage(IItemType requiredItemType, IItemType suppliedItemType) =>
        ComposeRequiredMessage(requiredItemType) + "; supplied value has item type " + suppliedItemType;

    /// <summary>The message for a supplied expression of the wrong item type.</summary>
    /// <param name="requiredItemType">The required item type.</param>
    /// <param name="supplied">The supplied expression.</param>
    /// <param name="th">The type hierarchy.</param>
    public string ComposeErrorMessage(IItemType requiredItemType, Expression supplied, TypeHierarchy th)
    {
        if (supplied is null)
        {
            throw new ArgumentNullException(nameof(supplied));
        }
        if (supplied is Literal literal)
        {
            var s = ComposeRequiredMessage(requiredItemType);
            var more = SequenceType.MakeZeroOrMore(requiredItemType).ExplainMismatch(literal.GroundedValue);
            if (more is not null)
            {
                s = s + ". " + more;
            }
            return s;
        }
        return ComposeRequiredMessage(requiredItemType) +
               ", but the supplied expression {" + supplied.ToShortString() + "} delivers items of type " +
               supplied.ItemType;
    }

    /// <summary>The message for a supplied item of the wrong type.</summary>
    /// <param name="requiredItemType">The required item type.</param>
    /// <param name="item">The supplied item.</param>
    /// <param name="th">The type hierarchy, or null to give no further explanation.</param>
    public string ComposeErrorMessage(IItemType requiredItemType, IItem item, TypeHierarchy? th)
    {
        if (requiredItemType is null)
        {
            throw new ArgumentNullException(nameof(requiredItemType));
        }
        if (item is null)
        {
            throw new ArgumentNullException(nameof(item));
        }
        var message = new StringBuilder(256);
        message.Append(ComposeRequiredMessage(requiredItemType));
        message.Append("; the supplied value ");
        message.Append(Err.Depict(item));
        if (requiredItemType.Genre != item.Genre)
        {
            message.Append(" is ");
            message.Append(Err.DescribeGenre(item.Genre));
        }
        else
        {
            message.Append(" does not match. ");
            if (th is not null)
            {
                var more = requiredItemType.ExplainMismatch(item);
                if (more is not null)
                {
                    message.Append(more);
                }
            }
        }
        return message.ToString();
    }

    /// <summary>The message for a supplied value whose item type is known only as a <see cref="UType"/>.</summary>
    /// <param name="requiredItemType">The required item type.</param>
    /// <param name="suppliedItemType">The supplied value's UType.</param>
    public string ComposeErrorMessage(IItemType requiredItemType, UType suppliedItemType) =>
        ComposeRequiredMessage(requiredItemType) + "; supplied value has item type " + suppliedItemType;

    /// <summary>Saves the role as a string, for export (see <see cref="Reconstruct"/>).</summary>
    public string Save() =>
        _kind.ToString(CultureInfo.InvariantCulture) + "|" + _operand.ToString(CultureInfo.InvariantCulture) + "|" +
        (_errorCode == "XPTY0004" ? "" : _errorCode) + "|" + _operation;

    /// <summary>Rebuilds a role from the output of <see cref="Save"/>.</summary>
    /// <param name="saved">The saved string.</param>
    public static RoleDiagnostic Reconstruct(string saved)
    {
        if (saved is null)
        {
            throw new ArgumentNullException(nameof(saved));
        }
        var v = saved.IndexOf('|');
        var kind = int.Parse(saved.Substring(0, v), CultureInfo.InvariantCulture);
        var w = saved.IndexOf('|', v + 1);
        var operand = int.Parse(saved.Substring(v + 1, w - v - 1), CultureInfo.InvariantCulture);
        var x = saved.IndexOf('|', w + 1);
        var errorCode = saved.Substring(w + 1, x - w - 1);
        var operation = saved.Substring(x + 1);
        var cd = new RoleDiagnostic(kind, operation, operand);
        if (errorCode.Length != 0)
        {
            cd.ErrorCode = errorCode;
        }
        return cd;
    }

    /// <summary>An ordinal in English: "first", "second", "third", then "4th", ..., "21st", "22nd".</summary>
    /// <param name="n">The number.</param>
    public static string Ordinal(int n)
    {
        switch (n)
        {
            case 1:
                return "first";
            case 2:
                return "second";
            case 3:
                return "third";
            default:
                if (n >= 21)
                {
                    switch (n % 10)
                    {
                        case 1:
                            return n.ToString(CultureInfo.InvariantCulture) + "st";
                        case 2:
                            return n.ToString(CultureInfo.InvariantCulture) + "nd";
                        case 3:
                            return n.ToString(CultureInfo.InvariantCulture) + "rd";
                    }
                }
                return n.ToString(CultureInfo.InvariantCulture) + "th";
        }
    }
}
