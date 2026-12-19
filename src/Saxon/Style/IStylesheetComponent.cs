// Ported from net/sf/saxon/style/StylesheetComponent.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Instruct;
using Sagain.Trans;

namespace Sagain.Style;

/// <summary>
/// A stylesheet element that declares a component: a template, function, global variable,
/// attribute set and so on. (Java <c>StylesheetComponent</c>.)
/// </summary>
internal interface IStylesheetComponent
{
    /// <summary>The slot manager for the component's local variables.</summary>
    SlotManager? SlotManager { get; }

    /// <summary>Optimizes the component once it has been compiled.</summary>
    /// <exception cref="XPathException">A static error.</exception>
    void Optimize(ComponentDeclaration declaration);

    /// <summary>The compiled component.</summary>
    Actor? Actor { get; }

    /// <summary>The component's symbolic name, or null if it has none.</summary>
    SymbolicName? SymbolicName { get; }

    /// <summary>Checks that the component is compatible with one it overrides.</summary>
    /// <exception cref="XPathException">It isn't.</exception>
    void CheckCompatibility(Component component);
}
