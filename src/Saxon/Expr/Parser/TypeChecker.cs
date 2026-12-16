// Ported from net/sf/saxon/expr/parser/TypeChecker.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Lib;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Type.Coercion;
using Sagain.Value;

namespace Sagain.Expr.Parser;

/// <summary>
/// Static type checking: checks a supplied expression against a required type at compile time,
/// adding run-time checks and conversions where they're needed, and raising a type error where
/// the expression can never succeed.
/// </summary>
/// <remarks>
/// Not ported: the branch for Java external object types (Java extension functions). XPath 1.0 compatibility mode uses the
/// subclass <see cref="Compat.TypeChecker10"/>.
/// </remarks>
internal class TypeChecker
{
    private static readonly UType EbvItemTypes = UType.Boolean
        .Union(UType.String)
        .Union(UType.AnyUri)
        .Union(UType.UntypedAtomic)
        .Union(UType.Numeric)
        .Union(UType.XNode)
        .Union(UType.JNode)
        .Union(UType.Extension);

    /// <summary>
    /// Checks an expression against a required type, applying the coercion rules (atomization,
    /// promotion and so on) as needed.
    /// </summary>
    /// <param name="supplied">The supplied expression.</param>
    /// <param name="req">The required type.</param>
    /// <param name="roleSupplier">Describes the expression's role, for error messages.</param>
    /// <param name="visitor">The expression visitor.</param>
    /// <returns>The expression, possibly wrapped in run-time checks and conversions.</returns>
    /// <exception cref="XPathException">The expression can never deliver a value of the required type.</exception>
    public virtual Expression StaticTypeCheck(Expression supplied, SequenceType req, Func<RoleDiagnostic> roleSupplier,
                                              ExpressionVisitor visitor)
    {
        if (supplied is null)
        {
            throw new ArgumentNullException(nameof(supplied));
        }
        if (req is null)
        {
            throw new ArgumentNullException(nameof(req));
        }
        if (roleSupplier is null)
        {
            throw new ArgumentNullException(nameof(roleSupplier));
        }
        StackGuard.CheckStatic(StackGuard.ExpressionTooDeep, supplied.Location);
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        if (supplied.ImplementsStaticTypeCheck)
        {
            return supplied.StaticTypeCheck(req, false, roleSupplier, visitor);
        }
        var reqItemType = req.PrimaryType;
        var reqCardinality = req.Cardinality;
        var th = visitor.Configuration.TypeHierarchy;

        // Function coercion is necessary even if the supplied function conforms to the required type;
        // but it's not needed if the supplied expression is already a function coercer.
        var forceCoercion = reqItemType is SpecificFunctionType && supplied is not SequenceCoercer;

        if (!forceCoercion)
        {
            // Unless coercion is forced, if the supplied type is a subtype of the required type, no action is needed
            if (supplied is Literal literal && literal.IsInstance(req, th))
            {
                return supplied;
            }
            if (th.IsSubType(supplied.ItemType, reqItemType))
            {
                return Cardinality.Subsumes(reqCardinality, supplied.Cardinality)
                    ? supplied
                    : CardinalityChecker.MakeCardinalityChecker(supplied, reqCardinality, roleSupplier);
            }
        }

        var version = visitor.StaticContext.PackageData.HostLanguageVersion;
        if (reqCardinality != StaticProperty.AllowsZero && supplied.Cardinality != StaticProperty.AllowsZero &&
            !IsCoercible(supplied.ItemType, reqItemType))
        {
            var implausibility = false;
            var message = roleSupplier().ComposeErrorMessage(reqItemType, supplied, th);
            if (Cardinality.AllowsZero(reqCardinality) && Cardinality.AllowsZero(supplied.Cardinality))
            {
                message += ". The only value that could succeed is therefore the empty sequence";
                implausibility = true;
            }
            if (implausibility && (version < 40 || visitor.StaticContext.Configuration.AllowImplausibleExpressions))
            {
                visitor.IssueWarning(message, "XPTY0004", supplied.Location);
            }
            else
            {
                if (implausibility)
                {
                    message += ". Set Feature.ALLOW_IMPLAUSIBLE_EXPRESSIONS to suppress this 4.0 error";
                }
                var errorCode = roleSupplier().ErrorCode;
                var suppliedItemType = supplied.ItemType;
                if (suppliedItemType is IFunctionItemType and not Ma.Arrays.ArrayItemType && reqItemType.IsAtomicType)
                {
                    errorCode = "FOTY0013";
                }
                throw new XPathException(message, errorCode)
                    .AsTypeError()
                    .WithLocation(supplied.Location);
            }
        }

        var result = SequenceCoercer.MakeSequenceCoercer(supplied, req, roleSupplier, version >= 40);
        if (supplied is Literal)
        {
            var eval = result.Iterate(new EarlyEvaluationContext(visitor.Configuration));
            return Literal.MakeLiteral(SequenceTool.ToGroundedValue(eval), supplied);
        }
        return result;
    }

