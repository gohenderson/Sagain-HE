// Ported from net/sf/saxon/expr/elab/Pingable.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Expr.Elab;

/// <summary>An object that can receive an event with no associated information.</summary>
public interface IPingable
{
    /// <summary>Notifies that an event has occurred; the recipient is expected to know what this means.</summary>
    void Ping();
}
