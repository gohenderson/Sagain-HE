// Spike oracle: glibc's strcoll on the corpus (UTF-8; strings with NUL or unpaired surrogates
// left out by the caller), i vs i+1 and i vs i+37, per locale.
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <locale.h>
static char *strs[20000]; static int n;
int main(int argc, char **argv) {
    FILE *f = fopen(argv[1], "r"); char line[16384];
    while (fgets(line, sizeof line, f)) { line[strcspn(line, "\n")] = 0; strs[n++] = strdup(line); }
    FILE *out = fopen(argv[2], "w");
    for (int a = 3; a < argc; a++) {
        if (!setlocale(LC_COLLATE, argv[a])) { fprintf(stderr, "no %s\n", argv[a]); return 1; }
        static char *xf[20000]; for (int i = 0; i < n; i++) { size_t L = strxfrm(NULL, strs[i], 0); xf[i] = malloc(L + 1); strxfrm(xf[i], strs[i], L + 1); }
        int incons = 0; for (int off = 0; off < 2; off++) for (int i = 0; i < n; i++) { int j = (i + (off ? 37 : 1)) % n; int r = strcoll(strs[i], strs[j]), x = strcmp(xf[i], xf[j]); if ((r > 0) != (x > 0) || (r < 0) != (x < 0)) incons++; }
        fprintf(stderr, "%s: strcoll and strcmp(strxfrm) disagree on %d of %d pairs\n", argv[a], incons, 2 * n);
        fprintf(out, "mode %s\n", argv[a]);
        for (int off = 0; off < 2; off++) { for (int i = 0; i < n; i++) { int r = strcoll(strs[i], strs[(i + (off ? 37 : 1)) % n]); fputc(r < 0 ? '<' : r > 0 ? '>' : '=', out); } fputc(off ? '\n' : ' ', out); }
        for (int off = 0; off < 2; off++) { for (int i = 0; i < n; i++) { int r = strcmp(xf[i], xf[(i + (off ? 37 : 1)) % n]); fputc(r < 0 ? '<' : r > 0 ? '>' : '=', out); } fputc(off ? '\n' : ' ', out); }
    }
    fclose(out); return 0;
}
