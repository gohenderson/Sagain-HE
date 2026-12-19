// Ported from net/sf/saxon/expr/BindingReference.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;
using Sagain.Value;

namespace Sagain.Expr;

/// <summary>A reference to a binding (a variable reference), which is fixed up once the binding is known.</summary>
internal interface IBindingReference
{
    /// <summary>Tells the reference what is known about the variable's value.</summary>
    /// <param name="type">The static type, or null for any.</param>
    /// <param name="constantValue">The value, if it's a constant, or null.</param>
    /// <param name="properties">The value's static properties.</param>
    void SetStaticType(SequenceType? type, IGroundedValue? constantValue, int properties);

    /// <summary>Fixes the reference up to its binding.</summary>
    /// <param name="binding">The binding.</param>
    void Fixup(IBinding binding);
}
