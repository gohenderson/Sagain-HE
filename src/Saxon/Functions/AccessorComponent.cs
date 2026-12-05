// Ported from net/sf/saxon/functions/AccessorFn.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Functions;

/// <summary>
/// A component of a date, time, duration or QName, as the accessor functions such as
/// <c>fn:year-from-dateTime</c> extract it. (Java <c>AccessorFn.Component</c>, a nested enum.)
/// </summary>
/// <remarks>Not yet ported: the <c>AccessorFn</c> functions themselves, which need <c>expr</c>.</remarks>
public enum AccessorComponent
{
    /// <summary>The year.</summary>
    Year,

    /// <summary>The month.</summary>
    Month,

    /// <summary>The day.</summary>
    Day,

    /// <summary>The hours.</summary>
    Hours,

    /// <summary>The minutes.</summary>
    Minutes,

    /// <summary>The seconds, with any fraction.</summary>
    Seconds,

    /// <summary>The timezone, as a dayTimeDuration.</summary>
    Timezone,

    /// <summary>The local part of a QName.</summary>
    LocalName,

    /// <summary>The namespace URI of a QName.</summary>
    Namespace,

    /// <summary>The prefix of a QName.</summary>
    Prefix,

    /// <summary>The seconds, truncated to a whole number.</summary>
    WholeSeconds,
}
