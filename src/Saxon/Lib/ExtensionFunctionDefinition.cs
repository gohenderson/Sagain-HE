// Ported from net/sf/saxon/lib/ExtensionFunctionDefinition.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Functions;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Lib;

/// <summary>
/// The definition of an extension function written in .NET (an "integrated extension
/// function"): its name, its argument and result types, and how to make a call to it.
/// Register it with <see cref="Configuration.RegisterExtensionFunction"/> or
/// <c>Processor.RegisterExtensionFunction</c>.
/// </summary>
internal abstract class ExtensionFunctionDefinition
{
    /// <summary>The function's name, which must be in a namespace.</summary>
    public abstract StructuredQName FunctionQName { get; }

    /// <summary>The least number of arguments (default: the number of argument types).</summary>
    public virtual int MinimumNumberOfArguments => ArgumentTypes.Length;

    /// <summary>The most arguments (default: <see cref="MinimumNumberOfArguments"/>).</summary>
    public virtual int MaximumNumberOfArguments => MinimumNumberOfArguments;

    /// <summary>
    /// The required types of the arguments; if there are more arguments than types, the last
    /// type applies to the rest.
    /// </summary>
    public abstract SequenceType[] ArgumentTypes { get; }

    /// <summary>The type of the result, given the static types of the arguments.</summary>
    /// <param name="suppliedArgumentTypes">The static types of the arguments.</param>
    public abstract SequenceType GetResultType(SequenceType[] suppliedArgumentTypes);

    /// <summary>
    /// Whether the result can be trusted to have the declared type; if not (the default), it's
    /// checked.
    /// </summary>
    public virtual bool TrustResultType => false;

    /// <summary>Whether the function uses the context item, position or size (default: false).</summary>
    public virtual bool DependsOnFocus => false;

    /// <summary>Whether the function has side effects, so mustn't be moved or removed (default: false).</summary>
    public virtual bool HasSideEffects => false;

    /// <summary>Makes an object that will evaluate one call of the function.</summary>
    public abstract ExtensionFunctionCall MakeCallExpression();

    /// <summary>The function as a function item of an arity.</summary>
    /// <param name="arity">The arity.</param>
    public IFunctionItem AsFunction(int arity) => new ExtensionFunction(this, arity);

    private sealed class ExtensionFunction : AbstractFunction
    {
        private readonly ExtensionFunctionDefinition _definition;
        private readonly int _arity;

        public ExtensionFunction(ExtensionFunctionDefinition definition, int arity)
        {
            _definition = definition;
            _arity = arity;
        }

        public override ISequence Call(IXPathContext context, ISequence[] args)
        {
            if (args.Length != _arity)
            {
                throw new XPathException("Wrong number of arguments in call to " + _definition.FunctionQName.DisplayName,
                                         "XPTY0004");
            }
            return _definition.MakeCallExpression().Call(context, args);
        }

        public override IFunctionItemType FunctionItemType =>
            new SpecificFunctionType(_definition.ArgumentTypes, _definition.GetResultType(_definition.ArgumentTypes));

        public override StructuredQName? FunctionName => _definition.FunctionQName;

        public override int Arity => _arity;

        public override string Description => _definition.FunctionQName.DisplayName;

        public override bool IsTrustedResultType => _definition.TrustResultType;
    }
}
