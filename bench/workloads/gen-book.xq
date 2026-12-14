(: Generates a book shaped like DocBook (chapters, nested sections, paragraphs with inline
   markup, cross-references, lists, tables, program listings), for the benchmarks in bench/.
   Deterministic, like gen-auction.xq. $scale 1 (the default) gives about 4 MB. :)
declare variable $scale as xs:double external := 1e0;

declare variable $words := tokenize(
  "the of and to in is that for it as with was on be by this are or from at an which have not
   they but one all were can there has been if more when will would who so no she other its
   time many some these may then do first any my now such like our over man me even most made
   after also did well only new could through way where much your should because each just
   those people how too little state good very make world still own see men work long here get
   both between life being under never day same another know while last might great old year
   off come since against go came right used take three states himself few house use during
   without again place american around however home small found thought went say part once
   general high upon school every does got united left number course war until always away
   something fact though water less public put think almost hand enough far took head yet
   government system better set told nothing night end why called didn eyes find going look
   asked later knew point next program city business give group toward young days let room
   president side social given present several order national possible rather second face per
   among form important often things looked early white case john become large big need four
   within felt along children saw best church ever least power development light thing seemed
   family interest want members mind country area others although turned done open god service",
  "\s+");

declare function local:h($i as xs:integer, $salt as xs:integer) as xs:integer {
  let $x := (($i + 1) * 2654435761 + $salt * 2246822519) mod 4294967291
  return ($x * $x + $salt) mod 4294967291 idiv 3
};

declare function local:text($i as xs:integer, $n as xs:integer, $salt as xs:integer) as xs:string {
  string-join(
    for $k in 1 to $n
    return $words[local:h($i * 64 + $k, $salt + 100) mod count($words) + 1],
    " ")
};

declare function local:para($id as xs:integer, $chapters as xs:integer) as element(para) {
  <para>{
    for $s in 1 to local:h($id, 1) mod 4 + 2
    let $k := local:h($id + $s, 2) mod 8
    let $inline :=
      if ($k = 0) then <emphasis>{ local:text($id + $s, 2, 4) }</emphasis>
      else if ($k = 1) then <code>{ local:text($id + $s, 1, 5) }()</code>
      else if ($k = 2) then <xref linkend="s{ local:h($id + $s, 6) mod $chapters + 1 }.{ local:h($id + $s, 22) mod 2 + 1 }"/>
      else if ($k = 3) then <ulink url="https://example.org/{ local:text($id + $s, 1, 7) }">{ local:text($id + $s, 2, 8) }</ulink>
      else if ($k = 4) then <indexterm><primary>{ local:text($id + $s, 1, 9) }</primary></indexterm>
      else ()
    return
      if (exists($inline))
      then (local:text($id * 8 + $s, 9 + $k, 3) || " ", $inline, " " || local:text($id * 8 + $s, 6, 10) || ".")
      else local:text($id * 8 + $s, 9 + $k + 6, 3) || "."
  }</para>
};

declare function local:block($id as xs:integer, $chapters as xs:integer) as element()* {
  let $k := local:h($id, 11) mod 12
  return
    if ($k = 0) then
      <itemizedlist>{ for $l in 1 to local:h($id, 12) mod 5 + 2 return <listitem>{ local:para($id * 10 + $l, $chapters) }</listitem> }</itemizedlist>
    else if ($k = 1) then
      <table><title>{ local:text($id, 4, 13) }</title><tgroup cols="3"><tbody>{
        for $r in 1 to local:h($id, 14) mod 8 + 3
        return <row>{ for $c in 1 to 3 return <entry>{ local:text($id * 31 + $r * 3 + $c, 2, 15) }</entry> }</row>
      }</tbody></tgroup></table>
    else if ($k = 2) then
      <programlisting>{ string-join(for $l in 1 to 8 return "    " || local:text($id + $l, 4, 16) || ";", "&#10;") }</programlisting>
    else local:para($id, $chapters)
};

declare function local:section($id as xs:string, $seed as xs:integer, $depth as xs:integer, $chapters as xs:integer) as element(section) {
  <section id="s{ $id }">
    <title>{ local:text($seed, 4, 17) }</title>{
    for $b in 1 to local:h($seed, 18) mod 6 + 3 return local:block($seed * 16 + $b, $chapters),
    if ($depth lt 3) then
      for $c in 1 to local:h($seed, 19) mod 3 + 1
      return local:section($id || "." || $c, $seed * 4 + $c, $depth + 1, $chapters)
    else ()
  }</section>
};

let $chapters := xs:integer(60 * $scale)
return
<book>
  <info><title>A generated book</title><author><firstname>Ann</firstname><surname>Author</surname></author></info>{
  for $c in 1 to $chapters
  return
  <chapter id="c{$c}">
    <title>{ local:text($c, 5, 20) }</title>{
    local:para($c * 1000, $chapters),
    for $s in 1 to local:h($c, 21) mod 3 + 2
    return local:section($c || "." || $s, ($c - 1) * 5 + $s, 1, $chapters)
  }</chapter>
}</book>
