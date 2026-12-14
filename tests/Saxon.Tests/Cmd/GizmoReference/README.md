# Gizmo reference

`script.txt` is a Gizmo script over `doc.xml` (with `style.xsl` for `transform`), written with
the files in `/tmp/gz`. `expected.txt` is what the Java reference build printed for it:

```sh
java -cp saxon-he-reference-13.1.jar:<classpath> net.sf.saxon.Gizmo -s:/tmp/gz/doc.xml -q:/tmp/gz/script.txt
```

`GizmoTests` copies the files to a directory of its own, puts that directory's path for
`/tmp/gz` in the script and the expected output, and runs the script with the port's Gizmo.
