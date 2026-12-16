// Spike oracle: what ICU4C's ucol_strcoll answers on the corpus, i vs i+1 and i vs i+37,
// for each "locale:strength:alternate" mode (strength 1-3, 4 quaternary, 5 identical;
// alternate n or s), with normalization on.
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <unicode/ucol.h>
static UChar *strs[20000]; static int32_t lens[20000]; static int n;
static int hex(char c) { return c <= '9' ? c - '0' : (c | 32) - 'a' + 10; }
int main(int argc, char **argv) {
    FILE *f = fopen(argv[1], "r"); char line[8192];
    while (fgets(line, sizeof line, f)) {
        size_t L = strlen(line); if (L && line[L - 1] == '\n') line[--L] = 0;
        UChar *u = malloc(sizeof(UChar) * (L + 1)); int32_t m = 0;
        for (size_t i = 0; i < L; i++) { if (line[i] == '\\') { u[m++] = (UChar)(hex(line[i+2])<<12 | hex(line[i+3])<<8 | hex(line[i+4])<<4 | hex(line[i+5])); i += 5; } else u[m++] = (UChar)line[i]; }
        strs[n] = u; lens[n++] = m;
    }
    FILE *out = fopen(argv[2], "w");
    for (int a = 3; a < argc; a++) {
        char loc[64]; int st; char alt; sscanf(argv[a], "%63[^:]:%d:%c", loc, &st, &alt);
        UErrorCode e = U_ZERO_ERROR; UCollator *c = ucol_open(loc, &e);
        UColAttributeValue s = st == 1 ? UCOL_PRIMARY : st == 2 ? UCOL_SECONDARY : st == 3 ? UCOL_TERTIARY : st == 4 ? UCOL_QUATERNARY : UCOL_IDENTICAL;
        ucol_setAttribute(c, UCOL_STRENGTH, s, &e);
        ucol_setAttribute(c, UCOL_ALTERNATE_HANDLING, alt == 's' ? UCOL_SHIFTED : UCOL_NON_IGNORABLE, &e);
        ucol_setAttribute(c, UCOL_NORMALIZATION_MODE, UCOL_ON, &e);
        if (U_FAILURE(e)) { fprintf(stderr, "%s %s\n", argv[a], u_errorName(e)); return 1; }
        fprintf(out, "mode %s\n", argv[a]);
        for (int off = 0; off < 2; off++) {
            for (int i = 0; i < n; i++) { int j = (i + (off ? 37 : 1)) % n; UCollationResult r = ucol_strcoll(c, strs[i], lens[i], strs[j], lens[j]); fputc(r < 0 ? '<' : r > 0 ? '>' : '=', out); }
            fputc(off ? '\n' : ' ', out);
        }
        ucol_close(c);
    }
    fclose(out); return 0;
}