    private static bool IsCoercible(IItemType supplied, IItemType required)
    {
        var uSupplied = supplied.UType;
        var uRequired = required.UType;
        if (uSupplied.Overlaps(uRequired))
        {
            return true;
        }
        if (uSupplied.Overlaps(UType.JNode))
        {
            return true;
        }
        if (uRequired.Overlaps(UType.AnyAtomic))
        {
            return supplied.Genre switch
            {
                Genre.XNode => true,
                Genre.JNode => true,
                Genre.Array => true,
                Genre.Atomic => PossiblePromotions(uSupplied).Overlaps(uRequired),
                Genre.External => true,
                Genre.Any => true,
                _ => false,
            };
        }
        return false;
    }

    private static UType PossiblePromotions(UType input)
    {
        if (input.Equals(UType.UntypedAtomic))
        {
            return UType.AnyAtomic;
        }
        if (input.Equals(UType.String))
        {
            return UType.AnyUri;
        }
        if (input.Equals(UType.AnyUri))
        {
            return UType.String;
        }
        if (input.Overlaps(UType.Numeric))
        {
            return UType.Numeric;
        }
        if (input.Overlaps(UType.Binary))
        {
            return UType.Binary;
        }
        return input;
    }

    /// <summary>Makes an arithmetic expression (XPath 1.0 compatibility mode makes a different one).</summary>
    /// <param name="lhs">The left operand.</param>
    /// <param name="op">The operator.</param>
    /// <param name="rhs">The right operand.</param>
    public virtual Expression MakeArithmeticExpression(Expression lhs, OperatorSymbol op, Expression rhs) =>
        new ArithmeticExpression(lhs, op, rhs);

    /// <summary>Makes a general comparison (XPath 1.0 compatibility mode makes a different one).</summary>
    /// <param name="lhs">The left operand.</param>
    /// <param name="op">The operator.</param>
    /// <param name="rhs">The right operand.</param>
    public virtual Expression MakeGeneralComparison(Expression lhs, OperatorSymbol op, Expression rhs) =>
        new GeneralComparison20(lhs, op, rhs);

    /// <summary>Processes the select expression of <c>xsl:value-of</c> (unchanged, except in 1.0 mode).</summary>
    /// <param name="selectExpression">The select expression.</param>
    /// <param name="config">The configuration.</param>
    public virtual Expression ProcessValueOf(Expression selectExpression, Configuration config) => selectExpression;

    /// <summary>Makes the converter for type promotion to a primitive type, as an exported
    /// expression tree records it.</summary>
    /// <param name="suppliedItemType">The supplied type (unused, as in the Java).</param>
    /// <param name="requiredType">The fingerprint of the required primitive type.</param>
    /// <param name="rules">The conversion rules.</param>
    /// <param name="allow40">Whether XPath 4.0's promotions (to <c>xs:anyURI</c> and the
    /// binary types) are allowed.</param>
    /// <returns>The converter, or null if there's no promotion to the type.</returns>
    public static Converter? MakePromotingConverter(IItemType suppliedItemType, int requiredType, ConversionRules rules, bool allow40)
    {
        _ = suppliedItemType;
        return requiredType switch
        {
            StandardNames.XsDouble => new Converter.PromoterToDouble(rules),
            StandardNames.XsFloat => new Converter.PromoterToFloat(rules),
            StandardNames.XsString => new Converter.PromoterToString(),
            StandardNames.XsAnyUri when allow40 => new Converter.PromoterToAnyUri(),
            StandardNames.XsHexBinary when allow40 => new Converter.PromoterToHexBinary(),
            StandardNames.XsBase64Binary when allow40 => new Converter.PromoterToBase64Binary(),
            _ => null,
        };
    }

