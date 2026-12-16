// Ported from net/sf/saxon/resource/JSONResource.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Lib;
using Sagain.Ma.Json;
using Sagain.Om;
using Sagain.Str;
using Sagain.Value;

namespace Sagain.Resource;

/// <summary>
/// A resource read as JSON: its item is what <c>parse-json</c> gives (a map, an array, or an
/// atomic value). (Java <c>JSONResource</c>.)
/// </summary>
internal class JSONResource : IResource
{
    private readonly Configuration _config;
    private readonly string? _href;
    private UnicodeString? _jsonStr;
    private IItem? _item;
    private readonly IXPathContext _context;
    private readonly AbstractResourceCollection.InputDetails _details;

    /// <summary>Makes JSON resources (the <see cref="ResourceFactory"/>).</summary>
    public static readonly ResourceFactory Factory = (context, details) =>
        new JSONResource(context ?? throw new ArgumentNullException(nameof(context)), details);

    private static readonly StringValue SvUseFirst = new(Latin1.Of("use-first"));

    /// <summary>Makes a resource from its details; with no encoding, it is read as UTF-8.</summary>
    /// <param name="context">The dynamic context.</param>
    /// <param name="details">The details.</param>
    public JSONResource(IXPathContext context, AbstractResourceCollection.InputDetails details)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _details = details ?? throw new ArgumentNullException(nameof(details));
        _config = context.Configuration;
        _href = details.ResourceUri;
        details.Encoding ??= "UTF-8";
    }

    /// <inheritdoc/>
    public string? ResourceUri => _href;

    /// <inheritdoc/>
    /// <returns>The parsed JSON, or null if the text can't be read and <c>on-error</c> isn't "fail".</returns>
    public IItem? GetItem()
    {
        if (_item is not null)
        {
            return _item;
        }
        if (_jsonStr is null)
        {
            var text = _details.ObtainCharacterContent(_config);
            if (text is null)
            {
                return null;
            }
            _jsonStr = StringView.Of(text);
        }
        var options = new Dictionary<string, IGroundedValue>(StringComparer.Ordinal)
        {
            ["liberal"] = BooleanValue.False,
            ["duplicates"] = SvUseFirst,
            ["escape"] = BooleanValue.False,
        };
        return _item = ParseJsonFn.Parse(_jsonStr.CodePoints(), options, _context);
    }

    /// <inheritdoc/>
    public string? ContentType => "application/json";
}
