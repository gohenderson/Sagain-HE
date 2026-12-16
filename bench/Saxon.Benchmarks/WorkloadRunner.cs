// New in the port: runs one benchmark workload (bench/README.md). Not part of Saxon.
// Copyright (c) the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.


namespace Sagain.Benchmarks;

/// <summary>
/// Runs one workload through the API (<c>Sagain.Api</c> here, <c>Saxon.Api</c> in SaxonCS),
/// doing what bench/java/SaxonBench.java does
/// through s9api: <see cref="Setup"/> compiles and builds the input (not timed), and
/// <see cref="Run"/> is the timed part. It keeps to the API that SaxonCS-HE shares with the port
/// (property setters, <c>Processor.NewSerializer</c>), so bench/engines/SaxonCS uses it as it is.
/// </summary>
public sealed class WorkloadRunner(Workload workload)
{
    private readonly Processor _processor = new(false);
    private string _source = "";
    private byte[] _input = [];
    private XdmNode? _document;
    private XPathExecutable? _xpath;
    private XQueryExecutable? _xquery;
    private XsltExecutable? _xslt;

    /// <summary>The engine, for the results: the API's assembly and its version.</summary>
    public static string Engine
    {
        get
        {
            var name = typeof(Processor).Assembly.GetName();
            return name.Name + " " + name.Version;
        }
    }

    /// <summary>Runs a query with no context item, serializing its result to a stream.</summary>
    /// <param name="query">The query.</param>
    /// <param name="output">The stream.</param>
    public static void RunQuery(string query, Stream output)
    {
        var processor = new Processor(false);
        processor.NewXQueryCompiler().Compile(query).Load().Run(processor.NewSerializer(output));
    }

    /// <summary>The workload.</summary>
    public Workload Workload => workload;

    /// <summary>Reads the input and compiles the query, expression or stylesheet.</summary>
    public void Setup()
    {
        if (workload.File != null)
        {
            _source = File.ReadAllText(Path.Combine(Workload.Folder, workload.File));
        }
        if (workload.Input != null)
        {
            _input = Inputs.Bytes(workload.Input);
            if (workload.Kind != "parse")
            {
                _document = Build();
            }
        }
        switch (workload.Kind)
        {
            case "xpath":
                _xpath = _processor.NewXPathCompiler().Compile(_source);
                break;
            case "xquery":
                _xquery = _processor.NewXQueryCompiler().Compile(_source);
                break;
            case "xslt":
                _xslt = CompileXslt();
                break;
        }
    }

    /// <summary>Runs the workload once, writing any result to <paramref name="output"/>.</summary>
    public void Run(Stream output)
    {
        switch (workload.Kind)
        {
            case "parse":
                Build();
                break;
            case "xpath":
                var selector = _xpath!.Load();
                selector.ContextItem = _document;
                _processor.NewSerializer(output).SerializeXdmValue(selector.Evaluate());
                break;
            case "xquery":
                var evaluator = _xquery!.Load();
                if (_document != null)
                {
                    evaluator.ContextItem = _document;
                }
                evaluator.Run(_processor.NewSerializer(output));
                break;
            case "xslt":
                var transformer = _xslt!.Load30();
                transformer.GlobalContextItem = _document;
                transformer.ApplyTemplates(_document!, _processor.NewSerializer(output));
                break;
            case "compile-xquery":
                _processor.NewXQueryCompiler().Compile(_source);
                break;
            case "compile-xslt":
                CompileXslt();
                break;
            default:
                throw new InvalidOperationException($"Unknown kind {workload.Kind}");
        }
    }

    private XdmNode Build() => _processor.NewDocumentBuilder().Build(new MemoryStream(_input, writable: false));

    private XsltExecutable CompileXslt()
    {
        var compiler = _processor.NewXsltCompiler();
        var path = Path.Combine(Workload.Folder, workload.File!);
        return compiler.Compile(new MemoryStream(File.ReadAllBytes(path)), new Uri(path));
    }
}
