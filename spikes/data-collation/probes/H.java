import net.sf.saxon.s9api.*;
import java.nio.file.*;
import java.io.*;
public class H {
  public static void main(String[] a) throws Exception {
    Processor proc = new Processor(false);
    String text = new String(Files.readAllBytes(Paths.get(a[0])), "UTF-8");
    for (String q : text.split("\n#####\n")) {
      if (q.trim().isEmpty()) continue;
      String res;
      try {
        XQueryCompiler c = proc.newXQueryCompiler();
        c.setBaseURI(new java.net.URI("file:///tmp/"));
        XdmValue v = c.compile(q).load().evaluate();
        StringWriter sw = new StringWriter();
        Serializer s = proc.newSerializer(sw);
        s.setOutputProperty(Serializer.Property.METHOD, "adaptive");
        s.setOutputProperty(Serializer.Property.ITEM_SEPARATOR, " ~ ");
        s.serializeXdmValue(v);
        res = "OK " + sw;
      } catch (SaxonApiException e) { res = "ERR " + (e.getErrorCode()==null?"?":e.getErrorCode().getLocalName()); }
      catch (Throwable e) { res = "EXC " + e.getClass().getSimpleName()+": "+String.valueOf(e.getMessage()).split("\n")[0]; }
      System.out.println(res.replace("\n","\\n"));
    }
  }
}
