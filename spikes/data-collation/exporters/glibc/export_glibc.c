// Spike: dumps what a glibc locale's strxfrm gives each code point and each multi-character
// collating element, as data. Each level's weight bytes become one element per byte
// (element k holds byte k of each level), so comparing level by level is comparing strxfrm.
#define _GNU_SOURCE
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <locale.h>
#include <gnu/libc-version.h>
static int utf8(unsigned cp, char *o) {
    if (cp < 0x80) { o[0] = cp; return 1; }
    if (cp < 0x800) { o[0] = 0xC0 | cp >> 6; o[1] = 0x80 | (cp & 63); return 2; }
    if (cp < 0x10000) { o[0] = 0xE0 | cp >> 12; o[1] = 0x80 | (cp >> 6 & 63); o[2] = 0x80 | (cp & 63); return 3; }
    o[0] = 0xF0 | cp >> 18; o[1] = 0x80 | (cp >> 12 & 63); o[2] = 0x80 | (cp >> 6 & 63); o[3] = 0x80 | (cp & 63); return 4;
}
// The level-2 weight bytes of s (between the first and second 0x01).
static size_t l2(const char *s, unsigned char *o) {
    unsigned char x[8192]; size_t n = strxfrm((char *)x, s, sizeof x), i = 0, m = 0;
    while (i < n && x[i] != 1) i++;
    for (i++; i < n && x[i] != 1; i++) o[m++] = x[i];
    return m;
}
// Whether c's level-2 weights go backward: next to a mark known to go backward, its weights
// come after the mark's instead of before.
static int backward2(unsigned cp) {
    char s[16], t[16]; int n = utf8(cp, s); s[n] = 0;
    unsigned char a[256], b[256], ab[512];
    size_t la = l2(s, a);
    if (la == 0) { // no weight of its own: does it keep a run of backward marks going?
        char st[32]; int k = utf8(0x301, st); k += utf8(cp, st + k); k += utf8(0x327, st + k); st[k] = 0;
        unsigned char r[512], m1[64], m2[64]; size_t lr = l2(st, r);
        char t1[8], t2[8]; int a1 = utf8(0x301, t1); t1[a1] = 0; int a2 = utf8(0x327, t2); t2[a2] = 0;
        size_t l1 = l2(t1, m1), l2b = l2(t2, m2);
        return lr == l1 + l2b && !memcmp(r, m2, l2b) && !memcmp(r + l2b, m1, l1);
    }
    const unsigned refs[2] = {0x301, 0x327};
    for (int r = 0; r < 2; r++) {
        int m = utf8(refs[r], t); t[m] = 0; size_t lb = l2(t, b);
        if (lb == la && !memcmp(a, b, la)) continue;
        char st[32]; strcpy(st, s); strcat(st, t);
        size_t lab = l2(st, ab);
        if (lab == la + lb && !memcmp(ab, b, lb) && !memcmp(ab + lb, a, la)) return 1;
        return 0;
    }
    return 0;
}
// glibc's weights are byte strings in a UTF-8-like code, so each decodes to one number that
// sorts as its bytes do.
static size_t weights(const unsigned char *p, size_t n, unsigned *w) {
    size_t m = 0;
    for (size_t i = 0; i < n;) {
        int len = p[i] < 0xC0 ? 1 : p[i] < 0xE0 ? 2 : p[i] < 0xF0 ? 3 : 4;
        unsigned v = 0; for (int k = 0; k < len && i + k < n; k++) v = v << 8 | p[i + k];
        w[m++] = v; i += len;
    }
    return m;
}
static void line(FILE *f, const char *s, const char *keyhex) {
    unsigned char x[8192]; size_t n = strxfrm((char *)x, s, sizeof x);
    const unsigned char *lv[4]; size_t ln[4]; size_t i = 0;
    for (int L = 0; L < 3; L++) { lv[L] = x + i; size_t st = i; while (i < n && x[i] != 1) i++; ln[L] = i - st; if (i < n) i++; }
    lv[3] = x + i; ln[3] = n - i;
    unsigned w[4][512]; size_t wn[4];
    for (int L = 0; L < 3; L++) wn[L] = weights(lv[L], ln[L], w[L]);
    // Level 4 ("position") is a count byte, then that element's weights; a character can be
    // several elements (Hangul syllables are three). Split it at the count bytes.
    unsigned w4[64][64]; size_t w4n[64]; size_t ne = 0;
    for (size_t k = 0; k < ln[3];) {
        k++; w4n[ne] = 0; // the count (1 here)
        while (k < ln[3] && lv[3][k] != 1) { size_t len = lv[3][k] < 0xC0 ? 1 : lv[3][k] < 0xE0 ? 2 : lv[3][k] < 0xF0 ? 3 : 4; weights(lv[3] + k, len, &w4[ne][w4n[ne]++]); k += len; }
        ne++;
    }
    // Elements: element e gets level-4 weights w4[e]; levels 1-3 go on the first element's
    // elements (they need no element boundaries).
    fprintf(f, "%s ;", keyhex);
    size_t used[3] = {0, 0, 0}; int any = 0;
    for (size_t e = 0; e < (ne ? ne : 1); e++) {
        size_t m = ne ? w4n[e] : 0;
        if (e == 0) for (int L = 0; L < 3; L++) if (wn[L] > m) m = wn[L];
        if (m == 0) m = 1;
        for (size_t k = 0; k < m; k++) {
            unsigned a1 = e == 0 && used[0] < wn[0] ? w[0][used[0]++] : 0, a2 = e == 0 && used[1] < wn[1] ? w[1][used[1]++] : 0, a3 = e == 0 && used[2] < wn[2] ? w[2][used[2]++] : 0;
            unsigned a4 = ne && k < w4n[e] ? w4[e][k] : 0;
            fprintf(f, " [%c%X.%X.%X.%X]", e > 0 && k == 0 ? '+' : '.', a1, a2, a3, a4); any = 1;
        }
    }
    (void)any;
    fputc('\n', f);
}
int main(int argc, char **argv) {
    // export_glibc <locale> <contractions file> <out>
    if (!setlocale(LC_COLLATE, argv[1])) { fprintf(stderr, "no locale %s\n", argv[1]); return 1; }
    FILE *f = fopen(argv[3], "w");
    fprintf(f, "@format sagain-collation 0\n@source glibc %s strxfrm, locale %s (one element per weight byte)\n@levels 4\n@unmapped explicit\n@compare levels\n@key levels\n@contractions contiguous\n@position 4\n", gnu_get_libc_version(), argv[1]);
    char s[64], k[256];
    {   // level 2 directions: the code points whose weights go backward
        int open = -1, first = 1; fprintf(f, "@backwards-chars 2");
        for (unsigned cp = 1; cp <= 0x110000; cp++) {
            int b = cp <= 0x10FFFF && !(cp >= 0xD800 && cp <= 0xDFFF) && backward2(cp) == 1;
            if (b && open < 0) open = cp;
            if (!b && open >= 0) { if (open == (int)cp - 1) fprintf(f, " %04X", open); else fprintf(f, " %04X..%04X", open, cp - 1); open = -1; first = 0; }
        }
        (void)first; fputc('\n', f);
    }
    for (unsigned cp = 1; cp <= 0x10FFFF; cp++) {
        if (cp >= 0xD800 && cp <= 0xDFFF) continue;
        int n = utf8(cp, s); s[n] = 0; sprintf(k, "%04X", cp); line(f, s, k);
    }
    FILE *c = fopen(argv[2], "r"); char buf[256]; int nc = 0;
    while (fgets(buf, sizeof buf, c)) {
        buf[strcspn(buf, "\n")] = 0; if (!buf[0]) continue;
        // code points of the UTF-8 line
        size_t kl = 0; k[0] = 0;
        for (unsigned char *p = (unsigned char *)buf; *p;) {
            unsigned cp; int len = *p < 0x80 ? 1 : *p < 0xE0 ? 2 : *p < 0xF0 ? 3 : 4;
            cp = len == 1 ? *p : len == 2 ? (*p & 31) << 6 | (p[1] & 63) : len == 3 ? (*p & 15) << 12 | (p[1] & 63) << 6 | (p[2] & 63) : (*p & 7) << 18 | (p[1] & 63) << 12 | (p[2] & 63) << 6 | (p[3] & 63);
            kl += sprintf(k + kl, kl ? " %04X" : "%04X", cp); p += len;
        }
        line(f, buf, k); nc++;
    }
    fclose(f); fprintf(stderr, "%s: %d contractions\n", argv[1], nc); return 0;
}
