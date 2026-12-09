// Ported from net/sf/saxon/s9api/SaxonApiUncheckedException.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Api;

/// <summary>
/// An error reported by the API where the method can't declare a <see cref="SaxonApiException"/>,
/// such as while enumerating a sequence; its <see cref="Exception.InnerException"/> is the
/// underlying error.
/// </summary>
/// <remarks>
/// Saxonica's .NET code throws a <c>NotImplementedException</c> here (a
/// <c>CSharp.emitCode</c> hint); the port keeps the Java's behaviour.
/// </remarks>
[Serializable]
#pragma warning disable CA1032 // The constructor is the Java's
public class SaxonApiUncheckedException : Exception
#pragma warning restore CA1032
{
    /// <summary>Wraps an underlying error.</summary>
    /// <param name="err">The error.</param>
    public SaxonApiUncheckedException(Exception err)
        : base(null, err ?? throw new ArgumentNullException(nameof(err)))
    {
    }

    /// <summary>The underlying error's message.</summary>
    public override string Message => InnerException!.Message;
}
