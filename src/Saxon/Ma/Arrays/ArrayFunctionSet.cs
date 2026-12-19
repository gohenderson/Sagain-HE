// Ported from net/sf/saxon/ma/arrays/ArrayFunctionSet.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Expr;
using Sagain.Expr.Elab;
using Sagain.Functions;
using Sagain.Functions.Registry;
using Sagain.Ma.Zeno;
using Sagain.Om;
using Sagain.Trans;
using Sagain.Type;
using Sagain.Value;

namespace Sagain.Ma.Arrays;

/// <summary>The functions in the <c>array:</c> namespace defined in XPath 3.1.</summary>
/// <remarks>
/// Not ported: XPath 4.0's signatures (callbacks that take a position, with
/// <c>withAcceptReducedArity</c>, and an optional length for <c>array:subarray</c>), which
/// Saxon-HE never uses; the 4.0 functions <c>array:empty</c> and <c>array:foot</c>, which
/// the Java defines but doesn't register; and <c>arrayMembers</c> (XPath 4.0's
/// <c>array:members</c>, through shaped maps).
/// </remarks>
internal sealed class ArrayFunctionSet : BuiltInFunctionSet
{
    private static readonly ArrayFunctionSet TheInstance31 = new(31);
    private static readonly ArrayFunctionSet TheInstance40 = new(40);

    private ArrayFunctionSet(int version) => Init(version);

    /// <summary>The function set for an XPath version.</summary>
    /// <param name="version">The version, such as 31.</param>
    public static ArrayFunctionSet GetInstance(int version) => version >= 40 ? TheInstance40 : TheInstance31;

