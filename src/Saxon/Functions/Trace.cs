// Ported from net/sf/saxon/functions/Trace.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Api;
using Saxon.Expr;
using Saxon.Expr.Parser;
using Saxon.Lib;
using Saxon.Ma.Arrays;
using Saxon.Ma.Map;
using Saxon.Om;
using Saxon.Str;
using Saxon.Trans;
using Saxon.Tree.Util;
using Saxon.Type;
using Saxon.Value;

namespace Saxon.Functions;

/// <summary>The function <c>fn:trace()</c>: writes each item it passes on to the controller's trace destination.</summary>
/// <remarks>
/// Not ported yet: trace listeners (<c>Controller.isTracing</c>, <c>notifyListener</c> and
/// <c>Traceable</c>), which come with XSLT and XQuery tracing, and the streamer name. Without a
/// listener the Java writes through the controller's trace function destination, as here.
/// An external object is shown with its .NET type's full name, where the Java shows its Java
/// class name.
/// </remarks>
public class Trace : SystemFunction
{
    /// <summary>Where the call is, for trace listeners.</summary>
    public ILocation Location { get; private set; } = Loc.None;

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
        var output = context.Controller?.TraceFunctionDestination;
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
