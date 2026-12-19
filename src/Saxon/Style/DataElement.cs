// Ported from net/sf/saxon/style/DataElement.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Tree.Linked;

namespace Sagain.Style;

/// <summary>
/// A top-level element in a stylesheet that isn't in the XSLT namespace: user-defined data,
/// ignored by the compiler. (Java <c>DataElement</c>.)
/// </summary>
internal class DataElement : ElementImpl
{
}
