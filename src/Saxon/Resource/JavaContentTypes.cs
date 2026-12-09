// New in the port: Java's URLConnection.guessContentTypeFromName and guessContentTypeFromStream,
// which Saxon's collections use to choose how to read a resource, with the JDK 21 table of
// file extensions (sun/net/www/content-types.properties).
// C# port copyright the Saxon-HE.NET contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Saxon.Resource;

/// <summary>
/// Guesses a resource's media type from its name or its first bytes, as Java's
/// <c>URLConnection</c> does: Saxon's collections depend on those guesses.
/// </summary>
/// <remarks>
/// The table of file extensions is the JDK 21 one (<c>content-types.properties</c>); a JDK
/// could be configured with another, which the port doesn't read. Of the content checks, the
/// test for a FlashPix image inside a Microsoft structured-storage file isn't ported: such a
/// file gives null, as any other structured-storage file does in the Java.
/// </remarks>
internal static class JavaContentTypes
{
    private static readonly Dictionary<string, string> Extensions = new(StringComparer.Ordinal)
    {
        [".saveme"] = "application/octet-stream",
        [".dump"] = "application/octet-stream",
        [".hqx"] = "application/octet-stream",
        [".arc"] = "application/octet-stream",
        [".o"] = "application/octet-stream",
        [".a"] = "application/octet-stream",
        [".bin"] = "application/octet-stream",
        [".exe"] = "application/octet-stream",
        [".z"] = "application/octet-stream",
        [".oda"] = "application/oda",
        [".pdf"] = "application/pdf",
        [".eps"] = "application/postscript",
        [".ai"] = "application/postscript",
        [".ps"] = "application/postscript",
        [".dvi"] = "application/x-dvi",
        [".hdf"] = "application/x-hdf",
        [".latex"] = "application/x-latex",
        [".nc"] = "application/x-netcdf",
        [".cdf"] = "application/x-netcdf",
        [".tex"] = "application/x-tex",
        [".texinfo"] = "application/x-texinfo",
        [".texi"] = "application/x-texinfo",
        [".t"] = "application/x-troff",
        [".tr"] = "application/x-troff",
        [".roff"] = "application/x-troff",
        [".man"] = "application/x-troff-man",
        [".me"] = "application/x-troff-me",
        [".ms"] = "application/x-troff-ms",
        [".src"] = "application/x-wais-source",
        [".wsrc"] = "application/x-wais-source",
        [".zip"] = "application/zip",
        [".bcpio"] = "application/x-bcpio",
        [".cpio"] = "application/x-cpio",
        [".gtar"] = "application/x-gtar",
        [".sh"] = "application/x-shar",
        [".shar"] = "application/x-shar",
        [".sv4cpio"] = "application/x-sv4cpio",
        [".sv4crc"] = "application/x-sv4crc",
        [".tar"] = "application/x-tar",
        [".ustar"] = "application/x-ustar",
        [".aac"] = "audio/aac",
        [".snd"] = "audio/basic",
        [".au"] = "audio/basic",
        [".flac"] = "audio/flac",
        [".m4a"] = "audio/mp4",
        [".mp2"] = "audio/mpeg",
        [".mp3"] = "audio/mpeg",
        [".oga"] = "audio/ogg",
        [".ogg"] = "audio/ogg",
        [".opus"] = "audio/ogg",
        [".spx"] = "audio/ogg",
        [".aifc"] = "audio/x-aiff",
        [".aif"] = "audio/x-aiff",
        [".aiff"] = "audio/x-aiff",
        [".wav"] = "audio/x-wav",
        [".gif"] = "image/gif",
        [".ief"] = "image/ief",
        [".jfif"] = "image/jpeg",
        [".jfif-tbnl"] = "image/jpeg",
        [".jpe"] = "image/jpeg",
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".svg"] = "image/svg+xml",
        [".svgz"] = "image/svg+xml",
        [".tif"] = "image/tiff",
        [".tiff"] = "image/tiff",
        [".fpx"] = "image/vnd.fpx",
        [".fpix"] = "image/vnd.fpx",
        [".ras"] = "image/x-cmu-rast",
        [".pnm"] = "image/x-portable-anymap",
        [".pbm"] = "image/x-portable-bitmap",
        [".pgm"] = "image/x-portable-graymap",
        [".ppm"] = "image/x-portable-pixmap",
        [".rgb"] = "image/x-rgb",
        [".xbm"] = "image/x-xbitmap",
        [".xpm"] = "image/x-xbitmap",
        [".xwd"] = "image/x-xwindowdump",
        [".png"] = "image/png",
        [".bmp"] = "image/bmp",
        [".webp"] = "image/webp",
        [".css"] = "text/css",
        [".htm"] = "text/html",
        [".html"] = "text/html",
        [".js"] = "text/javascript",
        [".text"] = "text/plain",
        [".c"] = "text/plain",
        [".cc"] = "text/plain",
        [".c++"] = "text/plain",
        [".h"] = "text/plain",
        [".pl"] = "text/plain",
        [".txt"] = "text/plain",
        [".java"] = "text/plain",
        [".el"] = "text/plain",
        [".php"] = "text/plain",
        [".adoc"] = "text/plain",
        [".py"] = "text/plain",
        [".tsv"] = "text/tab-separated-values",
        [".etx"] = "text/x-setext",
        [".csv"] = "text/csv",
        [".md"] = "text/markdown",
        [".markdown"] = "text/markdown",
        [".m4v"] = "video/mp4",
        [".mp4"] = "video/mp4",
        [".mpg"] = "video/mpeg",
        [".mpe"] = "video/mpeg",
        [".mpeg"] = "video/mpeg",
        [".ogv"] = "video/ogg",
        [".mov"] = "video/quicktime",
        [".qt"] = "video/quicktime",
        [".webm"] = "video/webm",
        [".avi"] = "application/x-troff-msvideo",
        [".movie"] = "video/x-sgi-movie",
        [".mv"] = "video/x-sgi-movie",
        [".mime"] = "message/rfc822",
        [".xml"] = "application/xml",
        [".rtf"] = "application/rtf",
        [".gz"] = "application/gzip",
        [".odp"] = "application/vnd.oasis.opendocument.presentation",
        [".ods"] = "application/vnd.oasis.opendocument.spreadsheet",
        [".odt"] = "application/vnd.oasis.opendocument.text",
        [".xls"] = "application/vnd.ms-excel",
        [".xlsx"] = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        [".pptx"] = "application/vnd.openxmlformats-officedocument.presentationml.presentation",
        [".ppt"] = "application/vnd.ms-powerpoint",
        [".7z"] = "application/x-7z-compressed",
        [".doc"] = "application/msword",
        [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        [".rar"] = "application/vnd.rar",
        [".json"] = "application/json",
        [".bz2"] = "application/bz2",
        [".jar"] = "application/java-archive",
        [".wasm"] = "application/wasm",
    };

