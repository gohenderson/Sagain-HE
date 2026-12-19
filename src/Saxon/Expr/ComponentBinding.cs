// Ported from net/sf/saxon/expr/ComponentBinding.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Trans;

namespace Sagain.Expr;

/// <summary>
/// A binding from a reference to a component (such as a call of a named template) to the
/// component it refers to, held in the referring component's table of bindings.
/// </summary>
internal class ComponentBinding
{
    /// <summary>Creates a binding.</summary>
    /// <param name="name">The name of the component referred to.</param>
    /// <param name="target">The component it's bound to.</param>
    public ComponentBinding(SymbolicName name, Component target)
    {
        SymbolicName = name;
        Target = target;
    }

    /// <summary>The name of the component referred to.</summary>
    public SymbolicName SymbolicName { get; }

    /// <summary>The component it's bound to.</summary>
    public Component Target { get; }
}
