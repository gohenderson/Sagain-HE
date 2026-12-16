// Spike: dumps what java.text.RuleBasedCollator computes, as data. It runs the JDK's own
// collators and records, for every code point and every contraction, the collation elements the
// public CollationElementIterator returns. Reflection is used only to list the contraction
// strings and read two flags; no JDK code is copied.
import java.io.*; import java.lang.reflect.*; import java.nio.charset.StandardCharsets; import java.nio.file.*;
import java.security.MessageDigest; import java.text.*; import java.util.*;

public class ExportJdk {
  static Object tables(RuleBasedCollator c) throws Exception { Field f=RuleBasedCollator.class.getDeclaredField("tables"); f.setAccessible(true); return f.get(c); }
  static Object field(Object o,String n) throws Exception { Field f=o.getClass().getDeclaredField(n); f.setAccessible(true); return f.get(o); }
  static int[] ces(RuleBasedCollator c, String s){ CollationElementIterator it=c.getCollationElementIterator(s); int[] buf=new int[16]; int n=0,o; while((o=it.next())!=CollationElementIterator.NULLORDER){ if(n==buf.length) buf=Arrays.copyOf(buf,n*2); buf[n++]=o;} return Arrays.copyOf(buf,n); }
  static String fmt(int[] ce){ if(ce.length==0) return "[.FFFF.FF.FF]"; /* the JDK gives this character -1, its own end marker */ StringBuilder sb=new StringBuilder(); for(int o:ce) sb.append(String.format("[.%04X.%02X.%02X]",o>>>16,(o>>8)&0xff,o&0xff)); return sb.toString(); }
  static String key(String s){ StringBuilder sb=new StringBuilder(); s.codePoints().forEach(cp->{ if(sb.length()>0) sb.append(' '); sb.append(String.format("%04X",cp));}); return sb.toString(); }
  static boolean unmapped(int cp,int[] ce){ String s=new String(Character.toChars(cp)); if(ce.length!=1+s.length()||ce[0]!=0x7fff0000) return false; for(int i=0;i<s.length();i++) if(ce[i+1]!=(s.charAt(i)<<16)) return false; return true; }

  public static void main(String[] a) throws Exception {
    Path out=Path.of(a[0]); Files.createDirectories(out);
    Map<String,String> ruleToName=new LinkedHashMap<>(); Map<String,List<String>> members=new TreeMap<>();
    Locale[] locs=Collator.getAvailableLocales(); Arrays.sort(locs,Comparator.comparing(Locale::toString));
    List<Locale> all=new ArrayList<>(List.of(locs)); if(!all.contains(Locale.ROOT)) all.add(0,Locale.ROOT);
    StringBuilder index=new StringBuilder("# locale\ttable\tstrength\tdecomposition\n");
    for(Locale l:all){
      RuleBasedCollator c=(RuleBasedCollator)Collator.getInstance(l);
      String rules=c.getRules();
      String name=ruleToName.get(rules);
      if(name==null){ name=l.toString().isEmpty()?"root":l.toString(); ruleToName.put(rules,name); export(c,out.resolve("jdk-"+name+".txt"),name); }
      index.append(l.toLanguageTag()).append('\t').append(name).append('\t').append(c.getStrength()).append('\t').append(c.getDecomposition()).append('\n');
    }
    Files.writeString(out.resolve("jdk-locales.tsv"),index);
  }

  static void export(RuleBasedCollator c, Path file, String name) throws Exception {
    c.setDecomposition(Collator.NO_DECOMPOSITION);
    Object t=tables(c);
    boolean french=(Boolean)field(t,"frenchSec"), swap=(Boolean)field(t,"seAsianSwapping");
    StringBuilder sb=new StringBuilder();
    sb.append("@format sagain-collation 0\n@source OpenJDK ").append(System.getProperty("java.runtime.version")).append(" java.text.RuleBasedCollator ").append(name).append('\n');
    int ms=(Short)field(t,"maxSecOrder"), mt=(Short)field(t,"maxTerOrder");
    sb.append("@levels 3\n@widths 16 8 8\n@unmapped jdk\n@compare jdk\n@mask jdk\n").append(String.format("@key jdk %X %X\n",ms+1,mt+1));
    if(french) sb.append("@backwards 2\n");
    TreeSet<Integer> pre=new TreeSet<>(), next=new TreeSet<>();
    if(swap){ // which characters are moved after the next one, and before which, found by asking the collator
      int[] base=ces(c,"\u0e01");
      for(int cp=0;cp<0x10000;cp++){ String s=String.valueOf((char)cp); int[] x=ces(c,s); int[] both=ces(c,s+"\u0e01"); if(Arrays.equals(both,concat(base,x))&&!Arrays.equals(both,concat(x,base))) pre.add(cp); }
      int p0=pre.first(); int[] pv=ces(c,String.valueOf((char)p0));
      for(int cp=0;cp<0x10000;cp++){ if(Character.isSurrogate((char)cp)) continue; String s=String.valueOf((char)cp); int[] x=ces(c,s); int[] both=ces(c,(char)p0+s); if(Arrays.equals(both,concat(x,pv))&&!Arrays.equals(both,concat(pv,x))) next.add(cp); }
      sb.append("@reorder-prevowels ").append(ranges(pre)).append(" ; ").append(ranges(next)).append('\n');
    }
    // contractions: the strings the JDK's contraction table lists
    TreeSet<String> contr=new TreeSet<>(Comparator.comparing(ExportJdk::key));
    for(Object v:(Vector<?>)field(t,"contractTable")) for(Object ep:(Vector<?>)v){ if((Boolean)field(ep,"fwd")) { String s=(String)field(ep,"entryName"); if(s.codePointCount(0,s.length())>1) contr.add(s);} }
    int mapped=0;
    for(int cp=0;cp<=0x10FFFF;cp++){ String s=new String(Character.toChars(cp)); int[] ce=ces(c,s); if(unmapped(cp,ce)) continue; sb.append(key(s)).append(" ; ").append(fmt(ce)).append('\n'); mapped++; }
    for(String s:contr){ sb.append(key(s)).append(" ; ").append(fmt(ces(c,s))).append('\n'); }
    sb.insert(0,"# "+mapped+" code points, "+contr.size()+" contractions\n");
    Files.writeString(file,sb,StandardCharsets.UTF_8);
    System.err.println(name+": "+mapped+" mapped, "+contr.size()+" contractions, french="+french+" swap="+swap+(swap?" prevowels="+ranges(pre)+" ; "+ranges(next):""));
  }
  static int[] concat(int[] a,int[] b){ int[] r=Arrays.copyOf(a,a.length+b.length); System.arraycopy(b,0,r,a.length,b.length); return r; }
  static String ranges(SortedSet<Integer> s){ StringBuilder sb=new StringBuilder(); Integer st=null,pr=null; for(int x:s){ if(pr!=null&&x==pr+1){pr=x;continue;} if(st!=null) sb.append(sb.length()>0?" ":"").append(st.equals(pr)?String.format("%04X",st):String.format("%04X..%04X",st,pr)); st=x;pr=x;} if(st!=null) sb.append(sb.length()>0?" ":"").append(st.equals(pr)?String.format("%04X",st):String.format("%04X..%04X",st,pr)); return sb.toString(); }
}
