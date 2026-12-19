// Ported from net/sf/saxon/om/CopyOptions.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Event;

namespace Sagain.Om;

/// <summary>
/// Flags that say what to keep when a node is copied, combined with <c>|</c>. (Java
/// <c>CopyOptions</c>, a class of constants.)
/// </summary>
internal static class CopyOptions
{
    /// <summary>Copy every namespace in scope, not only those the names use.</summary>
    public const int AllNamespaces = 2;

    /// <summary>Keep the type annotations.</summary>
    public const int TypeAnnotations = 4;

    /// <summary>The copy is for XQuery Update, so it must be a mutable tree.</summary>
    public const int ForUpdate = 8;

    /// <summary>Whether a set of options includes an option.</summary>
    /// <param name="options">The options, combined with <c>|</c>.</param>
    /// <param name="option">The option (or options) to look for.</param>
    public static bool Includes(int options, int option) => (options & option) == option;

    /// <summary>
    /// The <see cref="ReceiverOption"/> flags for the start of the document a copy makes:
    /// <see cref="ReceiverOption.MutableTree"/> for <see cref="ForUpdate"/>, otherwise none.
    /// </summary>
    /// <param name="copyOptions">The copy options.</param>
    public static int GetStartDocumentProperties(int copyOptions) =>
        Includes(copyOptions, ForUpdate) ? ReceiverOption.MutableTree : ReceiverOption.None;
}
