// New in the port: stands in for Java's own library, which Saxon-HE 13.1 relies on. Ported from
// OpenJDK 21: java.base/sun/text/UCompactIntArray.java.
// C# port by the Sagain-HE contributors.
//
// Copyright (c) 2003, Oracle and/or its affiliates. All rights reserved.
// DO NOT ALTER OR REMOVE COPYRIGHT NOTICES OR THIS FILE HEADER.
//
// This code is free software; you can redistribute it and/or modify it
// under the terms of the GNU General Public License version 2 only, as
// published by the Free Software Foundation.  Oracle designates this
// particular file as subject to the "Classpath" exception as provided
// by Oracle in the LICENSE file that accompanied this code.
//
// This code is distributed in the hope that it will be useful, but WITHOUT
// ANY WARRANTY; without even the implied warranty of MERCHANTABILITY or
// FITNESS FOR A PARTICULAR PURPOSE.  See the GNU General Public License
// version 2 for more details (a copy is included in the LICENSE file that
// accompanied this code).
//
// You should have received a copy of the GNU General Public License version
// 2 along with this work; if not, write to the Free Software Foundation,
// Inc., 51 Franklin St, Fifth Floor, Boston, MA 02110-1301 USA.
//
// Please contact Oracle, 500 Oracle Parkway, Redwood Shores, CA 94065 USA
// or visit www.oracle.com if you need additional information or have any
// questions.
//
// The LICENSE file is LICENSE-OpenJDK.txt in this directory.

namespace Sagain.JavaText;

/// <summary>A map from code points to ints, by plane, that can be compacted once built.</summary>
internal sealed class UCompactIntArray
{
    private const int PlaneMask = 0x30000;
    private const int PlaneShift = 16;
    private const int PlaneCount = 0x10;
    private const int CodePointMask = 0xffff;
    private const int UnicodeCount = 0x10000;
    private const int BlockShift = 7;
    private const int BlockCount = 1 << BlockShift;
    private const int IndexShift = 16 - BlockShift;
    private const int IndexCount = 1 << IndexShift;
    private const int BlockMask = BlockCount - 1;

    private readonly int _defaultValue;
    private readonly int[]?[] _values = new int[16][];
    private readonly short[]?[] _indices = new short[16][];
    private readonly bool[]?[] _blockTouched = new bool[16][];
    private readonly bool[] _planeTouched = new bool[16];
    private bool _isCompact;

    public UCompactIntArray(int defaultValue) => _defaultValue = defaultValue;

    public int ElementAt(int index)
    {
        // As in the Java, only two bits of the plane are looked at: planes 4 to 16 share
        // planes 0 to 3's entries.
        var plane = (index & PlaneMask) >> PlaneShift;
        if (!_planeTouched[plane])
        {
            return _defaultValue;
        }
        index &= CodePointMask;
        return _values[plane]![(_indices[plane]![index >> BlockShift] & 0xFFFF) + (index & BlockMask)];
    }

    public void SetElementAt(int index, int value)
    {
        if (_isCompact)
        {
            Expand();
        }
        var plane = (index & PlaneMask) >> PlaneShift;
        if (!_planeTouched[plane])
        {
            InitPlane(plane);
        }
        index &= CodePointMask;
        _values[plane]![index] = value;
        _blockTouched[plane]![index >> BlockShift] = true;
    }

    public void Compact()
    {
        if (_isCompact)
        {
            return;
        }
        for (var plane = 0; plane < PlaneCount; plane++)
        {
            if (!_planeTouched[plane])
            {
                continue;
            }
            var limitCompacted = 0;
            var iBlockStart = 0;
            short iUntouched = -1;
            var indices = _indices[plane]!;
            var values = _values[plane]!;
            var touched = _blockTouched[plane]!;
            for (var i = 0; i < indices.Length; ++i, iBlockStart += BlockCount)
            {
                indices[i] = -1;
                if (!touched[i] && iUntouched != -1)
                {
                    // If no values in this block were set, we can just set its
                    // index to be the same as some other block with no values
                    // set, assuming we've seen one yet.
                    indices[i] = iUntouched;
                }
                else
                {
                    var jBlockStart = limitCompacted * BlockCount;
                    if (i > limitCompacted)
                    {
                        Array.Copy(values, iBlockStart, values, jBlockStart, BlockCount);
                    }
                    if (!touched[i])
                    {
                        // If this is the first untouched block we've seen, remember it.
                        iUntouched = unchecked((short)jBlockStart);
                    }
                    indices[i] = unchecked((short)jBlockStart);
                    limitCompacted++;
                }
            }

            // we are done compacting, so now make the array shorter
            var newSize = limitCompacted * BlockCount;
            var result = new int[newSize];
            Array.Copy(values, 0, result, 0, newSize);
            _values[plane] = result;
            _blockTouched[plane] = null;
        }
        _isCompact = true;
    }

    private void Expand()
    {
        if (!_isCompact)
        {
            return;
        }
        for (var plane = 0; plane < PlaneCount; plane++)
        {
            if (!_planeTouched[plane])
            {
                continue;
            }
            var touched = new bool[IndexCount];
            _blockTouched[plane] = touched;
            var tempArray = new int[UnicodeCount];
            var indices = _indices[plane]!;
            var values = _values[plane]!;
            for (var i = 0; i < UnicodeCount; ++i)
            {
                // As in the Java, where "&" binds more loosely than "+".
                tempArray[i] = values[indices[i >> BlockShift] & (0xffff + (i & BlockMask))];
                touched[i >> BlockShift] = true;
            }
            for (var i = 0; i < IndexCount; ++i)
            {
                indices[i] = unchecked((short)(i << BlockShift));
            }
            _values[plane] = tempArray;
        }
        _isCompact = false;
    }

    private void InitPlane(int plane)
    {
        var values = new int[UnicodeCount];
        var indices = new short[IndexCount];
        _values[plane] = values;
        _indices[plane] = indices;
        _blockTouched[plane] = new bool[IndexCount];
        _planeTouched[plane] = true;

        if (_planeTouched[0] && plane != 0)
        {
            Array.Copy(_indices[0]!, 0, indices, 0, IndexCount);
        }
        else
        {
            for (var i = 0; i < IndexCount; ++i)
            {
                indices[i] = unchecked((short)(i << BlockShift));
            }
        }
        for (var i = 0; i < UnicodeCount; ++i)
        {
            values[i] = _defaultValue;
        }
    }
}