    private void Init(int version)
    {
        Register("append", 2, e => e.Populate(() => new ArrayAppend(), ArrayItemType.AnyArrayType, One, 0)
            .Arg(0, ArrayItemType.AnyArrayType, One | Ins, null)
            .Arg(1, AnyItemType.Instance, Star | Nav, null));

        var filterFunctionType = new SpecificFunctionType([SequenceType.AnySequence], SequenceType.SingleBoolean);
        Register("filter", 2, e => e.Populate(() => new ArrayFilter(), ArrayItemType.AnyArrayType, One, 0)
            .Arg(0, ArrayItemType.AnyArrayType, One | Ins, null)
            .Arg(1, filterFunctionType, One | Ins, null));

        Register("flatten", 1, e => e.Populate(() => new ArrayFlatten(), AnyItemType.Instance, Star, 0)
            .Arg(0, AnyItemType.Instance, Star | Abs, null));

        var foldFunctionType = new SpecificFunctionType([SequenceType.AnySequence, SequenceType.AnySequence], SequenceType.AnySequence);
        Register("fold-left", 3, e => e.Populate(() => new ArrayFoldLeft(), AnyItemType.Instance, Star, 0)
            .Arg(0, ArrayItemType.AnyArrayType, One | Ins, null)
            .Arg(1, AnyItemType.Instance, Star | Nav, null)
            .Arg(2, foldFunctionType, One | Ins, null));
        Register("fold-right", 3, e => e.Populate(() => new ArrayFoldRight(), AnyItemType.Instance, Star, 0)
            .Arg(0, ArrayItemType.AnyArrayType, One | Ins, null)
            .Arg(1, AnyItemType.Instance, Star | Nav, null)
            .Arg(2, foldFunctionType, One | Ins, null));

        var forEachFunctionType = new SpecificFunctionType([SequenceType.AnySequence], SequenceType.AnySequence);
        Register("for-each", 2, e => e.Populate(() => new ArrayForEach(), ArrayItemType.AnyArrayType, One, 0)
            .Arg(0, ArrayItemType.AnyArrayType, One | Ins, null)
            .Arg(1, forEachFunctionType, One | Ins, null));

        var forEachPairFunctionType = new SpecificFunctionType([SequenceType.AnySequence, SequenceType.AnySequence], SequenceType.AnySequence);
        Register("for-each-pair", 3, e => e.Populate(() => new ArrayForEachPair(), ArrayItemType.AnyArrayType, One, 0)
            .Arg(0, ArrayItemType.AnyArrayType, One | Ins, null)
            .Arg(1, ArrayItemType.AnyArrayType, One | Ins, null)
            .Arg(2, forEachPairFunctionType, One | Ins, null));

        Register("get", 2, e => e.Populate(() => new ArrayGet(), AnyItemType.Instance, Star, 0)
            .Arg(0, ArrayItemType.AnyArrayType, One | Ins, null)
            .Arg(1, BuiltInAtomicType.Integer, One | Abs, null));

        Register("head", 1, e => e.Populate(() => new ArrayHead(), AnyItemType.Instance, Star, 0)
            .Arg(0, ArrayItemType.AnyArrayType, One | Ins, null));

        Register("insert-before", 3, e => e.Populate(() => new ArrayInsertBefore(), ArrayItemType.AnyArrayType, One, 0)
            .Arg(0, ArrayItemType.AnyArrayType, One | Ins, null)
            .Arg(1, BuiltInAtomicType.Integer, One | Abs, null)
            .Arg(2, AnyItemType.Instance, Star | Nav, null));

        Register("join", 1, e => e.Populate(() => new ArrayJoin(), ArrayItemType.AnyArrayType, One, 0)
            .Arg(0, ArrayItemType.AnyArrayType, Star | Ins, null));

        Register("put", 3, e => e.Populate(() => new ArrayPut(), ArrayItemType.AnyArrayType, One, 0)
            .Arg(0, ArrayItemType.AnyArrayType, One | Ins, null)
            .Arg(1, BuiltInAtomicType.Integer, One | Ins, null)
            .Arg(2, AnyItemType.Instance, Star | Nav, null));

        Register("remove", 2, e => e.Populate(() => new ArrayRemove(), ArrayItemType.AnyArrayType, One, 0)
            .Arg(0, ArrayItemType.AnyArrayType, One | Ins, null)
            .Arg(1, BuiltInAtomicType.Integer, Star | Abs, null));

        Register("reverse", 1, e => e.Populate(() => new ArrayReverse(), ArrayItemType.AnyArrayType, One, 0)
            .Arg(0, ArrayItemType.AnyArrayType, One | Ins, null));

        Register("size", 1, e => e.Populate(() => new ArraySize(), BuiltInAtomicType.Integer, One, 0)
            .Arg(0, ArrayItemType.AnyArrayType, One | Ins, null));

        var sortFunctionType = new SpecificFunctionType([SequenceType.AnySequence], SequenceType.AtomicSequence);

        Register("sort", 1, e => e.Populate(() => new ArraySort(), ArrayItemType.AnyArrayType, One, 0)
            .Arg(0, ArrayItemType.AnyArrayType, One | Ins, null));

        Register("sort", 2, e => e.Populate(() => new ArraySort(), ArrayItemType.AnyArrayType, One, 0)
            .Arg(0, ArrayItemType.AnyArrayType, One | Ins, null)
            .Arg(1, BuiltInAtomicType.String, Opt | Abs, null));

        Register("sort", 3, e => e.Populate(() => new ArraySort(), ArrayItemType.AnyArrayType, One, 0)
            .Arg(0, ArrayItemType.AnyArrayType, One | Ins, null)
            .Arg(1, BuiltInAtomicType.String, Opt | Abs, null)
            .Arg(2, sortFunctionType, One | Ins, null));

        Register("subarray", 2, e => e.Populate(() => new ArraySubarray(), ArrayItemType.AnyArrayType, One, 0)
            .Arg(0, ArrayItemType.AnyArrayType, One | Ins, null)
            .Arg(1, BuiltInAtomicType.Integer, One | Abs, null));
        Register("subarray", 3, e => e.Populate(() => new ArraySubarray(), ArrayItemType.AnyArrayType, One, 0)
            .Arg(0, ArrayItemType.AnyArrayType, One | Ins, null)
            .Arg(1, BuiltInAtomicType.Integer, One | Abs, null)
            .Arg(2, BuiltInAtomicType.Integer, (version >= 40 ? Opt : One) | Abs, null));

        Register("tail", 1, e => e.Populate(() => new ArrayTail(), ArrayItemType.AnyArrayType, One, 0)
            .Arg(0, ArrayItemType.AnyArrayType, One | Ins, null));

        // TODO (Saxonica): the following functions should be private
        Register("_to-sequence", 1, e => e.Populate(() => new ArrayToSequence(), AnyItemType.Instance, Star, 0)
            .Arg(0, ArrayItemType.AnyArrayType, One | Ins, null));
        Register("_from-sequence", 1, e => e.Populate(() => new ArrayFromSequence(), ArrayItemType.AnyArrayType, One, 0)
            .Arg(0, AnyItemType.Instance, Star | Ins, null));
    }