    /// <summary>
    /// Checks an expression against a required type without applying the coercion rules: a
    /// subtype is needed (as for XPath 3.1 variable declarations).
    /// </summary>
    /// <param name="supplied">The supplied expression.</param>
    /// <param name="req">The required type.</param>
    /// <param name="roleSupplier">Describes the expression's role, for error messages.</param>
    /// <param name="env">The static context.</param>
    /// <returns>The expression, possibly wrapped in run-time checks.</returns>
    /// <exception cref="XPathException">The expression can never deliver a value of the required type.</exception>
    public static Expression StrictTypeCheck(Expression supplied, SequenceType req, Func<RoleDiagnostic> roleSupplier,
                                             IStaticContext env)
    {
        if (supplied is null)
        {
            throw new ArgumentNullException(nameof(supplied));
        }
        if (req is null)
        {
            throw new ArgumentNullException(nameof(req));
        }
        if (roleSupplier is null)
        {
            throw new ArgumentNullException(nameof(roleSupplier));
        }
        if (env is null)
        {
            throw new ArgumentNullException(nameof(env));
        }
        var exp = supplied;
        var th = env.Configuration.TypeHierarchy;

        var reqItemType = req.PrimaryType;
        var reqCard = req.Cardinality;

        IItemType? suppliedItemType = null;
        var suppliedCard = -1;

        var cardOk = reqCard == StaticProperty.AllowsZeroOrMore;
        if (!cardOk)
        {
            suppliedCard = exp.Cardinality;
            cardOk = Cardinality.Subsumes(reqCard, suppliedCard);
        }

        var itemTypeOk = req.PrimaryType is AnyItemType;
        if (!itemTypeOk)
        {
            suppliedItemType = exp.ItemType;
            var affinity = th.Relationship(reqItemType, suppliedItemType);
            itemTypeOk = affinity is Affinity.SameType or Affinity.Subsumes;
        }

        if (itemTypeOk && cardOk)
        {
            return exp;
        }

        if (suppliedCard == -1)
        {
            suppliedCard = suppliedItemType is ErrorType ? StaticProperty.Empty : exp.Cardinality;
            if (!cardOk)
            {
                cardOk = Cardinality.Subsumes(reqCard, suppliedCard);
            }
        }

        if (cardOk && suppliedCard == StaticProperty.Empty)
        {
            return exp;
        }

        suppliedItemType ??= exp.ItemType;

        if (suppliedCard == StaticProperty.Empty && (reqCard & StaticProperty.AllowsZero) == 0)
        {
            var role = roleSupplier();
            throw new XPathException("An empty sequence is not allowed as the " + role.Message, role.ErrorCode,
                                     supplied.Location)
            {
                IsTypeError = role.IsTypeError,
            };
        }

        var relation = th.Relationship(suppliedItemType, reqItemType);
        if (relation == Affinity.Disjoint)
        {
            if (Cardinality.AllowsZero(suppliedCard) && Cardinality.AllowsZero(reqCard))
            {
                if (suppliedCard != StaticProperty.Empty)
                {
                    var role = roleSupplier();
                    var msg = "Required item type of " + role.Message +
                              " is " + reqItemType +
                              "; supplied value (" + supplied.ToShortString() + ") has item type " +
                              suppliedItemType +
                              ". The expression can succeed only if the supplied value is an empty sequence.";
                    env.IssueWarning(msg, "SXWN9026", supplied.Location);
                }
            }
            else
            {
                var role = roleSupplier();
                var msg = role.ComposeErrorMessage(reqItemType, supplied, th);
                throw new XPathException(msg, role.ErrorCode, supplied.Location)
                {
                    IsTypeError = role.IsTypeError,
                };
            }
        }

        if (!(relation is Affinity.SameType or Affinity.SubsumedBy))
        {
            Expression cexp = new ItemChecker(exp, reqItemType, roleSupplier);
            cexp.AdoptChildExpression(exp);
            exp = cexp;
        }

        if (!cardOk)
        {
            if (exp is Literal)
            {
                var role = roleSupplier();
                throw new XPathException("Required cardinality of " + role.Message +
                                         " is " + Cardinality.Describe(reqCard) +
                                         "; supplied value has cardinality " +
                                         Cardinality.Describe(suppliedCard), role.ErrorCode, supplied.Location)
                {
                    IsTypeError = role.IsTypeError,
                };
            }
            var cexp = CardinalityChecker.MakeCardinalityChecker(exp, reqCard, roleSupplier);
            cexp.AdoptChildExpression(exp);
            exp = cexp;
        }

        return exp;
    }

