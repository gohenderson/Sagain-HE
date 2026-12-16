# Spike: strxfrm of escaped strings, levels split at 0x01, for debugging.
import ctypes, sys, re
libc=ctypes.CDLL('libc.so.6'); libc.setlocale.restype=ctypes.c_char_p
LC_COLLATE=3; libc.setlocale(LC_COLLATE, sys.argv[1].encode())
for a in sys.argv[2:]:
    s=re.sub(r'\\u([0-9A-Fa-f]{4})',lambda m: chr(int(m.group(1),16)),a).encode('utf-16','surrogatepass').decode('utf-16')
    b=s.encode(); buf=ctypes.create_string_buffer(8192); n=libc.strxfrm(buf,b,8192)
    print(a, buf.raw[:n].hex(' '))
