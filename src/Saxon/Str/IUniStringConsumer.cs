// Ported from net/sf/saxon/str/UniStringConsumer.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Sagain.Str;

/// <summary>
/// Something that takes a string as a sequence of <see cref="UnicodeString"/> fragments: a
/// buffer such as <see cref="UnicodeBuilder"/>, or an outputter's string receiver
/// (<see cref="Event.IOutputter.GetStringReceiver"/>), which can pass each fragment on without
/// building the whole string.
/// </summary>
/// <remarks>
/// The Java's <c>open</c> and <c>close</c> are default methods that do nothing. .NET Framework
/// has no default interface methods, so <see cref="AbstractUniStringConsumer"/> has them, as in
/// Saxonica's own C#.
/// </remarks>
internal interface IUniStringConsumer
{
    /// <summary>Starts the string; called before the first <see cref="Accept"/>.</summary>
    void Open();

    /// <summary>Takes the next fragment of the string.</summary>
    /// <param name="chars">The fragment.</param>
    /// <returns>This consumer, so that calls can be chained.</returns>
    IUniStringConsumer Accept(UnicodeString chars);

    /// <summary>Ends the string; called after the last <see cref="Accept"/>.</summary>
    void Close();
}