    /// <summary>
    /// The media type for a file name or URI, by its extension, or null. (Java
    /// <c>URLConnection.guessContentTypeFromName</c>: a fragment identifier is ignored, and the
    /// extension is what follows the last dot, if no slash or question mark comes after it.)
    /// </summary>
    /// <param name="fname">The name or URI.</param>
    public static string? GuessContentTypeFromName(string fname)
    {
        if (fname is null)
        {
            throw new ArgumentNullException(nameof(fname));
        }
        var i = fname.LastIndexOf('#');
        if (i > 0)
        {
            fname = fname.Substring(0, i);
        }
        i = fname.LastIndexOf('.');
        i = Math.Max(i, fname.LastIndexOf('/'));
        i = Math.Max(i, fname.LastIndexOf('?'));
        if (i != -1 && fname[i] == '.')
        {
            return Extensions.TryGetValue(fname.Substring(i).ToLowerInvariant(), out var type) ? type : null;
        }
        return null;
    }

    /// <summary>
    /// The media type that a resource's first 16 bytes show, or null. (Java
    /// <c>URLConnection.guessContentTypeFromStream</c>.)
    /// </summary>
    /// <param name="start">The first bytes of the resource (16 are enough).</param>
    public static string? GuessContentTypeFromStream(byte[] start)
    {
        if (start is null)
        {
            throw new ArgumentNullException(nameof(start));
        }
        int C(int n) => n <= start.Length ? start[n - 1] : -1;
        int c1 = C(1), c2 = C(2), c3 = C(3), c4 = C(4), c5 = C(5), c6 = C(6), c7 = C(7), c8 = C(8);
        int c9 = C(9), c10 = C(10), c11 = C(11), c12 = C(12), c13 = C(13), c14 = C(14), c15 = C(15), c16 = C(16);

        if (c1 == 0xCA && c2 == 0xFE && c3 == 0xBA && c4 == 0xBE)
        {
            return "application/java-vm";
        }
        if (c1 == 0xAC && c2 == 0xED)
        {
            // next two bytes are version number, currently 0x00 0x05
            return "application/x-java-serialized-object";
        }
        if (c1 == '<')
        {
            if (c2 == '!'
                || (c2 == 'h' && ((c3 == 't' && c4 == 'm' && c5 == 'l') || (c3 == 'e' && c4 == 'a' && c5 == 'd')))
                || (c2 == 'b' && c3 == 'o' && c4 == 'd' && c5 == 'y')
                || (c2 == 'H' && ((c3 == 'T' && c4 == 'M' && c5 == 'L') || (c3 == 'E' && c4 == 'A' && c5 == 'D')))
                || (c2 == 'B' && c3 == 'O' && c4 == 'D' && c5 == 'Y'))
            {
                return "text/html";
            }
            if (c2 == '?' && c3 == 'x' && c4 == 'm' && c5 == 'l' && c6 == ' ')
            {
                return "application/xml";
            }
        }
        // UTF-8, with a byte order mark
        if (c1 == 0xEF && c2 == 0xBB && c3 == 0xBF && c4 == '<' && c5 == '?' && c6 == 'x')
        {
            return "application/xml";
        }
        // big- and little-endian UTF-16, with a byte order mark
        if (c1 == 0xFE && c2 == 0xFF && c3 == 0 && c4 == '<' && c5 == 0 && c6 == '?' && c7 == 0 && c8 == 'x')
        {
            return "application/xml";
        }
        if (c1 == 0xFF && c2 == 0xFE && c3 == '<' && c4 == 0 && c5 == '?' && c6 == 0 && c7 == 'x' && c8 == 0)
        {
            return "application/xml";
        }
        // big- and little-endian UTF-32, with a byte order mark
        if (c1 == 0x00 && c2 == 0x00 && c3 == 0xFE && c4 == 0xFF
            && c5 == 0 && c6 == 0 && c7 == 0 && c8 == '<' && c9 == 0 && c10 == 0 && c11 == 0 && c12 == '?'
            && c13 == 0 && c14 == 0 && c15 == 0 && c16 == 'x')
        {
            return "application/xml";
        }
        if (c1 == 0xFF && c2 == 0xFE && c3 == 0x00 && c4 == 0x00
            && c5 == '<' && c6 == 0 && c7 == 0 && c8 == 0 && c9 == '?' && c10 == 0 && c11 == 0 && c12 == 0
            && c13 == 'x' && c14 == 0 && c15 == 0 && c16 == 0)
        {
            return "application/xml";
        }
        if (c1 == 'G' && c2 == 'I' && c3 == 'F' && c4 == '8')
        {
            return "image/gif";
        }
        if (c1 == '#' && c2 == 'd' && c3 == 'e' && c4 == 'f')
        {
            return "image/x-bitmap";
        }
        if (c1 == '!' && c2 == ' ' && c3 == 'X' && c4 == 'P' && c5 == 'M' && c6 == '2')
        {
            return "image/x-pixmap";
        }
        if (c1 == 137 && c2 == 80 && c3 == 78 && c4 == 71 && c5 == 13 && c6 == 10 && c7 == 26 && c8 == 10)
        {
            return "image/png";
        }
        if (c1 == 0xFF && c2 == 0xD8 && c3 == 0xFF)
        {
            if (c4 == 0xE0 || c4 == 0xEE)
            {
                return "image/jpeg";
            }
            if (c4 == 0xE1 && c7 == 'E' && c8 == 'x' && c9 == 'i' && c10 == 'f' && c11 == 0)
            {
                return "image/jpeg";
            }
        }
        if ((c1 == 0x49 && c2 == 0x49 && c3 == 0x2A && c4 == 0x00) || (c1 == 0x4D && c2 == 0x4D && c3 == 0x00 && c4 == 0x2A))
        {
            return "image/tiff";
        }
        // (A Microsoft structured-storage file might be a FlashPix image: that test isn't ported.)
        if (c1 == 0x2E && c2 == 0x73 && c3 == 0x6E && c4 == 0x64)
        {
            return "audio/basic"; // .au format, big-endian
        }
        if (c1 == 0x64 && c2 == 0x6E && c3 == 0x73 && c4 == 0x2E)
        {
            return "audio/basic"; // .au format, little-endian
        }
        if (c1 == 'R' && c2 == 'I' && c3 == 'F' && c4 == 'F')
        {
            return "audio/x-wav";
        }
        return null;
    }
}
