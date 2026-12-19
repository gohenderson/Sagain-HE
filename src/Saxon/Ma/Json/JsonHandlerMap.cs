// Ported from net/sf/saxon/ma/json/JsonHandlerMap.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Ma.Arrays;
using Sagain.Ma.Map;
using Sagain.Om;
using Sagain.Str;
using Sagain.Value;

namespace Sagain.Ma.Json;

/// <summary>A handler for the JSON parser that builds the maps and arrays the JSON represents.</summary>
internal class JsonHandlerMap : JsonHandler
{
    private readonly Stack<object> _stack = new();
    private readonly Stack<UnicodeString> _keys = new();
    private readonly MapFunctionSet.OnDuplicatesAction? _duplicatesCombiner;
    private IGroundedValue _nullRepresentation = EmptySequence.Instance;

    /// <summary>Creates the handler.</summary>
    /// <param name="context">The dynamic context.</param>
    /// <param name="parser">The parser.</param>
    /// <param name="flags">The parser's options.</param>
    public JsonHandlerMap(IXPathContext context, JsonParser parser, int flags)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        Context = context;
        Parser = parser;
        Flags = flags;
        if ((flags & JsonParser.DuplicatesFirst) != 0)
        {
            _duplicatesCombiner = (a, _, _) => a;
        }
        else if ((flags & JsonParser.DuplicatesLast) != 0)
        {
            _duplicatesCombiner = (_, b, _) => b;
        }
        Escape = (flags & JsonParser.Escape) != 0;
        CharChecker = context.Configuration.ValidCharacterChecker;
    }

    /// <summary>The parser.</summary>
    public JsonParser Parser { get; }

    /// <summary>The parser's options.</summary>
    public int Flags { get; }

    /// <summary>Sets what JSON's null becomes (the <c>null</c> option).</summary>
    /// <param name="representation">The value.</param>
    public void SetNullRepresentation(IGroundedValue representation) => _nullRepresentation = representation;

    /// <inheritdoc/>
    public override ISequence? GetResult() => (ISequence)_stack.Peek();

    /// <inheritdoc/>
    public override bool SetKey(UnicodeString key)
    {
        _keys.Push(key);
        return false;
    }

    /// <inheritdoc/>
    public override void StartArray() => _stack.Push(new SimpleArrayItem(new List<IGroundedValue>()));

    /// <inheritdoc/>
    public override void EndArray()
    {
        var arrayItem = (ArrayItem)_stack.Pop();
        if (_stack.Count == 0)
        {
            _stack.Push(arrayItem); // the end
        }
        else
        {
            WriteItem(arrayItem);
        }
    }

    /// <inheritdoc/>
    public override void StartMap()
    {
        var mapBuilder = new StringMapBuilder(40);
        mapBuilder.SetCombiner(_duplicatesCombiner);
        _stack.Push(mapBuilder);
    }

    /// <inheritdoc/>
    public override void EndMap()
    {
        var map = (StringMapBuilder)_stack.Pop();
        if (_stack.Count == 0)
        {
            _stack.Push(map.GetCompletedMap()); // the end
        }
        else
        {
            WriteItem(map.GetCompletedMap());
        }
    }

    // Writes a value into the current array, or into the current map with the key set before.
    private void WriteItem(IGroundedValue val)
    {
        if (_stack.Count == 0)
        {
            _stack.Push(val);
        }
        else if (_stack.Peek() is SimpleArrayItem array)
        {
            array.GetMembers().Add(val.Materialize());
        }
        else
        {
            var map = (StringMapBuilder)_stack.Peek();
            map.Put(_keys.Pop(), val);
        }
    }

    /// <inheritdoc/>
    public override void WriteNumeric(string asString, IItem parsedValue) => WriteItem(parsedValue);

    /// <inheritdoc/>
    public override void WriteString(UnicodeString val) => WriteItem(new StringValue(val));

    /// <inheritdoc/>
    public override void WriteBoolean(bool value) => WriteItem(BooleanValue.Get(value));

    /// <inheritdoc/>
    public override void WriteNull() => WriteItem(_nullRepresentation);
}
