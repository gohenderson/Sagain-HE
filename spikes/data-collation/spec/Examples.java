// Spec package: worked examples, observed from the JDK through its public API only
// (Collator.compare, CollationKey.toByteArray, CollationElementIterator.next).
import java.text.*; import java.util.*;
public class Examples {
  static String esc(String s){ StringBuilder b=new StringBuilder(); for(char c:s.toCharArray()) b.append(c>0x20&&c<0x7f&&c!='\\'?String.valueOf(c):String.format("\\u%04X",(int)c)); return b.toString(); }
  static String hex(byte[] k){ StringBuilder b=new StringBuilder(); for(int i=0;i<k.length;i+=2) b.append(i>0?" ":"").append(String.format("%02x%02x",k[i]&0xff,k[i+1]&0xff)); return b.toString(); }
  static String ces(RuleBasedCollator c,String s){ CollationElementIterator it=c.getCollationElementIterator(s); StringBuilder b=new StringBuilder(); int o,n=0; while((o=it.next())!=CollationElementIterator.NULLORDER&&n++<40) b.append(String.format("[%04X.%02X.%02X]",o>>>16,(o>>8)&0xff,o&0xff)); return b.toString(); }
  static void ex(String title,String loc,int st,int dec,String... ss) throws Exception {
    RuleBasedCollator c=(RuleBasedCollator)Collator.getInstance(loc.isEmpty()?Locale.ROOT:Locale.forLanguageTag(loc)); c.setStrength(st); c.setDecomposition(dec);
    String[] stn={"PRIMARY","SECONDARY","TERTIARY","IDENTICAL"}, decn={"NO_DECOMPOSITION","CANONICAL_DECOMPOSITION","FULL_DECOMPOSITION"};
    System.out.println("## "+title+"\nlocale="+(loc.isEmpty()?"root":loc)+" strength="+stn[st]+" decomposition="+decn[dec]);
    for(String s:ss) System.out.println("  \""+esc(s)+"\"\n    elements: "+ces(c,s)+"\n    key: "+hex(c.getCollationKey(s).toByteArray()));
    for(int i=0;i+1<ss.length;i++) for(int j=i+1;j<ss.length;j++){ int r=c.compare(ss[i],ss[j]); System.out.println("  compare(\""+esc(ss[i])+"\", \""+esc(ss[j])+"\") = "+(r<0?"<":r>0?">":"=")); }
    System.out.println();
  }
  public static void main(String[] a) throws Exception {
    System.out.println("# Worked examples, observed from OpenJDK "+System.getProperty("java.runtime.version")+" through its public API\n# Elements: [primary.secondary.tertiary] in hex as CollationElementIterator.next() returns them. Keys: CollationKey.toByteArray(), 16-bit units.\n");
    ex("E1 Letters, case and a primary difference","",2,0,"a","A","b","ab");
    ex("E2 Accent is a secondary difference; case is tertiary","",2,0,"a","á","A","áb","ab");
    ex("E3 Strength masking: the same strings at each strength","",0,0,"a","A","á");
    ex("E3b","",1,0,"a","A","á");
    ex("E3c","",3,0,"a","A","á");
    ex("E4 A completely ignorable character (U+0000) and a lone accent","",2,0,"\u0000a","a","́a","á","á̀","à́");
    ex("E5 Earliest secondary-class event wins over an earlier tertiary one","",2,0,"Ab́c","ab́́c","Ab́c","abc");
    ex("E6 An extra accent at the end counts as a secondary difference; leftover primary decides","",2,0,"a","á","ab","áb");
    ex("E7 Unmapped characters: BMP, supplementary, lone surrogate, noncharacter","",2,0,"͸","𝄞","\ud800","￿","一","丁");
    ex("E8 Contraction (Czech ch) and expansion (æ in da, ß in root)","cs",2,0,"ch","h","c","ci","ca","cz");
    ex("E8b","da",2,0,"æ","ae","ø","z");
    ex("E8c","",2,0,"ß","ss","s");
    ex("E9 French-style secondaries (the ca table, used by fr): keys and compares","fr",2,0,"cote","coté","côte","côté","é̀","è́","éaè","èaé");
    ex("E9b French mode, more than one accent on one base, and accents on different bases","fr",2,0,"á̀b","à́b","áb̀","àb́");
    ex("E10 Thai pre-vowel swap: swapped only before a consonant","th",2,0,"เก","กเ","เเก","เa","เา","กา");
    ex("E11 Characters that end the string at tertiary strength (ar U+0653, ko U+3099)","ar",2,0,"z͙ٓ都","z","zٓa","za","ٓa","");
    ex("E11b The same at PRIMARY and SECONDARY strength: an element [FFFF.FF.FF] masked to the strength","ar",0,0,"z͙ٓ都","z","zٓa","za");
    ex("E11c","ar",1,0,"z͙ٓ都","z","zٓa","za");
    ex("E11d","ko",2,0,"ば","は","゙は","a゙b");
    ex("E12 IDENTICAL strength: the normalized string breaks ties, by UTF-16 unit","",3,0,"á","á","á","á","\u0000a","a","ab\u0000","ab");
    ex("E12b IDENTICAL with CANONICAL_DECOMPOSITION: the decomposed string is compared","",3,1,"á","á","Å","Å","Å");
    ex("E13 Decomposition modes: NO vs CANONICAL vs FULL","",2,0,"á","á","ﬁ","fi","①","1","½","1⁄2");
    ex("E13b","",2,1,"á","á","ﬁ","fi","①","1");
    ex("E13c","",2,2,"á","á","ﬁ","fi","①","1","½","1⁄2");
    ex("E14 Hangul syllables decompose under CANONICAL; not under NO","ko",2,0,"가","가","각");
    ex("E14b","ko",2,1,"가","가","각");
    ex("E15 Canonical ordering of combining marks under decomposition","",2,1,"á̧","á̧","ḉ","ḉ");
    ex("E16 Punctuation and space: primary-ignorable with a secondary in root","",2,0,"a-b","ab","a b","a_b","co-op","coop","co op");
    ex("E17 Spaces and controls","",2,0,"\u0009"," "," ","a\tb","a b");
    ex("E18 Empty string against ignorables","",2,0,"","\u0000","́","ٓ");
    ex("E19 Primary difference late beats secondary difference early","",2,0,"áa","ab","áb");
    ex("E20 Completely ignorable against an accent: counts as secondary 0","hr",2,0,"ѷ̌","ѵ̌̏");
    ex("E20b","ja",2,0,"ぐ\u0000E","く\u0000゙E");
  }
}
