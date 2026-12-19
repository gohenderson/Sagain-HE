// Ported from net/sf/saxon/expr/parser/Loc.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;

namespace Sagain.Expr.Parser;

/// <summary>
/// An immutable location: of an expression, of an error in a source file, and so on.
/// </summary>
/// <remarks>The Java's constructor from a JAXP <c>SourceLocator</c> takes an <see cref="ILocation"/> here.</remarks>
internal class Loc : ILocation
{
    /// <summary>The unknown location: no system identifier, line or column. (Java <c>NONE</c>.)</summary>
    public static Loc None { get; } = new(null, -1, -1);

    /// <summary>A copy of another location's system identifier, line and column.</summary>
    public Loc(ILocation loc)
    {
        if (loc is null)
        {
            throw new ArgumentNullException(nameof(loc));
        }
        SystemId = loc.SystemId;
        LineNumber = loc.LineNumber;
        ColumnNumber = loc.ColumnNumber;
    }

    /// <summary>A location in a module, at a line and column (from 1; -1 if not known).</summary>
    public Loc(string? systemId, int lineNumber, int columnNumber)
    {
        SystemId = systemId;
        LineNumber = lineNumber;
        ColumnNumber = columnNumber;
    }

    /// <summary>The system identifier (the module URI), or null.</summary>
    public string? SystemId { get; }

    /// <summary>Always null.</summary>
    public string? PublicId => null;

    /// <inheritdoc/>
    public int LineNumber { get; }

    /// <inheritdoc/>
    public int ColumnNumber { get; }

    /// <summary>This location, which is immutable already.</summary>
    public ILocation SaveLocation() => this;

    /// <summary>
    /// Whether a location is unknown: null, or with no system identifier (or an empty one) and
    /// no line number.
    /// </summary>
    public static bool IsUnknown(ILocation? location) =>
        location is null || (string.IsNullOrEmpty(location.SystemId) && location.LineNumber == -1);
}