    /// <inheritdoc/>
    public override NamespaceUri Namespace => NamespaceUri.ArrayFunctions;

    /// <inheritdoc/>
    public override string ConventionalPrefix => "array";

    /// <summary>Checks that a subscript is in range: FOAY0001 if not.</summary>
    /// <param name="subscript">The subscript, counted from 1.</param>
    /// <param name="limit">The highest subscript allowed.</param>
    /// <returns>The subscript.</returns>
    public static int CheckSubscript(IntegerValue subscript, int limit)
    {
        if (subscript is null)
        {
            throw new ArgumentNullException(nameof(subscript));
        }
        var index = subscript.AsSubscript();
        if (index <= 0)
        {
            throw new XPathException("Array subscript " + subscript.UnicodeStringValue + " is out of range", "FOAY0001");
        }
        if (index > limit)
        {
            throw new XPathException("Array subscript " + subscript.UnicodeStringValue + " exceeds limit (" + limit + ")", "FOAY0001");
        }
        return index;
    }

    /// <summary>
    /// A function that makes an array, and decides which kind to make from how often its arrays
    /// have been converted (changed) before.
    /// </summary>
    public abstract class ArrayGeneratingFunction : SystemFunction, IPingable
    {
        private double _numberOfCalls;
        private double _numberOfConversions;
        private double _totalSize;

        /// <summary>Notes that an array this function made has been converted.</summary>
        public void Ping() => _numberOfConversions++;

        /// <summary>The size of array to expect, from the arrays made so far.</summary>
        protected int ExpectedSize() => _numberOfCalls < 10 ? 10 : (int)(_totalSize / _numberOfCalls * 1.05); // allow a little leeway

        /// <summary>Makes an array of the given members.</summary>
        /// <param name="members">The members.</param>
        protected ArrayItem MakeArray(List<IGroundedValue> members)
        {
            if (members is null)
            {
                throw new ArgumentNullException(nameof(members));
            }
            if (_numberOfConversions > Math.Max(10, _numberOfCalls * 0.5))
            {
                // More than half the calls result in the array being converted...
                return new ImmutableArrayItem(members);
            }
            _numberOfCalls++;
            _totalSize += members.Count;
            var result = new SimpleArrayItem(members);
            result.RequestNotification(this);
            return result;
        }
    }

    private static ArrayItem ArrayArg(ISequence[] arguments, int n) => (ArrayItem)arguments![n].Head()!;

    private static bool IsTrue(ISequence result) => result.Head() is BooleanValue { BoolValue: true };

    /// <summary><c>array:append($array, $appendage)</c>.</summary>
    public sealed class ArrayAppend : SystemFunction
    {
        /// <inheritdoc/>
        public override ISequence Call(IXPathContext context, ISequence[] arguments) =>
            ArrayArg(arguments, 0).Append(arguments[1].Materialize());
    }

    /// <summary><c>array:filter($array, $function)</c>.</summary>
    public sealed class ArrayFilter : ArrayGeneratingFunction
    {
        /// <inheritdoc/>
        public override ISequence Call(IXPathContext context, ISequence[] arguments)
        {
            var array = ArrayArg(arguments, 0);
            var fn = (IFunctionItem)arguments[1].Head()!;
            var list = new List<IGroundedValue>(ExpectedSize());
            switch (fn.Arity)
            {
                case 0:
                    return IsTrue(DynamicCall(fn, context)) ? array : SimpleArrayItem.EmptyArray;
                case 1:
                    foreach (var gv in array.Members())
                    {
                        if (IsTrue(DynamicCall(fn, context, gv)))
                        {
                            list.Add(gv);
                        }
                    }
                    return MakeArray(list);
                case 2:
                    var position = 0;
                    foreach (var gv in array.Members())
                    {
                        if (IsTrue(DynamicCall(fn, context, gv, new Int64Value(++position))))
                        {
                            list.Add(gv);
                        }
                    }
                    return MakeArray(list);
                default:
                    throw new XPathException("Wrong arity for array:filter callback function");
            }
        }
    }

