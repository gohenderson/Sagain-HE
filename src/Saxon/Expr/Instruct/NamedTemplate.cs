// Ported from net/sf/saxon/expr/instruct/NamedTemplate.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;
using Sagain.Expr.Parser;
using Sagain.Om;
using Sagain.Trace;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Expr.Instruct;

/// <summary>
/// The compiled form of an <c>xsl:template</c> with a <c>name</c> attribute, called by
/// <c>xsl:call-template</c>.
/// </summary>
/// <remarks>Not ported: tracing.</remarks>
internal class NamedTemplate : Actor, Trace.ITraceableComponent
{
    private SequenceType? _requiredType;

    /// <summary>Creates a named template.</summary>
    /// <param name="templateName">The template's name.</param>
    public NamedTemplate(StructuredQName templateName)
    {
        TemplateName = templateName;
    }

    /// <summary>The template's name.</summary>
    public StructuredQName TemplateName { get; set; }

    /// <summary>Sets the requirements on the context item (<c>xsl:context-item</c>).</summary>
    /// <param name="type">The required type.</param>
    /// <param name="optionality">Whether the context item is required, optional or prohibited.</param>
    public void SetContextItemRequirements(IItemType type, Optionality optionality)
    {
        RequiredContextItemType = type;
        ContextItemOptionality = optionality;
    }

    /// <inheritdoc/>
    public override SymbolicName SymbolicName => new(StandardNames.XslTemplate, TemplateName);

    /// <summary>"xsl:template", for traces.</summary>
    public override string TracingTag => "xsl:template";

    /// <summary>Gives a trace listener the template's name.</summary>
    /// <param name="consumer">Takes each property.</param>
    public void GatherProperties(Action<string, object?> consumer) =>
        (consumer ?? throw new ArgumentNullException(nameof(consumer)))("name", TemplateName);

    /// <summary>The template's name.</summary>
    public StructuredQName? ObjectName => TemplateName;

    /// <summary>The declared type of the result (<c>as</c>), or <see cref="SequenceType.AnySequence"/>.</summary>
    public SequenceType RequiredType
    {
        get => _requiredType ?? SequenceType.AnySequence;
        set => _requiredType = value;
    }

    /// <summary>The required type of the context item.</summary>
    public IItemType RequiredContextItemType { get; private set; } = AnyItemType.Instance;

    /// <summary>Whether the context item is required, optional or prohibited.</summary>
    public Optionality ContextItemOptionality { get; private set; } = Optionality.Optional;

    /// <summary>The template's parameters.</summary>
    public IList<LocalParamInfo> LocalParamDetails { get; set; } = new List<LocalParamInfo>(4);

    /// <summary>The details of a parameter, or null if there's no parameter of that name.</summary>
    /// <param name="id">The parameter's name.</param>
    /// <returns>The details, or null.</returns>
    public LocalParamInfo? GetLocalParamInfo(StructuredQName id)
    {
        foreach (var lp in LocalParamDetails)
        {
            if (lp.Name.Equals(id))
            {
                return lp;
            }
        }
        return null;
    }

    /// <summary>
    /// Evaluates the template's body, writing its result to an outputter, and may return a tail
    /// call (a template call in a tail position of the body) that the caller must make.
    /// </summary>
    /// <param name="output">The destination.</param>
    /// <param name="context">The dynamic context, with the template's stack frame and parameters.</param>
    /// <returns>Null if the template has finished, or the tail call that is still to be made.</returns>
    /// <exception cref="XPathException">XTTE3090 or XTTE0590, if the context item isn't as
    /// the template requires.</exception>
    public ITailCall? Expand(IOutputter output, IXPathContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        var contextItem = context.ContextItem;
        if (contextItem is null)
        {
            if (ContextItemOptionality == Optionality.Required)
            {
                throw new XPathException("The template requires a context item, but none has been supplied", "XTTE3090")
                    .WithLocation(Location).AsTypeError();
            }
        }
        else
        {
            var th = context.Configuration.TypeHierarchy;
            if (RequiredContextItemType != AnyItemType.Instance && !RequiredContextItemType.Matches(contextItem))
            {
                var role = new RoleDiagnostic(RoleDiagnostic.Misc, "context item for the named template", 0);
                var message = role.ComposeErrorMessage(RequiredContextItemType, contextItem, th);
                throw new XPathException(message, "XTTE0590").WithLocation(Location).AsTypeError();
            }
            if (ContextItemOptionality == Optionality.Prohibited)
            {
                var c2 = context.NewMinorContext();
                c2.CurrentIterator = null;
                context = c2;
            }
        }
        return Process(output, context);
    }

    /// <summary>The details of a template's parameter.</summary>
    public class LocalParamInfo
    {
        /// <summary>The parameter's name.</summary>
        public StructuredQName Name { get; set; } = null!;

        /// <summary>Its declared type.</summary>
        public SequenceType RequiredType { get; set; } = SequenceType.AnySequence;

        /// <summary>Whether it's required.</summary>
        public bool IsRequired { get; set; }

        /// <summary>Whether it's a tunnel parameter.</summary>
        public bool IsTunnel { get; set; }
    }

    /// <inheritdoc/>
    public override void Export(ExpressionPresenter output)
    {
        output.StartElement("template");
        output.EmitAttribute("name", TemplateName!);
        ExplainProperties(output);
        output.EmitAttribute("slots", StackFrameMap!.NumberOfVariables);
        if (Body is not null)
        {
            output.SetChildRole("body");
            Body.Export(output);
        }
        output.EndElement();
    }

    /// <summary>Writes the template's properties as attributes of the current element.</summary>
    /// <param name="presenter">The presenter.</param>
    public void ExplainProperties(ExpressionPresenter presenter)
    {
        if (!ReferenceEquals(RequiredContextItemType, AnyItemType.Instance))
        {
            presenter.EmitAttribute("cxt", SequenceType.MakeSequenceType(RequiredContextItemType, StaticProperty.ExactlyOne).ToAlphaCode());
        }
        // 'o': the context item may be absent; 's': it may be present
        var flags = ContextItemOptionality switch
        {
            Parser.Optionality.Optional => "os",
            Parser.Optionality.Required => "s",
            Parser.Optionality.Prohibited => "o",
            _ => "",
        };
        presenter.EmitAttribute("flags", flags);
        if (!ReferenceEquals(RequiredType, SequenceType.AnySequence))
        {
            presenter.EmitAttribute("as", RequiredType.ToAlphaCode());
        }
        presenter.EmitAttribute("line", LineNumber);
        presenter.EmitAttribute("module", SystemId);
    }
}
