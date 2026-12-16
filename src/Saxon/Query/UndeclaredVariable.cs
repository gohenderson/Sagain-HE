// Ported from net/sf/saxon/query/UndeclaredVariable.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Instruct;

namespace Sagain.Query;

/// <summary>
/// A place-holder for a global variable referenced before it is declared (in a module that
/// imports the one that declares it): the references move to the real variable once it's
/// found.
/// </summary>
internal class UndeclaredVariable : GlobalVariable
{
    /// <summary>Moves the references to the variable now declared.</summary>
    /// <param name="variable">The declared variable.</param>
    public void TransferReferences(GlobalVariable variable)
    {
        if (variable is null)
        {
            throw new ArgumentNullException(nameof(variable));
        }
        foreach (var reference in References)
        {
            variable.RegisterReference(reference);
        }
        References.Clear();
    }

    /// <inheritdoc/>
    /// <exception cref="NotSupportedException">Always: a place-holder can't be compiled.</exception>
    public override void Compile(Executable exec, int slot) =>
        throw new NotSupportedException("Attempt to compile a place-holder for an undeclared variable");
}
