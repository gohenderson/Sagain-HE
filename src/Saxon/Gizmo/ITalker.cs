// Ported from net/sf/saxon/gizmo/Talker.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Sagain.Gizmo;

/// <summary>A simple line-based question and answer dialog with the user, for Gizmo.</summary>
/// <remarks>
/// The Java's <c>setAutoCompletion</c> is a default method that does nothing. .NET Framework has
/// no default interface methods, so each talker has it.
/// </remarks>
internal interface ITalker
{
    /// <summary>Shows a message, if there is one, and reads the user's answer.</summary>
    /// <param name="message">The message, or null or "" for none.</param>
    /// <returns>The answer, trimmed; "" at the end of the input.</returns>
    string Exchange(string? message);

    /// <summary>Sets the words that tab completion offers.</summary>
    /// <param name="candidates">The words, sorted.</param>
    void SetAutoCompletion(IList<string> candidates);
}
