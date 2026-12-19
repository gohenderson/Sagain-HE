// New in the port: SaxonCS's Saxon.Api.ExtensionFunctionDefinition, over the engine's Sagain.Lib one.
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Value;

namespace Sagain.Api;

/// <summary>
/// An extension function with an implementation for each call, over XDM values: what it is
/// called, how many arguments it takes and their types, its result type, and a factory for
/// its calls. Register one with <see cref="Processor.RegisterExtensionFunction(ExtensionFunctionDefinition)"/>.
/// The engine's own, over its internal types, is <see cref="Sagain.Lib.ExtensionFunctionDefinition"/>.
/// </summary>
public abstract class ExtensionFunctionDefinition
{
    /// <summary>The function's name, which must be in a namespace.</summary>
    public abstract QName FunctionName { get; }

    /// <summary>The fewest arguments the function takes.</summary>
    public abstract int MinimumNumberOfArguments { get; }

    /// <summary>The most arguments the function takes.</summary>
    public abstract int MaximumNumberOfArguments { get; }

    /// <summary>
    /// The required types of the arguments. If there are fewer types than arguments, the last
    /// type applies to the rest.
    /// </summary>
    public abstract XdmSequenceType[] ArgumentTypes { get; }

    /// <summary>The function's result type, given the static types of the arguments of a call.</summary>
    /// <param name="argumentTypes">The static types of the arguments.</param>
    public abstract XdmSequenceType ResultType(XdmSequenceType[] argumentTypes);

    /// <summary>
    /// Whether the result can be trusted to match <see cref="ResultType"/>; if not (the default)
    /// it is checked.
    /// </summary>
    public virtual bool TrustResultType => false;

    /// <summary>Whether the function uses the context item, position or size; false by default.</summary>
    public virtual bool DependsOnFocus => false;

    /// <summary>Whether a call has side effects, so it mustn't be moved or left out; false by default.</summary>
    public virtual bool HasSideEffects => false;

    /// <summary>Makes the object that runs one call of the function in a query or stylesheet.</summary>
    public abstract ExtensionFunctionCall MakeFunctionCall();

    /// <summary>The engine's definition for this one.</summary>
    internal Sagain.Lib.ExtensionFunctionDefinition ToEngine(Processor processor) => new EngineDefinition(this, processor);

    private sealed class EngineDefinition(ExtensionFunctionDefinition definition, Processor processor)
        : Sagain.Lib.ExtensionFunctionDefinition
    {
        public override StructuredQName FunctionQName => definition.FunctionName.StructuredQName;

        public override int MinimumNumberOfArguments => definition.MinimumNumberOfArguments;

        public override int MaximumNumberOfArguments => definition.MaximumNumberOfArguments;

        public override SequenceType[] ArgumentTypes =>
            Array.ConvertAll(definition.ArgumentTypes, t => t.UnderlyingSequenceType);

        public override SequenceType GetResultType(SequenceType[] suppliedArgumentTypes) =>
            definition.ResultType(Array.ConvertAll(suppliedArgumentTypes,
                t => XdmSequenceType.FromUnderlyingSequenceType(processor, t))).UnderlyingSequenceType;

        public override bool TrustResultType => definition.TrustResultType;

        public override bool DependsOnFocus => definition.DependsOnFocus;

        public override bool HasSideEffects => definition.HasSideEffects;

        public override Sagain.Lib.ExtensionFunctionCall MakeCallExpression() => new EngineCall(definition.MakeFunctionCall(), processor);
    }

    private sealed class EngineCall(ExtensionFunctionCall call, Processor processor) : Sagain.Lib.ExtensionFunctionCall
    {
        public override void SupplyStaticContext(IStaticContext context, int locationId, Expression[] arguments) =>
            call.SupplyStaticContext(new StaticContext(context, processor));

        public override ISequence Call(IXPathContext context, ISequence[] arguments)
        {
            var args = Array.ConvertAll(arguments, a => XdmValue.Wrap(a.Materialize()));
            try
            {
                return call.Call(args, new DynamicContext(context, processor)).UnderlyingValue;
            }
            catch (SaxonApiException e)
            {
                throw e.InnerException as XPathException ?? new XPathException(e);
            }
        }
    }
}
