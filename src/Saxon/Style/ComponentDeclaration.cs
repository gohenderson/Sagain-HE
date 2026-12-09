// Ported from net/sf/saxon/style/ComponentDeclaration.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Style;

/// <summary>
/// A top-level declaration in a stylesheet module, with the module it appears in (which gives
/// its import precedence). (Java <c>ComponentDeclaration</c>.)
/// </summary>
public class ComponentDeclaration
{
    /// <summary>A declaration of an element in a module.</summary>
    public ComponentDeclaration(StylesheetModule module, StyleElement source)
    {
        Module = module;
        SourceElement = source;
    }

    /// <summary>The module the declaration appears in.</summary>
    public StylesheetModule Module { get; }

    /// <summary>The declaration's element.</summary>
    public StyleElement SourceElement { get; }

    /// <summary>The declaration's import precedence.</summary>
    public int Precedence => Module.Precedence;
}
