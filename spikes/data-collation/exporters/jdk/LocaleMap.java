// Spike: which exported table each of the reference inputs' locales resolves to in the JDK.
import java.text.*; import java.util.*; import java.nio.file.*;
public class LocaleMap { public static void main(String[] a) throws Exception {
  Map<String,String> byRules=new HashMap<>();
  for(String l:Files.readAllLines(Path.of(a[0]))){ if(l.startsWith("#")) continue; String[] p=l.split("\t"); Locale loc=p[0].equals("und")?Locale.ROOT:Locale.forLanguageTag(p[0]); byRules.putIfAbsent(((RuleBasedCollator)Collator.getInstance(loc)).getRules(),p[1]); }
  for(String l:Files.readAllLines(Path.of(a[1]))){ if(!l.startsWith("l ")) continue; String[] p=l.substring(2).split(" ");
    @SuppressWarnings("deprecation") Locale loc=new Locale(p[0].equals("-")?"":p[0],p[1].equals("-")?"":p[1]);
    RuleBasedCollator c=(RuleBasedCollator)Collator.getInstance(loc); System.out.println(p[0]+" "+p[1]+"\t"+byRules.get(c.getRules())+"\t"+c.getStrength()+"\t"+c.getDecomposition()); }
}}