    /// <summary><c>array:flatten($input)</c>.</summary>
    public sealed class ArrayFlatten : SystemFunction
    {
        private static void Flatten(ISequence arg, List<IItem> output) =>
            SequenceTool.Supply(arg.Iterate(), item =>
            {
                if (item is ArrayItem array)
                {
                    foreach (var member in array.Members())
                    {
                        Flatten(member, output);
                    }
                }
                else
                {
                    output.Add(item);
                }
            });

        /// <inheritdoc/>
        public override ISequence Call(IXPathContext context, ISequence[] arguments)
        {
            var output = new List<IItem>();
            Flatten(arguments![0], output);
            return SequenceExtent.MakeSequenceExtent(output);
        }
    }

    /// <summary><c>array:fold-left($array, $zero, $function)</c>.</summary>
    public sealed class ArrayFoldLeft : SystemFunction
    {
        /// <inheritdoc/>
        public override ISequence Call(IXPathContext context, ISequence[] arguments)
        {
            var array = ArrayArg(arguments, 0);
            var arraySize = array.ArrayLength;
            var zero = arguments[1];
            var fn = (IFunctionItem)arguments[2].Head()!;
            var arity = fn.Arity;
            var args = new ISequence[arity];
            for (var i = 0; i < arraySize; i++)
            {
                if (arity > 0)
                {
                    args[0] = zero;
                    if (arity > 1)
                    {
                        args[1] = array.Get(i);
                    }
                }
                zero = DynamicCall(fn, context, args);
            }
            return zero;
        }
    }

    /// <summary><c>array:fold-right($array, $zero, $function)</c>.</summary>
    public sealed class ArrayFoldRight : SystemFunction
    {
        /// <inheritdoc/>
        public override ISequence Call(IXPathContext context, ISequence[] arguments)
        {
            var array = ArrayArg(arguments, 0);
            var zero = arguments[1];
            var fn = (IFunctionItem)arguments[2].Head()!;
            var arity = fn.Arity;
            var args = new ISequence[arity];
            for (var i = array.ArrayLength - 1; i >= 0; i--)
            {
                if (arity > 0)
                {
                    args[0] = array.Get(i);
                    if (arity > 1)
                    {
                        args[1] = zero;
                    }
                }
                zero = DynamicCall(fn, context, args);
            }
            return zero;
        }
    }

    /// <summary><c>array:for-each($array, $action)</c>.</summary>
    public sealed class ArrayForEach : ArrayGeneratingFunction
    {
        /// <inheritdoc/>
        public override ISequence Call(IXPathContext context, ISequence[] arguments)
        {
            var array = ArrayArg(arguments, 0);
            var fn = (IFunctionItem)arguments[1].Head()!;
            var arity = fn.Arity;
            var args = new ISequence[arity];
            var list = new List<IGroundedValue>(ExpectedSize());
            var position = 0;
            foreach (var gv in array.Members())
            {
                if (arity > 0)
                {
                    args[0] = gv;
                    if (arity > 1)
                    {
                        args[1] = new Int64Value(++position);
                    }
                }
                list.Add(DynamicCall(fn, context, args).Materialize());
            }
            return MakeArray(list);
        }
    }

    /// <summary><c>array:for-each-pair($array1, $array2, $action)</c>.</summary>
    public sealed class ArrayForEachPair : ArrayGeneratingFunction
    {
        /// <inheritdoc/>
        public override ISequence Call(IXPathContext context, ISequence[] arguments)
        {
            var array1 = ArrayArg(arguments, 0);
            var array2 = ArrayArg(arguments, 1);
            var fn = (IFunctionItem)arguments[2].Head()!;
            var arity = fn.Arity;
            var args = new ISequence[arity];
            var list = new List<IGroundedValue>(ExpectedSize());
            for (var i = 0; i < array1.ArrayLength && i < array2.ArrayLength; i++)
            {
                if (arity > 0)
                {
                    args[0] = array1.Get(i);
                    if (arity > 1)
                    {
                        args[1] = array2.Get(i);
                        if (arity > 2)
                        {
                            args[2] = new Int64Value(i + 1);
                        }
                    }
                }
                list.Add(DynamicCall(fn, context, args).Materialize());
            }
            return MakeArray(list);
        }
    }

