// Ported from net/sf/saxon/expr/UserFunctionResolvable.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr.Instruct;

namespace Sagain.Expr;

/// <summary>
/// A call or reference to a user function that may be parsed before the function is declared,
/// and is bound to it later.
/// </summary>
internal interface IUserFunctionResolvable
{
    /// <summary>Binds the call or reference to its function.</summary>
    /// <param name="target">The function.</param>
    void SetFunction(UserFunction target);
}
