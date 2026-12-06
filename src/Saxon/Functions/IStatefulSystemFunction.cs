// Ported from net/sf/saxon/functions/StatefulSystemFunction.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Functions;

/// <summary>A built-in function that keeps state, so each copy of a call needs its own copy of the function.</summary>
public interface IStatefulSystemFunction
{
    /// <summary>A copy of the function.</summary>
    SystemFunction Copy();
}
