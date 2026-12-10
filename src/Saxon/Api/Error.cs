// New in the port: an error or warning, as SaxonCS's published API has it, over the Java's
// s9api.XmlProcessingError (IXmlProcessingError).
// C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Api;

/// <summary>An error or warning found while compiling or running XSLT, XQuery or XPath.</summary>
/// <remarks>
/// The SaxonCS shape of <see cref="IXmlProcessingError"/>, which <see cref="Implementation"/>
/// gives. An <see cref="ErrorReporter"/> is given these.
/// </remarks>
#pragma warning disable CA1716 // Named as in SaxonCS; it clashes only with VB's Error.
public class Error
#pragma warning restore CA1716
{
    internal Error(IXmlProcessingError error)
    {
        Implementation = error ?? throw new ArgumentNullException(nameof(error));
    }

    /// <summary>The underlying error.</summary>
    public IXmlProcessingError Implementation { get; }

    /// <summary>The exception that caused the error, or null.</summary>
    public Exception? Cause => Implementation.Cause;

    /// <summary>The error code, or null if there's none.</summary>
    public QName? ErrorCode => Implementation.ErrorCode is { } code ? new QName(code) : null;

    /// <summary>The language the error was found in.</summary>
    public HostLanguage HostLanguage => Implementation.HostLanguage;

    /// <summary>Whether the error has already been reported, so that it isn't reported twice.</summary>
    public bool IsAlreadyReported
    {
        get => Implementation.IsAlreadyReported;
        set => Implementation.IsAlreadyReported = value;
    }

    /// <summary>Whether it's a static error (found while compiling).</summary>
    public bool IsStaticError => Implementation.IsStaticError;

    /// <summary>Whether it's a type error.</summary>
    public bool IsTypeError => Implementation.IsTypeError;

    /// <summary>Whether it's a warning, not an error.</summary>
    public bool IsWarning => Implementation.IsWarning;

    /// <summary>Where the error was found, or null if that isn't known.</summary>
    public Location? Location => Location.Of(Implementation.Location);

    /// <summary>The error message.</summary>
    public string Message => Implementation.Message;

    /// <summary>The URI of the module the error was found in, or null.</summary>
    public string? ModuleUri => Implementation.ModuleUri;

    /// <summary>
    /// A message to give if an error reporter makes processing stop by setting it (for a
    /// warning, this turns it into an error), or null.
    /// </summary>
    public string? TerminationMessage
    {
        get => Implementation.TerminationMessage;
        set => Implementation.TerminationMessage = value;
    }

    /// <summary>The same error as a warning.</summary>
    public Error AsWarning() => new(Implementation.AsWarning());

    /// <summary>The error code and message.</summary>
    public override string ToString() => (ErrorCode is { } c ? c.LocalName + " " : "") + Message;
}
