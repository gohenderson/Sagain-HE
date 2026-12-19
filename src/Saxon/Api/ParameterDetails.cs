// Ported from net/sf/saxon/s9api/XsltExecutable.java (Saxon-HE 13.1): its nested class ParameterDetails.
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Om;
using Sagain.Value;

namespace Sagain.Api;

/// <summary>
/// The declared type of a stylesheet parameter, whether it is required, and where it is
/// declared. (Java <c>XsltExecutable.ParameterDetails</c>; a top-level class, as in SaxonCS.)
/// </summary>
public class ParameterDetails
{
    private readonly Processor _processor;

    internal ParameterDetails(Processor processor, SequenceType type, bool isRequired, ILocation? location)
    {
        _processor = processor;
        UnderlyingDeclaredType = type;
        Required = isRequired;
        Location = Location.Of(location);
    }

    /// <summary>Where the parameter is declared, if known.</summary>
    public Location? Location { get; }

    /// <summary>The declared type.</summary>
    public XdmSequenceType DeclaredType => XdmSequenceType.FromUnderlyingSequenceType(_processor, UnderlyingDeclaredType);

    /// <summary>The declared item type.</summary>
    public XdmItemType DeclaredItemType =>
        new ConstructedItemType(UnderlyingDeclaredType.PrimaryType, _processor.Implementation);

    /// <summary>The declared cardinality.</summary>
    public OccurrenceIndicator DeclaredCardinality =>
        Cardinality.GetOccurrenceIndicatorForCardinality(UnderlyingDeclaredType.Cardinality);

    /// <summary>The declared type, as the engine has it.</summary>
    internal SequenceType UnderlyingDeclaredType { get; }

    /// <summary>Whether the parameter is required.</summary>
    public bool Required { get; }
}
