// Ported from net/sf/saxon/trace/Traceable.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Om;

namespace Sagain.Trace;

/// <summary>
/// Something a trace listener is told about: an expression, a component (template, function,
/// global variable, query), a FLWOR clause or a call on <c>fn:trace</c>.
/// </summary>
/// <remarks>
/// .NET Framework has no default interface methods, so <see cref="GatherProperties"/> is
/// written out in each class (the Java's default does nothing).
/// </remarks>
internal interface ITraceable
{
    /// <summary>Where it is.</summary>
    ILocation Location { get; }

    /// <summary>The name of the construct (a variable or function name, say), or null.</summary>
    StructuredQName? ObjectName { get; }

    /// <summary>Passes each property of interest to a trace listener to <paramref name="consumer"/>.</summary>
    /// <param name="consumer">Takes each property's name and value.</param>
    void GatherProperties(Action<string, object?> consumer);
}
