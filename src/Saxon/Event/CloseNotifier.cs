// Ported from net/sf/saxon/event/CloseNotifier.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Event;

/// <summary>A receiver that runs actions when it's closed, after closing the next receiver.</summary>
/// <remarks>
/// The Java's actions are s9api <c>Action</c>s, which may throw a <c>SaxonApiException</c>; here
/// they're <see cref="Action"/>s, and an exception they throw is passed on as it is.
/// </remarks>
public class CloseNotifier : ProxyReceiver
{
    private readonly List<Action>? _actionList;

    /// <summary>Makes the notifier.</summary>
    /// <param name="next">The next receiver.</param>
    /// <param name="actionList">The actions, or null.</param>
    public CloseNotifier(IReceiver next, List<Action>? actionList)
        : base(next)
    {
        _actionList = actionList;
    }

    /// <inheritdoc/>
    public override void Close()
    {
        base.Close();
        if (_actionList is not null)
        {
            foreach (var action in _actionList)
            {
                action();
            }
        }
    }
}
