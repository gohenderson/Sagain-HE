// New in the port: the entry point of the command line, which SaxonCS has as "saxoncs transform"
// and "saxoncs query", and the Java as the classes net.sf.saxon.Transform, net.sf.saxon.Query and
// net.sf.saxon.Gizmo.
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

namespace Sagain.Cmd;

/// <summary>Runs <c>sagain transform</c>, <c>sagain query</c> or <c>sagain gizmo</c> with the options after it.</summary>
internal static class Program
{
    private static int Main(string[] args)
    {
        var command = args.Length == 0 ? "" : args[0].ToLowerInvariant();
        var rest = args.Skip(1).ToArray();
        try
        {
            switch (command)
            {
                case "transform":
                    new Transform().DoTransform(rest);
                    return 0;
                case "query":
                    new Query().DoQuery(rest);
                    return 0;
                case "gizmo":
                    _ = new Gizmo(rest);
                    return 0;
                default:
                    Console.Error.WriteLine("Usage: sagain transform options params");
                    Console.Error.WriteLine("       sagain query options params");
                    Console.Error.WriteLine("       sagain gizmo [-s:source] [-q:script]");
                    Console.Error.WriteLine("Use -? after the command for its options");
                    return 2;
            }
        }
        catch (CommandExitException e)
        {
            return e.Code;
        }
    }
}
