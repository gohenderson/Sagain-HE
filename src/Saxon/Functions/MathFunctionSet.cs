// Ported from net/sf/saxon/functions/MathFunctionSet.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Functions.Registry;
using Sagain.Om;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The functions in the <c>math:</c> namespace.</summary>
/// <remarks>
/// Java's <c>java.lang.Math</c> functions are <see cref="Math"/>'s, which may differ from them
/// in the last bit for some arguments (Java allows its own <c>Math</c> that much too).
/// </remarks>
internal sealed class MathFunctionSet : BuiltInFunctionSet
{
    private static readonly MathFunctionSet TheInstance31 = new(31);
    private static readonly MathFunctionSet TheInstance40 = new(40);

    /// <summary>The function set for an XPath version.</summary>
    /// <param name="version">The version times ten: 40 adds XPath 4.0's functions.</param>
    public static MathFunctionSet GetInstance(int version) => version >= 40 ? TheInstance40 : TheInstance31;

    private MathFunctionSet(int xpathVersion)
    {
        Init(xpathVersion);
    }

    private void Reg1(string name, Func<double, double> method) =>
        Register(name, 1, e => e.Populate(() => new TrigFn1(method), BuiltInAtomicType.Double, Opt, Card0)
            .Arg(0, BuiltInAtomicType.Double, Opt, Empty));

    private void Init(int xpathVersion)
    {
        Register("pi", 0, e => e.Populate(() => new PiFn(), BuiltInAtomicType.Double, One, 0));
        Reg1("sin", Math.Sin);
        Reg1("cos", Math.Cos);
        Reg1("tan", Math.Tan);
        Reg1("asin", Math.Asin);
        Reg1("acos", Math.Acos);
        Reg1("atan", Math.Atan);
        Reg1("sqrt", Math.Sqrt);
        Reg1("log", Math.Log);
        Reg1("log10", Math.Log10);
        Reg1("exp", Math.Exp);
        Reg1("exp10", input => Math.Pow(10, input));
        Register("pow", 2, e => e.Populate(() => new PowFn(), BuiltInAtomicType.Double, Opt, Card0)
            .Arg(0, BuiltInAtomicType.Double, Opt, Empty)
            .Arg(1, NumericType.Instance, One, null));
        Register("atan2", 2, e => e.Populate(() => new Atan2Fn(), BuiltInAtomicType.Double, One, 0)
            .Arg(0, BuiltInAtomicType.Double, One, null)
            .Arg(1, BuiltInAtomicType.Double, One, null));
        if (xpathVersion >= 40)
        {
            Register("e", 0, e => e.Populate(() => new EFn(), BuiltInAtomicType.Double, One, 0));
            Reg1("sinh", Math.Sinh);
            Reg1("cosh", Math.Cosh);
            Reg1("tanh", Math.Tanh);
        }
    }

    /// <inheritdoc/>
    public override NamespaceUri Namespace => NamespaceUri.Math;

    /// <inheritdoc/>
    public override string ConventionalPrefix => "math";

    /// <summary>The function <c>math:pi()</c>.</summary>
    public class PiFn : SystemFunction
    {
        /// <inheritdoc/>
        public override Expression MakeFunctionCall(params Expression[] arguments) => Literal.MakeLiteral(new DoubleValue(Math.PI));

        /// <inheritdoc/>
        public override ISequence Call(IXPathContext context, ISequence[] arguments) => new DoubleValue(Math.PI);
    }

    /// <summary>The function <c>math:e()</c> (XPath 4.0).</summary>
    public class EFn : SystemFunction
    {
        /// <inheritdoc/>
        public override Expression MakeFunctionCall(params Expression[] arguments) => Literal.MakeLiteral(new DoubleValue(Math.E));

        /// <inheritdoc/>
        public override ISequence Call(IXPathContext context, ISequence[] arguments) => new DoubleValue(Math.E);
    }

    /// <summary>A function of one double, such as <c>math:sin()</c>.</summary>
    public class TrigFn1 : SystemFunction
    {
        private readonly Func<double, double> _method;

        /// <summary>Creates the function.</summary>
        /// <param name="method">What it computes.</param>
        public TrigFn1(Func<double, double> method)
        {
            _method = method;
        }

        /// <inheritdoc/>
        public override ISequence Call(IXPathContext context, ISequence[] arguments)
        {
            if (arguments is null)
            {
                throw new ArgumentNullException(nameof(arguments));
            }
            var input = (DoubleValue?)arguments[0].Head();
            return input is null ? EmptySequence.Instance : new DoubleValue(_method(input.ToDouble()));
        }
    }

    /// <summary>The function <c>math:pow()</c>.</summary>
    public class PowFn : SystemFunction
    {
        /// <inheritdoc/>
        public override ISequence Call(IXPathContext context, ISequence[] arguments)
        {
            if (arguments is null)
            {
                throw new ArgumentNullException(nameof(arguments));
            }
            var x = (DoubleValue?)arguments[0].Head();
            if (x is null)
            {
                return EmptySequence.Instance;
            }
            var dx = x.ToDouble();
            if (dx == 1)
            {
                return x;
            }
            var y = (NumericValue)arguments[1].Head()!;
            var dy = y.ToDouble();
            if (dx == -1 && double.IsInfinity(dy))
            {
                return new DoubleValue(1.0e0);
            }
            return new DoubleValue(Math.Pow(dx, dy));
        }
    }

    /// <summary>The function <c>math:atan2()</c>.</summary>
    public class Atan2Fn : SystemFunction
    {
        /// <inheritdoc/>
        public override ISequence Call(IXPathContext context, ISequence[] arguments)
        {
            if (arguments is null)
            {
                throw new ArgumentNullException(nameof(arguments));
            }
            var y = (DoubleValue)arguments[0].Head()!;
            var x = (DoubleValue)arguments[1].Head()!;
            return new DoubleValue(Math.Atan2(y.ToDouble(), x.ToDouble()));
        }
    }
}
