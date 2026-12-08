// Ported from net/sf/saxon/expr/instruct/ITemplateCall.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Expr.Instruct;

/// <summary>An instruction that calls templates and passes them parameters
/// (<c>xsl:apply-templates</c>, <c>xsl:call-template</c> and the rest).</summary>
public interface ITemplateCall : IContextOriginator
{
    /// <summary>The parameters passed, or null.</summary>
    IReadOnlyList<WithParam>? ActualParams { get; }

    /// <summary>The tunnel parameters passed, or null.</summary>
    IReadOnlyList<WithParam>? TunnelParams { get; }
}
