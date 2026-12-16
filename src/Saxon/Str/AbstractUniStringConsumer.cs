// Ported from net/sf/saxon/str/AbstractUniStringConsumer.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Sagain.Str;

/// <summary>
/// The base of string consumers that need only <see cref="Accept"/>: <see cref="Open"/> and
/// <see cref="Close"/> do nothing, as the Java interface's default methods do.
/// </summary>
internal abstract class AbstractUniStringConsumer : IUniStringConsumer
{
    /// <inheritdoc/>
    public virtual void Open()
    {
        // no action
    }

    /// <inheritdoc/>
    public abstract IUniStringConsumer Accept(UnicodeString chars);

    /// <inheritdoc/>
    public virtual void Close()
    {
    }
}
