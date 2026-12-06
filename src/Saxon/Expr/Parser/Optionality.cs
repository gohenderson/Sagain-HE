// Ported from net/sf/saxon/expr/parser/Optionality.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Expr.Parser;

/// <summary>Whether something (such as the context item) must be present, must be absent, or may be either.</summary>
public enum Optionality
{
    /// <summary>It must be present.</summary>
    Required,

    /// <summary>It must be absent.</summary>
    Prohibited,

    /// <summary>It may be present or absent.</summary>
    Optional,
}
