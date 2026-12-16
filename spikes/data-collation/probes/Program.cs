using Saxon.Api;
Console.Error.WriteLine("CULTURE=" + System.Globalization.CultureInfo.CurrentCulture.Name + " " + (1.5).ToString());
var proc = new Processor();
var text = File.ReadAllText(args[0]);
var cases = text.Split("\n#####\n");
foreach (var q in cases) {
  if (q.Trim().Length == 0) continue;
  string res;
  try {
    var comp = proc.NewXQueryCompiler();
    comp.BaseUri = new Uri("file:///tmp/");
    var ev = comp.Compile(q).Load();
    var v = ev.Evaluate();
    var sw = new StringWriter();
    var ser = proc.NewSerializer(sw);
    ser.SetOutputProperty(Serializer.Property.Method, "adaptive");
    ser.SetOutputProperty(Serializer.Property.ItemSeparator, " ~ ");
    ser.SerializeXdmValue(v);
    res = "OK " + sw.ToString();
  } catch (SaxonApiException e) { res = "ERR " + (e.ErrorCode?.LocalName ?? "?"); }
  catch (Exception e) { res = "EXC " + e.GetType().Name + ": " + e.Message.Split('\n')[0]; }
  Console.WriteLine(res.Replace("\n","\\n"));
}
