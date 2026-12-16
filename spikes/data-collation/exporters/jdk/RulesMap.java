// Spike: SHA-256 of each exported table's rules (as UTF-16LE), so the port can find the table
// for a collator it built from the same rules.
import java.text.*; import java.util.*; import java.nio.file.*; import java.nio.charset.StandardCharsets; import java.security.MessageDigest;
public class RulesMap { public static void main(String[] a) throws Exception {
  Map<String,String> seen=new LinkedHashMap<>();
  for(String l:Files.readAllLines(Path.of(a[0]))){ if(l.startsWith("#")) continue; String[] p=l.split("\t"); Locale loc=p[0].equals("und")?Locale.ROOT:Locale.forLanguageTag(p[0]);
    String r=((RuleBasedCollator)Collator.getInstance(loc)).getRules(); byte[] h=MessageDigest.getInstance("SHA-256").digest(r.getBytes(StandardCharsets.UTF_16LE)); StringBuilder sb=new StringBuilder(); for(byte b:h) sb.append(String.format("%02x",b&0xff)); seen.putIfAbsent(sb.toString(),p[1]); }
  for(var e:seen.entrySet()) System.out.println(e.getKey()+"\t"+e.getValue());
}}