    /// <summary>
    /// Tests whether a value conforms to a sequence type, returning the error (not thrown) if it
    /// doesn't.
    /// </summary>
    /// <param name="val">The value.</param>
    /// <param name="requiredType">The required type.</param>
    /// <param name="context">The dynamic context.</param>
    /// <returns>Null if the value conforms, otherwise the type error.</returns>
    public static XPathException? TestConformance(ISequence val, SequenceType requiredType, IXPathContext? context)
    {
        if (val is null)
        {
            throw new ArgumentNullException(nameof(val));
        }
        if (requiredType is null)
        {
            throw new ArgumentNullException(nameof(requiredType));
        }
        var reqItemType = requiredType.PrimaryType;
        var iter = val.Iterate();
        var count = 0;
        for (var item = iter.Next(); item is not null; item = iter.Next())
        {
            count++;
            if (!reqItemType.Matches(item))
            {
                return new XPathException("Required type is " + reqItemType +
                                          "; supplied value has type " + UType.GetUType(val.Materialize()))
                    .AsTypeError().WithErrorCode("XPTY0004");
            }
        }

        var reqCardinality = requiredType.Cardinality;
        if (count == 0 && !Cardinality.AllowsZero(reqCardinality))
        {
            return new XPathException("Required type does not allow empty sequence, but supplied value is empty")
                .AsTypeError().WithErrorCode("XPTY0004");
        }
        if (count > 1 && !Cardinality.AllowsMany(reqCardinality))
        {
            return new XPathException("Required type requires a singleton sequence; supplied value contains " +
                                      count.ToString(System.Globalization.CultureInfo.InvariantCulture) + " items")
                .AsTypeError().WithErrorCode("XPTY0004");
        }
        if (count > 0 && reqCardinality == StaticProperty.Empty)
        {
            return new XPathException("Required type requires an empty sequence, but supplied value is non-empty")
                .AsTypeError().WithErrorCode("XPTY0004");
        }
        return null;
    }

    /// <summary>
    /// Checks statically that an expression has an effective boolean value: raises FORG0006 if
    /// its items can never have one.
    /// </summary>
    /// <param name="exp">The expression.</param>
    /// <param name="visitor">The expression visitor.</param>
    /// <exception cref="XPathException">The expression can never have an effective boolean value.</exception>
    public static void EbvTypeCheck(Expression exp, ExpressionVisitor visitor)
    {
        if (exp is null)
        {
            throw new ArgumentNullException(nameof(exp));
        }
        if (visitor is null)
        {
            throw new ArgumentNullException(nameof(visitor));
        }
        if (Cardinality.AllowsZero(exp.Cardinality))
        {
            return;
        }
        var t = exp.ItemType.UType;
        if (!t.Overlaps(EbvItemTypes))
        {
            var message = "Effective boolean value is defined only for sequences containing " +
                          "booleans, strings, numbers, URIs, or nodes. The supplied expression `" + exp.ToShortString() +
                          " delivers items of type " + exp.ItemType;
            // (The Java tests again whether the expression allows an empty sequence; it can't, by now.)
            throw new XPathException(message)
                .WithErrorCode("FORG0006")
                .AsTypeError()
                .WithLocation(exp.Location);
        }
    }
}
