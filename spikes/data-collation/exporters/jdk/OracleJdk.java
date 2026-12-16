// Spike oracle: what the JDK's own collators answer on the corpus. For each locale and mode,
// one line of compare signs (i vs i+1, i vs i+37) and one key (hex) per string.
import java.nio.charset.StandardCharsets; import java.nio.file.*; import java.text.*; import java.util.*; import java.io.*;
public class OracleJdk {
  static String unesc(String s){ StringBuilder sb=new StringBuilder(); for(int i=0;i<s.length();i++){ if(s.charAt(i)=='\\'){ sb.append((char)Integer.parseInt(s.substring(i+2,i+6),16)); i+=5;} else sb.append(s.charAt(i)); } return sb.toString(); }
  static char sign(int c){ return c<0?'<':c>0?'>':'='; }
  public static void main(String[] a) throws Exception {
    List<String> strs=new ArrayList<>(); for(String l:Files.readAllLines(Path.of(a[0]),StandardCharsets.US_ASCII)) strs.add(unesc(l));
    int n=strs.size();
    try(PrintWriter out=new PrintWriter(new BufferedWriter(new OutputStreamWriter(new FileOutputStream(a[1]),StandardCharsets.UTF_8)))){
    for(int i=2;i<a.length;i++){ String[] m=a[i].split(":"); // locale:strength:decomp
      RuleBasedCollator c=(RuleBasedCollator)Collator.getInstance(m[0].equals("root")?Locale.ROOT:Locale.forLanguageTag(m[0]));
      c.setStrength(Integer.parseInt(m[1])); c.setDecomposition(Integer.parseInt(m[2]));
      StringBuilder sb=new StringBuilder(); for(int k=0;k<n;k++) sb.append(sign(c.compare(strs.get(k),strs.get((k+1)%n)))); sb.append(' '); for(int k=0;k<n;k++) sb.append(sign(c.compare(strs.get(k),strs.get((k+37)%n))));
      out.println("mode "+a[i]); out.println(sb);
      for(int k=0;k<n;k++){ byte[] key=c.getCollationKey(strs.get(k)).toByteArray(); StringBuilder h=new StringBuilder(); for(byte b:key) h.append(String.format("%02x",b&0xff)); out.println(h);} }
    }
  }
}
