// New in the port: an error reporter that adds to a list, as the Java's setErrorList methods
// make with errorList::add.
// C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Saxon.Lib;

namespace Saxon.Api;

/// <summary>An error reporter that adds each error to a list.</summary>
internal sealed class ErrorListReporter : IErrorReporter
{
    private readonly IList<IXmlProcessingError> _list;

    public ErrorListReporter(IList<IXmlProcessingError> list) => _list = list;

    public void Report(IXmlProcessingError processingError) => _list.Add(processingError);
}
