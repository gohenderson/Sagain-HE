// Ported from net/sf/saxon/sapling/dsl/DocumentDsl.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Sagain.Sapling.Dsl;

/// <summary>A definition of a document's content: it adds children to the builder it is given.
/// (Java functional interface <c>DocumentDsl</c>, whose <c>buildWith</c> is the delegate's
/// invocation.)</summary>
/// <param name="builder">The builder for the document.</param>
internal delegate void DocumentDsl(DocumentBuilder builder);
