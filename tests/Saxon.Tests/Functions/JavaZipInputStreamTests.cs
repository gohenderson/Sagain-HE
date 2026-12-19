// New in the port: tests of the port's ZIP reader that FunctionReferenceTests can't make: that a
// stream that can't seek gives the same entries as the file (through a temporary copy, deleted
// afterwards), and that a collection holds one entry in memory at a time, not the whole file.
// The entries themselves are checked against the Java by FunctionReferenceTests (coll.zip*,
// coll.jar*).
//
// C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Sagain.Sxpath;

namespace Sagain.Tests.Functions;

public class JavaZipInputStreamTests
{
    private static readonly string Coll = Path.Combine(TestFiles.RepoRoot(),
        "tests", "Saxon.Tests", "Functions", "FunctionReference", "coll");

    // A stream that can't seek, as one from a network would be.
    private sealed class Unseekable(Stream inner) : Stream
    {
        public bool Disposed { get; private set; }

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        // A few bytes at a time, to show that short reads are handled.
        public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, Math.Min(count, 7));

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            Disposed = true;
            inner.Dispose();
            base.Dispose(disposing);
        }
    }

    // Every entry with all that ZipEntry would give, and its content.
    private static List<string> Entries(Sagain.Resource.JavaZipInputStream zip)
    {
        var result = new List<string>();
        for (var e = zip.GetNextEntry(); e is not null; e = zip.GetNextEntry())
        {
            // Every other entry is skipped unread, as a collection's filter does.
            var content = result.Count % 2 == 0 ? Convert.ToBase64String(zip.ReadContent()) : "(skipped)";
            result.Add(string.Join(" ", e.Name, e.Size, e.CompressedSize, e.Crc, e.Method,
                e.Extra is null ? "-" : Convert.ToBase64String(e.Extra), e.Time, content));
        }
        return result;
    }

    [Theory]
    [InlineData("z.zip")]
    [InlineData("dd.zip")]
    [InlineData("z64.zip")]
    [InlineData("n.zip")]
    public void AStreamThatCantSeekGivesTheSameEntries(string name)
    {
        var path = Path.Combine(Coll, name);
        List<string> expected;
        using (var zip = new Sagain.Resource.JavaZipInputStream(File.OpenRead(path)))
        {
            expected = Entries(zip);
        }
        Assert.NotEmpty(expected);
        var source = new Unseekable(File.OpenRead(path));
        string temporary;
        using (var zip = Sagain.Resource.JavaZipInputStream.Open(source))
        {
            // The source was copied to a temporary file and closed.
            Assert.True(source.Disposed);
            temporary = Assert.IsType<FileStream>(zip.BaseStream).Name;
            Assert.True(File.Exists(temporary));
            Assert.Equal(expected, Entries(zip));
        }
        Assert.False(File.Exists(temporary));
    }

    [Fact]
    public void AnEntryCanBeReadAsAZipFile()
    {
        // As a jar: URI naming an entry that is itself a ZIP file is read.
        using var outer = new Sagain.Resource.JavaZipInputStream(File.OpenRead(Path.Combine(Coll, "n.zip")));
        var names = new List<string>();
        for (var e = outer.GetNextEntry(); e is not null; e = outer.GetNextEntry())
        {
            if (e.Name.EndsWith(".zip", StringComparison.Ordinal))
            {
                var temp = Sagain.Resource.JavaZipInputStream.CreateTemporaryFile();
                outer.CopyContentTo(temp);
                using var inner = new Sagain.Resource.JavaZipInputStream(temp);
                names.AddRange(Entries(inner).Select(s => e.Name + "!/" + s.Substring(0, s.IndexOf(' '))));
            }
        }
        Assert.Equal(["inner.zip!/i.xml", "inner.zip!/j.txt", "stored.zip!/i.xml", "stored.zip!/j.txt"], names);
    }

#if NET
    [Fact]
    public void ACollectionReadsOneEntryAtATime()
    {
        // A 48 MB ZIP file of 4 MB entries that don't compress: reading the URIs of its entries
        // allocates far less than the file, and reading each entry little more than the entry.
        const int EntrySize = 4 << 20, Count = 12;
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "sagain-zip-test-" + Path.GetRandomFileName()));
        try
        {
            var path = Path.Combine(dir.FullName, "big.zip");
            var random = new Random(102);
            var block = new byte[EntrySize];
            using (var archive = System.IO.Compression.ZipFile.Open(path, System.IO.Compression.ZipArchiveMode.Create))
            {
                for (var i = 0; i < Count; i++)
                {
                    random.NextBytes(block);
                    using var s = archive.CreateEntry("e" + i + ".bin", System.IO.Compression.CompressionLevel.NoCompression).Open();
                    s.Write(block, 0, block.Length);
                }
            }
            Assert.True(new FileInfo(path).Length > Count * (long)EntrySize);

            var evaluator = new XPathEvaluator(new Configuration());
            evaluator.StaticContext.BaseUri = new Uri(path).AbsoluteUri;
            var uris = evaluator.CreateExpression("count(uri-collection('big.zip'))");
            var before = GC.GetAllocatedBytesForCurrentThread();
            var count = uris.EvaluateSingle(uris.CreateDynamicContext(null))!.StringValue;
            var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.Equal(Count.ToString(System.Globalization.CultureInfo.InvariantCulture), count);
            Assert.True(allocated < 8 << 20, "uri-collection() allocated " + allocated + " bytes");

            using var zip = new Sagain.Resource.JavaZipInputStream(File.OpenRead(path));
            for (var e = zip.GetNextEntry(); e is not null; e = zip.GetNextEntry())
            {
                before = GC.GetAllocatedBytesForCurrentThread();
                Assert.Equal(EntrySize, zip.ReadContent().Length);
                allocated = GC.GetAllocatedBytesForCurrentThread() - before;
                Assert.True(allocated < EntrySize + (1 << 20), e.Name + " allocated " + allocated + " bytes");
            }
        }
        finally
        {
            dir.Delete(true);
        }
    }
#endif
}
