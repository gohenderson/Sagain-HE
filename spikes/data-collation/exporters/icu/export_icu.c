// Spike: dumps what ICU4C's collators compute, as data. For every code point and every
// contraction (and prefix context) ICU lists, the collation elements its public
// CollationElementIterator returns, put back into 64-bit form (primary.secondary.tertiary),
// with the case bits taken off the tertiary and the variable flag from the variable top.
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <unicode/ucol.h>
#include <unicode/ucoleitr.h>
#include <unicode/uset.h>
#include <unicode/ustring.h>
#include <unicode/uversion.h>

static uint32_t vtop;
static int ces(UCollator *c, const UChar *s, int32_t n, char *out, size_t cap) {
    UErrorCode e = U_ZERO_ERROR;
    UCollationElements *it = ucol_openElements(c, s, n, &e);
    if (U_FAILURE(e)) { fprintf(stderr, "openElements %s\n", u_errorName(e)); exit(1); }
    int32_t o, count = 0; size_t len = 0; out[0] = 0;
    uint32_t pending[64]; int np = 0;
    while ((o = ucol_next(it, &e)) != UCOL_NULLORDER) pending[np++] = (uint32_t)o;
    for (int i = 0; i < np; i++) {
        uint32_t a = pending[i], b = 0;
        if (i + 1 < np && (pending[i + 1] & 0xC0) == 0xC0) b = pending[++i];
        uint32_t p = (a & 0xFFFF0000u) | (b >> 16);
        uint32_t sec = ((a >> 8) & 0xFF) << 8 | ((b >> 8) & 0xFF);
        uint32_t ter = (a & 0xFF) << 8 | (b ? (b & 0x3F) : 0);
        // The tertiary keeps its two case bits (0xC000); the engine uses them per @case-first.
        // Variable: above the merge separator (U+FFFE, 02000000) up to the variable top.
        int variable = p > 0x02000000u && p <= vtop;
        len += snprintf(out + len, cap - len, "[%c%08X.%04X.%04X]", variable ? '*' : '.', p, sec, ter);
        count++;
    }
    ucol_closeElements(it);
    return count;
}

static void key(const UChar *s, int32_t n, char *out) {
    size_t len = 0; out[0] = 0;
    for (int32_t i = 0; i < n;) { UChar32 cp; U16_NEXT(s, i, n, cp); len += sprintf(out + len, len ? " %04X" : "%04X", cp); }
}

int main(int argc, char **argv) {
    // export_icu <locale> <out file>
    UErrorCode e = U_ZERO_ERROR;
    UCollator *c = ucol_open(argv[1], &e);
    if (U_FAILURE(e)) { fprintf(stderr, "open %s\n", u_errorName(e)); return 1; }
    FILE *f = fopen(argv[2], "w");
    vtop = ucol_getVariableTop(c, &e);
    UVersionInfo v; char vs[32]; u_getVersion(v); u_versionToString(v, vs);
    UVersionInfo uv; char uvs[32]; u_getUnicodeVersion(uv); u_versionToString(uv, uvs);
    UColAttributeValue fr = ucol_getAttribute(c, UCOL_FRENCH_COLLATION, &e);
    fprintf(f, "@format sagain-collation 0\n@source ICU4C %s (Unicode %s) ucol_open(\"%s\")\n@levels 3\n@unmapped explicit\n@compare levels\n@key levels\n@contractions discontiguous\n", vs, uvs, argv[1]);
    if (fr == UCOL_ON) fprintf(f, "@backwards 2\n");
    fprintf(f, "@variable-top %08X\n", vtop);
    UColAttributeValue cf = ucol_getAttribute(c, UCOL_CASE_FIRST, &e);
    fprintf(f, "@case-first %s\n", cf == UCOL_UPPER_FIRST ? "upper" : cf == UCOL_LOWER_FIRST ? "lower" : "off");
    {   // Script reordering: ICU's iterator gives elements before it; the sort key's first byte
        // shows where each primary lead byte goes.
        int map[256]; for (int i = 0; i < 256; i++) map[i] = -1;
        int conflicts = 0;
        UCollator *pc = ucol_safeClone(c, NULL, NULL, &e);
        ucol_setAttribute(pc, UCOL_STRENGTH, UCOL_PRIMARY, &e);
        ucol_setAttribute(pc, UCOL_ALTERNATE_HANDLING, UCOL_NON_IGNORABLE, &e);
        UChar t[4]; uint8_t sk[64];
        for (UChar32 cp = 0; cp <= 0x10FFFF; cp++) {
            if (cp >= 0xD800 && cp <= 0xDFFF) continue;
            int32_t n = 0; U16_APPEND_UNSAFE(t, n, cp);
            UCollationElements *it = ucol_openElements(c, t, n, &e); int32_t o = ucol_next(it, &e); ucol_closeElements(it);
            if (o == UCOL_NULLORDER || ((uint32_t)o >> 24) == 0) continue;
            int lead = (uint32_t)o >> 24;
            int32_t kl = ucol_getSortKey(pc, t, n, sk, sizeof sk);
            if (kl < 1) continue;
            if (map[lead] == -1) map[lead] = sk[0]; else if (map[lead] != sk[0]) conflicts++;
        }
        ucol_close(pc);
        int any = 0;
        for (int i = 0; i < 256; i++) if (map[i] >= 0 && map[i] != i) { if (!any) fprintf(f, "@reorder-leads"); any = 1; fprintf(f, " %02X>%02X", i, map[i]); }
        if (any) fprintf(f, "\n");
        if (conflicts) fprintf(stderr, "%s: %d code points disagree with their lead byte's move\n", argv[1], conflicts);
    }
    char *buf = malloc(1 << 16), *k = malloc(4096);
    UChar s[64];
    for (UChar32 cp = 0; cp <= 0x10FFFF; cp++) {
        int32_t n = 0; U16_APPEND_UNSAFE(s, n, cp);
        ces(c, s, n, buf, 1 << 16);
        key(s, n, k);
        fprintf(f, "%s ; %s\n", k, buf);
    }
    USet *contr = uset_openEmpty();
    ucol_getContractionsAndExpansions(c, contr, NULL, 1, &e);
    int32_t count = uset_getItemCount(contr), nstr = 0;
    for (int32_t i = 0; i < count; i++) {
        UChar32 a, b; int32_t len = uset_getItem(contr, i, &a, &b, s, 64, &e);
        if (len == 0) continue; // a range of single code points
        ces(c, s, len, buf, 1 << 16); key(s, len, k);
        fprintf(f, "%s ; %s\n", k, buf); nstr++;
    }
    fclose(f);
    fprintf(stderr, "%s: %d contraction or prefix strings, variable top %08X, french %d\n", argv[1], nstr, vtop, fr == UCOL_ON);
    return 0;
}