    /// <summary><c>array:get($array, $position)</c>.</summary>
    public sealed class ArrayGet : SystemFunction
    {
        /// <inheritdoc/>
        public override ISequence Call(IXPathContext context, ISequence[] arguments)
        {
            var array = ArrayArg(arguments, 0);
            var index = (IntegerValue)arguments[1].Head()!;
            if (arguments.Length <= 2)
            {
                return array.Get(CheckSubscript(index, array.ArrayLength) - 1);
            }
            var i = index.AsSubscript();
            return i <= 0 || i > array.ArrayLength ? arguments[2] : array.Get(i - 1);
        }
    }

    /// <summary><c>array:head($array)</c>.</summary>
    public sealed class ArrayHead : SystemFunction
    {
        /// <inheritdoc/>
        public override ISequence Call(IXPathContext context, ISequence[] arguments)
        {
            var array = ArrayArg(arguments, 0);
            if (array.ArrayLength == 0)
            {
                throw new XPathException("Argument to array:head is an empty array", "FOAY0001");
            }
            return array.Get(0);
        }
    }

    /// <summary><c>array:insert-before($array, $position, $member)</c>.</summary>
    public sealed class ArrayInsertBefore : SystemFunction
    {
        /// <inheritdoc/>
        public override ISequence Call(IXPathContext context, ISequence[] arguments)
        {
            var array = ArrayArg(arguments, 0);
            var index = CheckSubscript((IntegerValue)arguments[1].Head()!, array.ArrayLength + 1) - 1;
            if (index < 0 || index > array.ArrayLength)
            {
                throw new XPathException("Specified position is not in range", "FOAY0001");
            }
            return array.Insert(index, arguments[2].Materialize());
        }
    }

    /// <summary><c>array:join($arrays)</c>.</summary>
    public sealed class ArrayJoin : SystemFunction
    {
        /// <inheritdoc/>
        public override ISequence Call(IXPathContext context, ISequence[] arguments)
        {
            var iterator = arguments![0].Iterate();
            ArrayItem array = SimpleArrayItem.EmptyArray;
            for (var next = (ArrayItem?)iterator.Next(); next is not null; next = (ArrayItem?)iterator.Next())
            {
                array = array.Concat(next);
            }
            return array;
        }
    }

    /// <summary><c>array:put($array, $position, $member)</c>.</summary>
    public sealed class ArrayPut : SystemFunction
    {
        /// <inheritdoc/>
        public override ISequence Call(IXPathContext context, ISequence[] arguments)
        {
            var array = ArrayArg(arguments, 0);
            var index = CheckSubscript((IntegerValue)arguments[1].Head()!, array.ArrayLength) - 1;
            return array.Put(index, arguments[2].Materialize());
        }
    }

    /// <summary><c>array:remove($array, $positions)</c>.</summary>
    public sealed class ArrayRemove : SystemFunction
    {
        /// <inheritdoc/>
        public override ISequence Call(IXPathContext context, ISequence[] arguments)
        {
            var array = ArrayArg(arguments, 0);
            var offsets = arguments[1].Materialize();
            if (offsets is IntegerValue iv)
            {
                return array.Remove(CheckSubscript(iv, array.ArrayLength) - 1);
            }
            var positions = new HashSet<int>();
            SequenceTool.Supply(offsets.Iterate(), pos => positions.Add(CheckSubscript((IntegerValue)pos, array.ArrayLength) - 1));
            return array.RemoveSeveral(positions);
        }
    }

    /// <summary><c>array:reverse($array)</c>.</summary>
    public sealed class ArrayReverse : ArrayGeneratingFunction
    {
        /// <inheritdoc/>
        public override ISequence Call(IXPathContext context, ISequence[] arguments)
        {
            var array = ArrayArg(arguments, 0);
            var list = new List<IGroundedValue>(array.ArrayLength);
            for (var i = 0; i < array.ArrayLength; i++)
            {
                list.Add(array.Get(array.ArrayLength - i - 1));
            }
            return MakeArray(list);
        }
    }

