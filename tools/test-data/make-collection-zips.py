#!/usr/bin/env python3
# New in the port: makes the ZIP files of FunctionReference's coll.jarNested*, coll.zip64* and
# coll.zipBad* cases (tests/Saxon.Tests/Functions/FunctionReference/coll). Run it from the
# repository's root; the files it writes are committed, and their answers come from the Java.
# C# port copyright the Sagain-HE contributors.
# This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
# of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

import io
import struct
import zipfile
import zlib

COLL = "tests/Saxon.Tests/Functions/FunctionReference/coll/"
TIME = (2024, 5, 6, 7, 8, 10)


class Unseekable(io.RawIOBase):
    """A stream that can't seek, so that zipfile writes data descriptors."""

    def __init__(self):
        self.buffer = bytearray()

    def writable(self):
        return True

    def write(self, b):
        self.buffer += b
        return len(b)


def info(name, method):
    i = zipfile.ZipInfo(name, TIME)
    i.compress_type = method
    i.create_system = 3
    i.external_attr = 0o644 << 16
    return i


def inner_zip():
    # Deflated entries with data descriptors, so the reader needs the central directory of
    # the temporary copy it reads the entry into.
    out = Unseekable()
    with zipfile.ZipFile(out, "w") as z:
        z.writestr(info("i.xml", zipfile.ZIP_DEFLATED), "<i>" + "inner " * 40 + "</i>")
        z.writestr(info("j.txt", zipfile.ZIP_DEFLATED), "inner text\n")
    return bytes(out.buffer)


def nested():
    buf = io.BytesIO()
    with zipfile.ZipFile(buf, "w") as z:
        z.writestr(info("readme.txt", zipfile.ZIP_STORED), "outer\n")
        z.writestr(info("inner.zip", zipfile.ZIP_DEFLATED), inner_zip())
        z.writestr(info("stored.zip", zipfile.ZIP_STORED), inner_zip())
    return buf.getvalue()


def dos(t):
    y, mo, d, h, mi, s = t
    return ((h << 11) | (mi << 5) | (s // 2)), (((y - 1980) << 9) | (mo << 5) | d)


def zip64():
    # A ZIP64 central directory: the first entry (deflated, with a data descriptor) has its
    # sizes and offset only in the central header's ZIP64 field, and the end record points to
    # the ZIP64 end record.
    dtime, ddate = dos(TIME)
    x = ("<x>" + "zip64 " * 30 + "</x>").encode()
    xc = zlib.compressobj(9, zlib.DEFLATED, -15)
    xd = xc.compress(x) + xc.flush()
    y = b"stored after\n"
    out = bytearray()
    off_x = len(out)
    out += struct.pack("<IHHHHHIIIHH", 0x04034B50, 20, 8, 8, dtime, ddate, 0, 0, 0, 5, 0) + b"x.xml"
    out += xd
    out += struct.pack("<IIII", 0x08074B50, zlib.crc32(x), len(xd), len(x))
    off_y = len(out)
    out += struct.pack("<IHHHHHIIIHH", 0x04034B50, 10, 0, 0, dtime, ddate, zlib.crc32(y), len(y), len(y), 5, 0) + b"y.txt"
    out += y
    cd = len(out)
    z64extra = struct.pack("<HHQQQ", 1, 24, len(x), len(xd), off_x)
    out += struct.pack("<IHHHHHHIIIHHHHHII", 0x02014B50, 0x031E, 45, 8, 8, dtime, ddate, zlib.crc32(x),
                       0xFFFFFFFF, 0xFFFFFFFF, 5, len(z64extra), 0, 0, 0, 0o644 << 16, 0xFFFFFFFF)
    out += b"x.xml" + z64extra
    out += struct.pack("<IHHHHHHIIIHHHHHII", 0x02014B50, 0x031E, 10, 0, 0, dtime, ddate, zlib.crc32(y),
                       len(y), len(y), 5, 0, 0, 0, 0, 0o644 << 16, off_y)
    out += b"y.txt"
    cd_size = len(out) - cd
    end64 = len(out)
    out += struct.pack("<IQHHIIQQQQ", 0x06064B50, 44, 45, 45, 0, 0, 2, 2, cd_size, cd)
    out += struct.pack("<IIQI", 0x07064B50, 0, end64, 1)
    out += struct.pack("<IHHHHIIH", 0x06054B50, 0, 0, 0xFFFF, 0xFFFF, 0xFFFFFFFF, 0xFFFFFFFF, 0)
    return bytes(out)


def bad(method):
    # One good entry, then one whose CRC is wrong, then another good one.
    buf = io.BytesIO()
    with zipfile.ZipFile(buf, "w") as z:
        z.writestr(info("ok.txt", method), "fine\n")
        z.writestr(info("bad.txt", method), "corrupted\n")
        z.writestr(info("after.txt", method), "after\n")
    data = bytearray(buf.getvalue())
    at = data.index(b"bad.txt") - 30
    data[at + 14:at + 18] = struct.pack("<I", 0x12345678)
    return bytes(data)


for name, data in [("n.zip", nested()), ("z64.zip", zip64()), ("badcrc.zip", bad(zipfile.ZIP_STORED)),
                   ("badcrcd.zip", bad(zipfile.ZIP_DEFLATED))]:
    with open(COLL + name, "wb") as f:
        f.write(data)
