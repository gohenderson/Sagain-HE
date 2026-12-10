// Ported from net/sf/saxon/trace/TraceLevel.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Trace;

/// <summary>The levels of detail of a trace.</summary>
public static class TraceLevel
{
    /// <summary>No tracing.</summary>
    public const int None = 0;

    /// <summary>Components only.</summary>
    public const int Low = 1;

    /// <summary>Components and instructions.</summary>
    public const int Normal = 2;

    /// <summary>Everything, including XPath expressions.</summary>
    public const int High = 3;
}
