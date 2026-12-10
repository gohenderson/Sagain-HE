// Ported from net/sf/saxon/event/FilterFactory.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Event;

/// <summary>Makes a filter on a push pipeline (usually a <see cref="ProxyReceiver"/>).</summary>
/// <param name="next">The next receiver in the pipeline.</param>
/// <returns>A receiver that sends its events on to <paramref name="next"/>.</returns>
public delegate IReceiver FilterFactory(IReceiver next);
