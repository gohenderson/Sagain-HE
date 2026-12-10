// New in the port: SaxonCS's Saxon.Api.IProcessorInitializer.
// C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Api;

/// <summary>
/// Code that sets up a newly made <see cref="Processor"/>, for instance to register extension
/// functions or collations before it is used.
/// </summary>
public interface IProcessorInitializer
{
    /// <summary>Sets up the processor.</summary>
    /// <param name="processor">The new processor.</param>
    void Initialize(Processor processor);
}
