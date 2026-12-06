// Ported from net/sf/saxon/expr/ContextOriginator.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Expr;

/// <summary>
/// Something that creates a new dynamic context, such as a closure or the controller; the
/// context remembers it as its origin, for diagnostics. A marker interface.
/// </summary>
#pragma warning disable CA1040 // A marker interface, as in the Java.
public interface IContextOriginator
{
}
#pragma warning restore CA1040
