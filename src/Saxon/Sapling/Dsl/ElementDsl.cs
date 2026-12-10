// Ported from net/sf/saxon/sapling/dsl/ElementDsl.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Sapling.Dsl;

/// <summary>A definition of an element's content: it adds attributes, namespaces and children
/// to the builder it is given. (Java functional interface <c>ElementDsl</c>, whose <c>buildWith</c> is the delegate's
/// invocation.)</summary>
/// <param name="builder">The builder for the element.</param>
public delegate void ElementDsl(ElementBuilder builder);
