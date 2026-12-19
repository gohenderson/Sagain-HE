// New in the port: runs one benchmark workload on OutSmart.DAXon (bench/README.md). Not part of
// Saxon.
// Copyright (c) the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using OutSmart.DAXon.Api;

namespace Sagain.Benchmarks;

/// <summary>
/// Runs one workload through <c>OutSmart.DAXon.Api</c>, doing what the port's WorkloadRunner
/// (bench/Saxon.Benchmarks) does through <c>Sagain.Api</c>. DAXon's per-call time and memory
/// limits are turned off, as the other engines have none.
/// </summary>
public sealed class WorkloadRunner(Workload workload)
{
    private readonly Processor _processor = NewProcessor();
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
        var processor = NewProcessor();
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
                selector.SetContextItem(_document);
                _processor.NewSerializer(output).SerializeXdmValue(selector.Evaluate());
                break;
            case "xquery":
                var evaluator = _xquery!.Load();
                if (_document != null)
                {
                    evaluator.SetContextItem(_document);
                }
                evaluator.Run(_processor.NewSerializer(output));
                break;
            case "xslt":
                var transformer = _xslt!.Load30();
                transformer.SetGlobalContextItem(_document, false);
                transformer.ApplyTemplates(_document!, transformer.NewSerializer(output));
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

    private static Processor NewProcessor() => new(new ProcessorOptions { MaxMemoryBytes = null, TransformTimeout = null });

    private XdmNode Build()
    {
        var path = Path.GetFullPath(Path.Combine(Workload.Folder, "..", ".data", workload.Input + ".xml"));
        return _processor.NewDocumentBuilder().Build(new MemoryStream(_input, writable: false), new Uri(path).AbsoluteUri);
    }

    private XsltExecutable CompileXslt()
    {
        var compiler = _processor.NewXsltCompiler();
        var path = Path.Combine(Workload.Folder, workload.File!);
        return compiler.Compile(new MemoryStream(File.ReadAllBytes(path)), new Uri(path).AbsoluteUri);
    }
}
