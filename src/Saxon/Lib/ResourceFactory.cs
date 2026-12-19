// Ported from net/sf/saxon/lib/ResourceFactory.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Resource;

namespace Sagain.Lib;

/// <summary>
/// Makes a resource of one media type from the details of its input, for a collection.
/// (Java <c>ResourceFactory</c>, a functional interface.)
/// </summary>
/// <param name="context">The dynamic context, or null.</param>
/// <param name="details">The input: its URI, content, media type and encoding.</param>
/// <returns>The resource.</returns>
/// <exception cref="Trans.XPathException">The resource can't be made.</exception>
internal delegate IResource ResourceFactory(IXPathContext? context, AbstractResourceCollection.InputDetails details);
