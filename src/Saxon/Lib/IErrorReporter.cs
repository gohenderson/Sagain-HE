// Ported from net/sf/saxon/lib/ErrorReporter.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Api;

namespace Sagain.Lib;

/// <summary>
/// Receives the errors and warnings found while compiling or running a stylesheet or query.
/// (Java <c>ErrorReporter</c>.)
/// </summary>
internal interface IErrorReporter
{
    /// <summary>
    /// Reports an error or warning. Setting the error's
    /// <see cref="IXmlProcessingError.TerminationMessage"/> asks for processing to stop.
    /// </summary>
    void Report(IXmlProcessingError processingError);
}
