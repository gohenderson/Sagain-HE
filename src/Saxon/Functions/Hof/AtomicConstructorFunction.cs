// Ported from net/sf/saxon/functions/hof/AtomicConstructorFunction.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Functions.Hof;

/// <summary>A constructor function for an atomic type, such as <c>xs:date#1</c>, as a function item.</summary>
internal class AtomicConstructorFunction : AbstractFunction
{
    private readonly IAtomicType _targetType;
    private readonly INamespaceResolver? _nsResolver;

    /// <summary>Creates the function.</summary>
    /// <param name="targetType">The type.</param>
    /// <param name="resolver">The namespace resolver, for a namespace-sensitive type; or null.</param>
    public AtomicConstructorFunction(IAtomicType targetType, INamespaceResolver? resolver)
    {
        _targetType = targetType ?? throw new ArgumentNullException(nameof(targetType));
        _nsResolver = resolver;
    }

    /// <inheritdoc/>
    public override IFunctionItemType FunctionItemType =>
        new SpecificFunctionType(SequenceType.OptionalAtomic, SequenceType.MakeOptional(_targetType));

    /// <inheritdoc/>
    public override StructuredQName FunctionName => _targetType.TypeName;

    /// <inheritdoc/>
    public override string Description => FunctionName.DisplayName;

    /// <inheritdoc/>
    public override int Arity => 1;

    /// <inheritdoc/>
    public override ISequence Call(IXPathContext context, ISequence[] arguments)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        if (arguments is null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }
        if (arguments[0].Head() is not AtomicValue val)
        {
            return EmptySequence.Instance;
        }
        var config = context.Configuration;
        var converter = config.ConversionRules.GetConverter(val.ItemType, _targetType)
            ?? throw new XPathException("Cannot convert " + val.ItemType + " to " + _targetType, "XPTY0004") { IsTypeError = true };
        if (_nsResolver is not null)
        {
            converter = converter.SetNamespaceResolver(_nsResolver);
        }
        return converter.Convert(val).AsAtomic();
    }

    /// <inheritdoc/>
    public override bool IsTrustedResultType => true;

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("acFnRef");
        output.EmitAttribute("name", _targetType.TypeName);
        output.EndElement();
    }
}
