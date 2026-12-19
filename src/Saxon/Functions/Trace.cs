// Ported from net/sf/saxon/functions/Trace.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Expr;
using Sagain.Expr.Parser;
using Sagain.Lib;
using Sagain.Ma.Arrays;
using Sagain.Ma.Map;
using Sagain.Om;
using Sagain.Str;
using Sagain.Trans;
using Sagain.Tree.Util;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Functions;

/// <summary>The function <c>fn:trace()</c>: writes each item it passes on to the controller's trace destination.</summary>
/// <remarks>
/// When the controller is tracing, the value is given to the trace listener instead
/// (<see cref="NotifyListener"/>). Not ported: the streamer name. An external object is shown
/// with its .NET type's full name, where the Java shows its Java class name.
/// </remarks>
internal class Trace : SystemFunction, Sagain.Trace.ITraceable
{
    /// <summary>Where the call is, for trace listeners.</summary>
    public ILocation Location { get; private set; } = Loc.None;

    /// <summary>Null: the trace gives the label as a property.</summary>
    public StructuredQName? ObjectName => null;

    /// <summary>Has no fixed properties: <see cref="NotifyListener"/> gives the label and value.</summary>
    /// <param name="consumer">Takes each property.</param>
    public void GatherProperties(Action<string, object?> consumer)
    {
    }

    /// <summary>Tells the trace listener of a call: its label and value.</summary>
    /// <param name="label">The label.</param>
    /// <param name="val">The value.</param>
    /// <param name="context">The dynamic context.</param>
    public void NotifyListener(string label, ISequence val, IXPathContext context)
    {
        var info = new Dictionary<string, object?> { ["label"] = label, ["value"] = val };
        var listener = (context ?? throw new ArgumentNullException(nameof(context))).Controller!.TraceListener!;
        listener.Enter(this, info, context);
        listener.Leave(this);
    }

    /// <inheritdoc/>
    public override int GetSpecialProperties(Expression[] arguments) =>
        (arguments ?? throw new ArgumentNullException(nameof(arguments)))[0].SpecialProperties;

    /// <inheritdoc/>
    public override int GetCardinality(Expression[] args) =>
        (args ?? throw new ArgumentNullException(nameof(args)))[0].Cardinality;

    /// <inheritdoc/>
    public override Expression MakeFunctionCall(params Expression[] arguments)
    {
        // Saxon bug 2597
        var e = base.MakeFunctionCall(arguments);
        Location = e.Location;
        return e;
    }

    /// <summary>Writes an item, with a label, to a logger.</summary>
    /// <param name="val">The item, or null to write only the label.</param>
    /// <param name="label">The label.</param>
    /// <param name="output">The logger.</param>
    public static void TraceItem(IItem? val, string label, Logger output)
    {
        if (output is null)
        {
            throw new ArgumentNullException(nameof(output));
        }
        switch (val)
        {
            case null:
                output.LogInfo(label);
                break;
            case INodeInfo node:
                output.LogInfo(label + ": " + SaxonType.DisplayTypeName(val) + ": " + Navigator.GetPath(node));
                break;
            case AtomicValue:
                output.LogInfo(label + ": " + SaxonType.DisplayTypeName(val) + ": " + val.UnicodeStringValue);
                break;
            case ArrayItem or MapItem:
                output.LogInfo(label + ": " + val.ToShortString());
                break;
            case IFunctionItem f:
                var name = f.FunctionName;
                output.LogInfo(label + ": function " + (name is null ? "(anon)" : name.DisplayName) + "#" + f.Arity);
                break;
            case IAnyExternalObject external:
                var obj = external.WrappedObject;
                output.LogInfo(label + ": " + obj.GetType().FullName + " = " + Err.Truncate30(StringView.Tidy(obj.ToString() ?? "")));
                break;
            default:
                output.LogInfo(label + ": " + val.ToShortString());
                break;
        }
    }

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
        var label = "*";
        if (arguments.Length > 1)
        {
            var labelArg = arguments[1].Head();
            if (labelArg is not null)
            {
                label = labelArg.StringValue;
            }
        }
        var controller = context.Controller;
        if (controller is { IsTracing: true })
        {
            var value = arguments[0].Materialize();
            NotifyListener(label, value, context);
            return value;
        }
        var output = controller?.TraceFunctionDestination;
        if (output is null)
        {
            return arguments[0];
        }
        return SequenceTool.ToLazySequence(new TracingIterator(arguments[0].Iterate(), label, output));
    }

    // Writes each item as it passes, or "empty sequence" for none.
    private sealed class TracingIterator(ISequenceIterator baseIterator, string label, Logger output) : ISequenceIterator
    {
        private bool _empty = true;
        private int _position;

        public IItem? Next()
        {
            var n = baseIterator.Next();
            _position++;
            if (n is null)
            {
                if (_empty)
                {
                    TraceItem(null, label + ": empty sequence", output);
                }
            }
            else
            {
                TraceItem(n, label + " [" + _position + ']', output);
                _empty = false;
            }
            return n;
        }

        public void Dispose() => baseIterator.Dispose();
    }
}
