// Ported from net/sf/saxon/expr/instruct/GlobalContextRequirement.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Parser;
using Sagain.Trace;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr.Instruct;

/// <summary>
/// What a query or stylesheet requires of its global context item: its type, whether it may or
/// must be absent, and (in XQuery) whether it's external and its default value.
/// </summary>
internal class GlobalContextRequirement
{
    private readonly List<SequenceType> _requiredTypes = [];

    /// <summary>The required item type: that of the main module's declaration, or <c>item()</c>.</summary>
    public IItemType RequiredItemType => _requiredTypes.Count == 0 ? AnyItemType.Instance : _requiredTypes[0].PrimaryType;

    /// <summary>The required sequence type: that of the main module's declaration, or <c>item()</c>.</summary>
    public SequenceType RequiredSequenceType => _requiredTypes.Count == 0 ? SequenceType.SingleItem : _requiredTypes[0];

    /// <summary>The required types of every module's declaration, the main module's first.</summary>
    public IReadOnlyList<SequenceType> RequiredTypes => _requiredTypes;

    /// <summary>Adds a module's required type.</summary>
    /// <param name="requiredType">The type.</param>
    /// <param name="isMainModule">Whether it's the main module's (which goes first).</param>
    public void AddRequiredSequenceType(SequenceType requiredType, bool isMainModule)
    {
        if (isMainModule)
        {
            _requiredTypes.Insert(0, requiredType);
        }
        else
        {
            _requiredTypes.Add(requiredType);
        }
    }

    /// <summary>The default value (XQuery only), or null.</summary>
    public Expression? DefaultValue { get; set; }

    /// <summary>Whether the context item may, must or must not be supplied.</summary>
    public Optionality ContextValueOptionality { get; set; } = Optionality.Optional;

    /// <summary>Whether the context item is declared external (XQuery only).</summary>
    public bool IsExternal { get; set; }

    /// <summary>The static information about the context item that this requirement gives.</summary>
    /// <param name="config">The configuration.</param>
    public ContextItemStaticInfo MakeGlobalContextInfo(Configuration config)
    {
        var type = ContextValueOptionality == Optionality.Prohibited ? ErrorType.Instance : RequiredItemType;
        return (config ?? throw new ArgumentNullException(nameof(config))).MakeContextItemStaticInfo(type, ContextValueOptionality);
    }

    /// <summary>Writes the requirement to an expression presenter.</summary>
    /// <param name="output">The presenter.</param>
    public void Export(ExpressionPresenter output)
    {
        output.StartElement("glob");
        var use = ContextValueOptionality switch
        {
            Parser.Optionality.Prohibited => "pro",
            Parser.Optionality.Required => "req",
            _ => "opt",
        };
        output.EmitAttribute("use", use);
        if (!RequiredItemType.Equals(AnyItemType.Instance))
        {
            output.EmitAttribute("type", RequiredItemType.ToExportString());
        }
        output.EndElement();
    }
}
