// Ported from net/sf/saxon/trace/TimingCodeInjector.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


using Sagain.Expr.Instruct;

namespace Sagain.Trace;

/// <summary>The code injector for profiling: wraps only component bodies, so that their times are measured.</summary>
internal class TimingCodeInjector : TraceCodeInjector
{
    /// <inheritdoc/>
    public override void Process(ITraceableComponent component)
    {
        if (component is null)
        {
            throw new ArgumentNullException(nameof(component));
        }
        if (component.Body is not ComponentTracer)
        {
            var trace = new ComponentTracer(component);
            component.Body = trace;
        }
    }
}
