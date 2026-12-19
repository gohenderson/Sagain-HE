// Ported from net/sf/saxon/expr/ComponentInvocation.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Trans;

namespace Sagain.Expr;

/// <summary>
/// An expression that refers to a component (a named template, a mode, a function, a global
/// variable and so on), either directly (a fixed target) or through a binding slot in the
/// containing component's table of bindings.
/// </summary>
internal interface IComponentInvocation
{
    /// <summary>The component referred to, if it's fixed when compiling, or null.</summary>
    Component? FixedTarget { get; }

    /// <summary>The binding slot used to find the component at run time, or -1 if there is none.</summary>
    int BindingSlot { get; set; }

    /// <summary>The name of the component referred to.</summary>
    SymbolicName SymbolicName { get; }
}
