// Ported from net/sf/saxon/s9api/Location.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Api;

/// <summary>
/// A location, typically of an expression in a query or stylesheet, or of a node in a source
/// document. (Java <c>Location</c>, which also extends JAXP's <c>SourceLocator</c> and SAX's
/// <c>Locator</c>; .NET has neither, so their members are declared here.)
/// </summary>
public interface ILocation
{
    /// <summary>
    /// The system identifier of the containing resource (an external entity, for XML), or null
    /// if it isn't known. It isn't the base URI: <c>xml:base</c> doesn't change it.
    /// </summary>
    string? SystemId { get; }

    /// <summary>The public identifier of the containing resource, if known: usually null.</summary>
    string? PublicId { get; }

    /// <summary>The line number within the resource, from 1, or -1 if it isn't known.</summary>
    int LineNumber { get; }

    /// <summary>The column number within the line, from 1, or -1 if it isn't known.</summary>
    int ColumnNumber { get; }

    /// <summary>
    /// An immutable copy of this location, safe to keep (locations may be mutable); this one if
    /// it's already immutable.
    /// </summary>
    ILocation SaveLocation();
}
