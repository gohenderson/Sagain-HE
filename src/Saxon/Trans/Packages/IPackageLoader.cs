// Ported from net/sf/saxon/trans/packages/IPackageLoader.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;
using Sagain.Lib;
using Sagain.Om;
using Sagain.Style;

namespace Sagain.Trans.Packages;

/// <summary>Loads a compiled package (a SEF file).</summary>
/// <remarks>Java's <c>loadPackage</c> also takes the schemas the package may use, which Saxon-HE
/// never has.</remarks>
internal interface IPackageLoader
{
    /// <summary>Loads a package from its exported form, already parsed.</summary>
    /// <param name="doc">The document node.</param>
    StylesheetPackage LoadPackageDoc(INodeInfo doc);

    /// <summary>Loads a package from a SEF file, checking its checksum.</summary>
    /// <param name="source">Where the file is.</param>
    StylesheetPackage LoadPackage(Source source);
}
