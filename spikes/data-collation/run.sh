#!/usr/bin/env bash
# Spike: rebuilds the tables and checks the engine against each system. Needs JDK 21, .NET 10+,
# gcc with libicu-dev (ICU 74 was used), glibc locales (locales-all), Go, Python 3, and the
# Unicode files named below (UCA 15.1 allkeys.txt, CollationTest_*_SHORT.txt, PropList.txt).
# Usage: run.sh <work dir> <folder with allkeys.txt, PropList-15.1.txt and CollationTest_*_SHORT.txt>
set -euo pipefail
HERE=$(cd "$(dirname "$0")" && pwd); W=$1; U=$2; mkdir -p "$W"/{tables/jdk,tables/icu,tables/glibc,tables/go,tables/uca,tables/unicode}
cp "$HERE"/tables/unicode/ucd-norm.txt "$W"/tables/unicode/
ENGINE="dotnet $HERE/engine/bin/Release/net10.0/DataCollation.dll"
dotnet build -c Release "$HERE/engine" >/dev/null
# Corpus: PR 268's strings, the review's probes, random strings (run once; corpus.txt is committed)
CORPUS=$HERE/corpus/corpus.txt
python3 -I -c "
import re,sys
out=open(sys.argv[2],'w',encoding='utf-8')
for l in open(sys.argv[1],encoding='ascii'):
    s=re.sub(r'\\\\u([0-9A-F]{4})',lambda m: chr(int(m.group(1),16)),l.rstrip('\n')).encode('utf-16','surrogatepass').decode('utf-16','surrogatepass')
    if '\x00' in s or any(0xD800<=ord(c)<=0xDFFF for c in s): continue
    out.write(s+'\n')" "$CORPUS" "$W/corpus-utf8.txt"
# 1. JDK
(cd "$HERE/exporters/jdk" && java --add-opens java.base/java.text=ALL-UNNAMED ExportJdk.java "$W/tables/jdk" && java RulesMap.java "$W/tables/jdk/jdk-locales.tsv" > "$W/tables/jdk/jdk-rules.tsv" && javac -d "$W" OracleJdk.java)
MODES=""; for l in $(awk -F'\t' 'NR>1 && !seen[$2]++ {print $1}' "$W/tables/jdk/jdk-locales.tsv"); do for m in 2:0 0:0 1:0 3:0 2:1 3:1 1:2 3:2; do MODES="$MODES $l:$m"; done; done
java -cp "$W" OracleJdk "$CORPUS" "$W/jdk-oracle.txt" $MODES
$ENGINE jdk "$W/tables/jdk" "$CORPUS" "$W/jdk-oracle.txt" | grep -E "TOTAL"
$ENGINE ref268 "$W/tables/jdk" "$HERE/../../tests/Saxon.Tests/JavaText/JavaTextReference.inputs.txt" "$HERE/../../tests/Saxon.Tests/JavaText/JavaTextReference.expected.txt" "$HERE/tables/jdk/ref268-locales.tsv" | tail -1
# 2. DUCET
python3 -I "$HERE/exporters/ducet/make-ducet.py" "$U/allkeys.txt" "$U/PropList-15.1.txt" "$W/tables/uca/ducet-15.1.txt"
$ENGINE uca-conformance "$W/tables/uca/ducet-15.1.txt" "$U/CollationTest_NON_IGNORABLE_SHORT.txt" non-ignorable
$ENGINE uca-conformance "$W/tables/uca/ducet-15.1.txt" "$U/CollationTest_SHIFTED_SHORT.txt" shifted
# 3. ICU
gcc -O2 -o "$W/export_icu" "$HERE/exporters/icu/export_icu.c" $(pkg-config --cflags --libs icu-i18n icu-uc)
gcc -O2 -o "$W/oracle_icu" "$HERE/exporters/icu/oracle_icu.c" $(pkg-config --cflags --libs icu-i18n icu-uc)
ICU="root de de-u-co-phonebk sv da fr-CA es-u-co-trad cs hu tr th ja ko zh vi ar ru"
for l in $ICU; do "$W/export_icu" $l "$W/tables/icu/icu-$l.txt"; done
"$W/oracle_icu" "$CORPUS" "$W/icu-oracle.txt" $(for l in $ICU; do for m in 3:n 1:n 2:n 4:s 3:s 5:n; do echo -n "$l:$m "; done; done)
$ENGINE icu "$W/tables/icu" "$CORPUS" "$W/icu-oracle.txt" | grep TOTAL
# 4. glibc
gcc -O2 -o "$W/export_glibc" "$HERE/exporters/glibc/export_glibc.c"; gcc -O2 -o "$W/oracle_glibc" "$HERE/exporters/glibc/oracle_glibc.c"
GL="en_US de_DE sv_SE da_DK cs_CZ hu_HU es_ES fr_CA pl_PL tr_TR th_TH ja_JP ko_KR zh_CN vi_VN ru_RU ar_SA"
for l in $GL; do python3 -I "$HERE/exporters/glibc/contractions.py" $l > "$W/c-$l.txt"; "$W/export_glibc" $l.UTF-8 "$W/c-$l.txt" "$W/tables/glibc/glibc-$l.txt"; done
"$W/oracle_glibc" "$W/corpus-utf8.txt" "$W/glibc-oracle.txt" $(for l in $GL; do echo -n "$l.UTF-8 "; done)
$ENGINE glibc "$W/tables/glibc" "$W/corpus-utf8.txt" "$W/glibc-oracle.txt" | grep TOTAL
# 5. Go
GO="und de sv da fr-CA es cs hu tr th ja ko zh vi ar ru"
(cd "$HERE/exporters/go" && go build -o "$W/goexport" .)
for l in $GO; do "$W/goexport" export $l "$W/tables/go/go-$l.txt"; done
"$W/goexport" oracle "$W/corpus-utf8.txt" "$W/go-oracle.txt" $GO
$ENGINE check "$W/tables/go/go-" "$W/corpus-utf8.txt" "$W/go-oracle.txt" 3 nfd | grep TOTAL
