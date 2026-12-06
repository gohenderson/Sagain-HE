// Ported from net/sf/saxon/functions/ContextAccessorFunction.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Functions;

/// <summary>
/// A built-in function that reads the dynamic context, such as <c>position()</c> or the
/// zero-argument forms of <c>string()</c> and <c>name()</c>.
/// </summary>
/// <remarks>
/// The Java's <c>bindContext</c> (from <c>IContextAccessorFunction</c>), which binds the
/// function to a context as a function item, comes with function items; the subclasses here
/// each implement <see cref="AbstractFunction.Call"/> themselves, as they do in the Java.
/// </remarks>
public abstract class ContextAccessorFunction : SystemFunction
{
    /// <summary>Whether the function depends on the context (always).</summary>
    public static bool DependsOnContext => true;
}
