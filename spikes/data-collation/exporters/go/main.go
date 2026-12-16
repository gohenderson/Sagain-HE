// Spike: dumps what golang.org/x/text/collate computes, as data, and answers as an oracle.
// "export <tag> <out>": every code point's elements from the collator's own Weighter (reached
// with reflection, since Go keeps it unexported), and the contractions found by asking it
// which pairs and triples it takes as one. "oracle <corpus> <out> <tag>...": CompareString.
package main

import (
	"bufio"
	"fmt"
	"os"
	"reflect"
	"strings"
	"unicode/utf8"
	"unsafe"

	"golang.org/x/text/collate"
	"golang.org/x/text/language"
	"golang.org/x/text/unicode/norm"
)

type weighter struct {
	appendNext reflect.Value
	elemType   reflect.Type
	vtop       uint32
}

func open(tag string) (*collate.Collator, *weighter) {
	c := collate.New(language.MustParse(tag))
	v := reflect.ValueOf(c).Elem().FieldByName("options")
	t := v.FieldByName("t")
	t = reflect.NewAt(t.Type(), unsafe.Pointer(t.UnsafeAddr())).Elem()
	vt := v.FieldByName("variableTop")
	vt = reflect.NewAt(vt.Type(), unsafe.Pointer(vt.UnsafeAddr())).Elem()
	m := t.MethodByName("AppendNext")
	return c, &weighter{m, m.Type().In(0), uint32(vt.Uint())}
}

// elements of s, and the byte length of each call's match
func (w *weighter) elems(s []byte) ([]string, []int) {
	var out []string
	var lens []int
	for len(s) > 0 {
		r := w.appendNext.Call([]reflect.Value{reflect.MakeSlice(w.elemType, 0, 8), reflect.ValueOf(s)})
		es, n := r[0], int(r[1].Int())
		for i := 0; i < es.Len(); i++ {
			e := es.Index(i)
			p := e.MethodByName("Primary").Call(nil)[0].Int()
			sec := e.MethodByName("Secondary").Call(nil)[0].Int()
			ter := e.MethodByName("Tertiary").Call(nil)[0].Uint()
			mark := "."
			if p != 0 && uint32(p) <= w.vtop {
				mark = "*"
			}
			out = append(out, fmt.Sprintf("[%s%X.%X.%X]", mark, p, sec, ter))
		}
		if n <= 0 {
			n = 1
		}
		lens = append(lens, n)
		s = s[n:]
	}
	return out, lens
}

func key(s string) string {
	var b []string
	for _, r := range s {
		b = append(b, fmt.Sprintf("%04X", r))
	}
	return strings.Join(b, " ")
}

func main() {
	switch os.Args[1] {
	case "export":
		_, w := open(os.Args[2])
		f, _ := os.Create(os.Args[3])
		bw := bufio.NewWriter(f)
		fmt.Fprintf(bw, "@format sagain-collation 0\n@source golang.org/x/text/collate (CLDR in x/text v0.45.0) %s\n@levels 3\n@unmapped explicit\n@compare levels\n@key levels\n@contractions starter-boundary\n", os.Args[2])
		var starters []rune
		for r := rune(0); r <= 0x10FFFF; r++ {
			if r >= 0xD800 && r <= 0xDFFF {
				continue
			}
			s := string(r)
			es, _ := w.elems([]byte(s))
			fmt.Fprintf(bw, "%s ; %s\n", key(s), strings.Join(es, ""))
			if r < 0x250 || (r >= 0x300 && r < 0x370 && false) || (r >= 0x370 && r < 0x530) || (r >= 0x590 && r < 0x700) || (r >= 0xE00 && r < 0xF00) || (r >= 0x3040 && r < 0x3100) {
				starters = append(starters, r)
			}
		}
		// contractions: pairs the weighter takes in one match, then triples extending them
		found := map[string]bool{}
		var pairs []string
		seconds := append([]rune{}, starters...)
		for r := rune(0x300); r < 0x370; r++ {
			seconds = append(seconds, r)
		}
		for _, a := range starters {
			for _, b := range seconds {
				s := string(a) + string(b)
				if _, lens := w.elems([]byte(s)); lens[0] == len(s) {
					found[s] = true
					pairs = append(pairs, s)
				}
			}
		}
		for _, p := range pairs {
			for _, c := range seconds {
				s := p + string(c)
				if _, lens := w.elems([]byte(s)); lens[0] == len(s) {
					found[s] = true
				}
			}
		}
		// triples of letters whose first two are not a contraction themselves (Hungarian "ssz")
		var letters []rune
		for r := 'A'; r <= 'z'; r++ {
			if r <= 'Z' || r >= 'a' {
				letters = append(letters, r)
			}
		}
		for _, a := range letters {
			for _, b := range letters {
				for _, c := range letters {
					s := string(a) + string(b) + string(c)
					if _, lens := w.elems([]byte(s)); lens[0] == len(s) {
						found[s] = true
					}
				}
			}
		}
		// prefix contexts: kana marks whose elements depend on the character before them
		marks := []rune{0x30FC, 0x309D, 0x309E, 0x30FD, 0x30FE}
		nprefix := 0
		for _, x := range marks {
			ex, _ := w.elems([]byte(string(x)))
			for y := rune(0x3041); y < 0x3100; y++ {
				ys := string(y)
				ey, ly := w.elems([]byte(ys))
				both, lb := w.elems([]byte(ys + string(x)))
				if len(lb) == 0 || lb[0] != len(ys) || len(ly) != 1 {
					continue // a contraction, not a context
				}
				if strings.Join(both, "") == strings.Join(ey, "")+strings.Join(ex, "") {
					continue
				}
				after := both[len(ey):]
				fmt.Fprintf(bw, "%s | %04X ; %s\n", key(norm.NFD.String(ys)), x, strings.Join(after, ""))
				nprefix++
			}
		}
		fmt.Fprintf(os.Stderr, "%s: %d prefix contexts\n", os.Args[2], nprefix)
		// keys as the engine meets them: in NFD (the engine decomposes first)
		for s := range found {
			es, _ := w.elems([]byte(s))
			_ = utf8.RuneCountInString
			d := norm.NFD.String(s)
			if utf8.RuneCountInString(d) < 2 {
				continue
			}
			fmt.Fprintf(bw, "%s ; %s\n", key(d), strings.Join(es, ""))
		}
		bw.Flush()
		fmt.Fprintf(os.Stderr, "%s: %d contractions found, variable top %X\n", os.Args[2], len(found), w.vtop)
	case "oracle":
		data, _ := os.ReadFile(os.Args[2])
		lines := strings.Split(strings.TrimRight(string(data), "\n"), "\n")
		f, _ := os.Create(os.Args[3])
		bw := bufio.NewWriter(f)
		n := len(lines)
		for _, tag := range os.Args[4:] {
			c, _ := open(tag)
			fmt.Fprintf(bw, "mode %s\n", tag)
			for off := 0; off < 2; off++ {
				d := 1
				if off == 1 {
					d = 37
				}
				for i := 0; i < n; i++ {
					r := c.CompareString(lines[i], lines[(i+d)%n])
					bw.WriteByte("<=>"[r+1])
				}
				if off == 0 {
					bw.WriteByte(' ')
				} else {
					bw.WriteByte('\n')
				}
			}
		}
		bw.Flush()
	}
}
