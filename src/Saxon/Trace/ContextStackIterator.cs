// Ported from net/sf/saxon/trace/ContextStackIterator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using System.Collections;
using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Trans.Rules;

namespace Sagain.Trace;

/// <summary>
/// Walks the context stack from a dynamic context to the application that called Saxon,
/// giving a <see cref="ContextStackFrame"/> for each significant frame: function calls,
/// template calls, <c>xsl:apply-templates</c>, built-in template rules and global variables.
/// </summary>
/// <remarks>
/// As in the Java, the error reporter's stack trace doesn't use this
/// (<see cref="Lib.StandardDiagnostics.LogStackTrace"/> walks the stack itself); it's a way for an
/// application to read the stack. A Java <c>Iterator</c>; here an <see cref="IEnumerator{T}"/>.
/// </remarks>
internal sealed class ContextStackIterator : IEnumerator<ContextStackFrame>
{
    private XPathContextMajor? _nextFrame;
    private ContextStackFrame? _current;

    /// <summary>An iterator over the frames of the stack, starting with the one holding a context.</summary>
    public ContextStackIterator(IXPathContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        _nextFrame = context as XPathContextMajor ?? GetMajorCaller(context);
    }

    /// <inheritdoc/>
    public ContextStackFrame Current => _current ?? throw new InvalidOperationException();

    object IEnumerator.Current => Current;

    /// <inheritdoc/>
    public bool MoveNext()
    {
        if (_nextFrame is null)
        {
            return false;
        }
        _current = Next();
        return true;
    }

    // The Java's next(): the frame for _nextFrame, or for the first significant frame below it.
    private ContextStackFrame? Next()
    {
        var context = _nextFrame;
        if (context is null)
        {
            return null;
        }
        var origin = context.Origin;
        ContextStackFrame frame;
        switch (origin)
        {
            case Controller:
                frame = new ContextStackFrame.CallingApplication();
                break;
            case IBuiltInRuleSet:
                frame = new ContextStackFrame.BuiltInTemplateRule(context);
                break;
            case UserFunction uf:
                frame = new ContextStackFrame.FunctionCall
                {
                    Location = uf.Location,
                    FunctionName = uf.FunctionName,
                    ContextItem = context.ContextItem,
                    Context = context,
                };
                break;
            case UserFunctionCall ufc:
                // No longer used? Bug 3671 (Saxonica's comment)
                frame = new ContextStackFrame.FunctionCall
                {
                    Location = ufc.Location,
                    FunctionName = ufc.FunctionName,
                    ContextItem = context.ContextItem,
                    Context = context,
                };
                break;
            case ApplyTemplates at:
                frame = new ContextStackFrame.ApplyTemplates
                {
                    Location = at.Location,
                    ContextItem = context.ContextItem,
                    Context = context,
                };
                break;
            case CallTemplate ct:
                frame = new ContextStackFrame.CallTemplate
                {
                    Location = ct.Location,
                    TemplateName = ct.CalledTemplateName,
                    ContextItem = context.ContextItem,
                    Context = context,
                };
                break;
            case GlobalVariable gv:
                frame = new ContextStackFrame.VariableEvaluation
                {
                    Location = gv.Location,
                    ContextItem = context.ContextItem,
                    VariableName = gv.VariableQName,
                    Component = gv,
                    Context = context,
                };
                break;
            default:
                // Other context changes aren't significant enough to report.
                _nextFrame = GetMajorCaller(context);
                return Next() ?? new ContextStackFrame.CallingApplication();
        }
        _nextFrame = GetMajorCaller(context);
        return frame;
    }

    private static XPathContextMajor? GetMajorCaller(IXPathContext context) => context.Caller?.MajorContext;

    /// <inheritdoc/>
    public void Reset() => throw new NotSupportedException();

    /// <inheritdoc/>
    public void Dispose()
    {
    }
}
