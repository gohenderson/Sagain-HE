// Ported from net/sf/saxon/event/SequenceCopier.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Om;

namespace Sagain.Event;

/// <summary>Copies a sequence, supplied as an iterator, to a receiver.</summary>
internal static class SequenceCopier
{
    /// <summary>Opens the receiver, appends each item of the sequence to it, and closes it.</summary>
    /// <param name="input">The sequence.</param>
    /// <param name="output">The receiver.</param>
    /// <exception cref="Trans.XPathException">Reading the sequence or writing it fails.</exception>
    public static void CopySequence(ISequenceIterator input, IReceiver output)
    {
        if (output is null)
        {
            throw new ArgumentNullException(nameof(output));
        }
        output.Open();
        SequenceTool.Supply(input, item => output.Append(item));
        output.Close();
    }
}
