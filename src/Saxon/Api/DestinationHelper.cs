// Ported from net/sf/saxon/s9api/DestinationHelper.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Api;

/// <summary>Keeps a destination's close listeners and runs them when it closes.</summary>
internal sealed class DestinationHelper
{
    private readonly IDestination _helpee;

    public DestinationHelper(IDestination helpee) => _helpee = helpee;

    public void OnClose(Action listener) => Listeners.Add(listener);

    public void CloseAndNotify()
    {
        _helpee.Close();
        foreach (var action in Listeners)
        {
            action();
        }
    }

    public List<Action> Listeners { get; } = [];
}
