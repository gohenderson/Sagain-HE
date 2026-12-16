// Ported from net/sf/saxon/trace/TraceableComponent.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;

namespace Sagain.Trace;

/// <summary>A component whose body can be wrapped for tracing: a template, function, global
/// variable, accumulator rule or query.</summary>
internal interface ITraceableComponent : ITraceable
{
    /// <summary>The component's body.</summary>
    Expression? Body { get; set; }

    /// <summary>The name of the kind of component, for traces.</summary>
    string TracingTag { get; }
}