    /// <summary><c>array:size($array)</c>.</summary>
    public sealed class ArraySize : SystemFunction
    {
        /// <inheritdoc/>
        public override ISequence Call(IXPathContext context, ISequence[] arguments) =>
            new Int64Value(ArrayArg(arguments, 0).ArrayLength);
    }

    /// <summary><c>array:subarray($array, $start, $length?)</c>.</summary>
    public sealed class ArraySubarray : SystemFunction
    {
        /// <inheritdoc/>
        public override ISequence Call(IXPathContext context, ISequence[] arguments)
        {
            var array = ArrayArg(arguments, 0);
            var start = CheckSubscript((IntegerValue)arguments[1].Head()!, array.ArrayLength + 1);
            int length;
            if (arguments.Length == 3)
            {
                var len = (IntegerValue?)arguments[2].Head();
                if (len is null)
                {
                    length = array.ArrayLength - start + 1;
                }
                else
                {
                    var signum = len.Signum;
                    if (signum < 0)
                    {
                        throw new XPathException("Specified length of subarray is less than zero", "FOAY0002");
                    }
                    length = signum == 0 ? 0 : CheckSubscript(len, array.ArrayLength);
                }
            }
            else
            {
                length = array.ArrayLength - start + 1;
            }
            if (start < 1)
            {
                throw new XPathException("Start position is less than one", "FOAY0001");
            }
            if (start > array.ArrayLength + 1)
            {
                throw new XPathException("Start position is out of bounds", "FOAY0001");
            }
            if (start + length > array.ArrayLength + 1)
            {
                throw new XPathException("Specified length of subarray is too great for start position given", "FOAY0001");
            }
            return array.SubArray(start - 1, start + length - 1);
        }
    }

    /// <summary><c>array:tail($array)</c>.</summary>
    public sealed class ArrayTail : SystemFunction
    {
        /// <inheritdoc/>
        public override ISequence Call(IXPathContext context, ISequence[] arguments)
        {
            var array = ArrayArg(arguments, 0);
            if (array.ArrayLength < 1)
            {
                throw new XPathException("Argument to array:tail is an empty array", "FOAY0001");
            }
            return array.Remove(0);
        }
    }

    /// <summary><c>array:_to-sequence($array)</c>: the members of an array, concatenated.</summary>
    public sealed class ArrayToSequence : SystemFunction
    {
        /// <inheritdoc/>
        public override ISequence Call(IXPathContext context, ISequence[] arguments) => ToSequence(ArrayArg(arguments, 0));

        /// <summary>The members of an array, concatenated.</summary>
        /// <param name="array">The array.</param>
        public static ISequence ToSequence(ArrayItem array)
        {
            if (array is null)
            {
                throw new ArgumentNullException(nameof(array));
            }
            var results = new ZenoSequence();
            foreach (var seq in array.Members())
            {
                results = results.AppendSequence(seq);
            }
            return results;
        }
    }

    /// <summary><c>array:_from-sequence($input)</c>: an array with one member for each item.</summary>
    public sealed class ArrayFromSequence : FoldingFunction, IPingable
    {
        private double _numberOfCalls;
        private double _numberOfConversions;

        /// <summary>Notes that an array this function made has been converted.</summary>
        public void Ping() => _numberOfConversions++;

        /// <inheritdoc/>
        public override ISequence Call(IXPathContext context, ISequence[] arguments)
        {
            if (_numberOfConversions > Math.Max(10, _numberOfCalls * 0.5))
            {
                return ImmutableArrayItem.From(arguments![0].Iterate());
            }
            var result = SimpleArrayItem.MakeSimpleArrayItem(arguments![0].Iterate());
            result.RequestNotification(this);
            _numberOfCalls++;
            return result;
        }

        /// <inheritdoc/>
        public override IFold GetFold(IXPathContext context, params ISequence[] additionalArguments) => new FromSequenceFold();

        private sealed class FromSequenceFold : IFold
        {
            private readonly List<IGroundedValue> _members = [];

            public void ProcessItem(IItem item) => _members.Add(item);

            public bool IsFinished => false;

            public ISequence Result() => new SimpleArrayItem(_members);
        }
    }
}
