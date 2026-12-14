(: Generates an auction document shaped like XMark's (people, items in regions, open and
   closed auctions, categories), for the benchmarks in bench/. Deterministic: the "random"
   numbers are a hash of the position, so every engine builds the same document.
   $scale 2 (the default) gives about 10 MB. :)
declare variable $scale as xs:double external := 2e0;

declare variable $words := tokenize(
  "abandon ability able about above absent absorb abstract absurd abuse access accident account
   accuse achieve acid acoustic acquire across act action actor actress actual adapt add addict
   address adjust admit adult advance advice aerobic affair afford afraid again age agent agree
   ahead aim air airport aisle alarm album alcohol alert alien all alley allow almost alone alpha
   already also alter always amateur amazing among amount amused analyst anchor ancient anger
   angle angry animal ankle announce annual another answer antenna antique anxiety any apart
   apology appear apple approve april arch arctic area arena argue arm armed armor army around
   arrange arrest arrive arrow art artefact artist artwork ask aspect assault asset assist assume
   asthma athlete atom attack attend attitude attract auction audit august aunt author auto
   autumn average avocado avoid awake aware away awesome awful awkward axis baby bachelor bacon
   badge bag balance balcony ball bamboo banana banner bar barely bargain barrel base basic
   basket battle beach bean beauty because become beef before begin behave behind believe below
   belt bench benefit best betray better between beyond bicycle bid bike bind biology bird birth
   bitter black blade blame blanket blast bleak bless blind blood blossom blouse blue blur blush
   board boat body boil bomb bone bonus book boost border boring borrow boss bottom bounce box
   boy bracket brain brand brass brave bread breeze brick bridge brief bright bring brisk
   broccoli broken bronze broom brother brown brush bubble buddy budget buffalo build bulb bulk
   bullet bundle bunker burden burger burst bus business busy butter buyer buzz cabbage cabin",
  "\s+");

declare variable $regions := ("africa", "asia", "australia", "europe", "namerica", "samerica");
declare variable $countries := ("United States", "Germany", "Japan", "Brazil", "Kenya",
  "Australia", "France", "India", "Canada", "Mexico");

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

declare function local:date($i as xs:integer, $salt as xs:integer) as xs:string {
  format-date(xs:date("1998-01-01") + xs:dayTimeDuration("P1D") * (local:h($i, $salt) mod 1460),
    "[M01]/[D01]/[Y0001]")
};

let $people := xs:integer(2550 * $scale)
let $items := xs:integer(2175 * $scale)
let $open := xs:integer(1200 * $scale)
let $closed := xs:integer(975 * $scale)
let $categories := xs:integer(100 * $scale)
let $per-region := $items idiv count($regions)
return
<site>
  <regions>{
    for $r at $ri in $regions
    return element { $r } {
      for $j in 1 to $per-region
      let $i := ($ri - 1) * $per-region + $j - 1
      return
      <item id="item{$i}">{
        if (local:h($i, 1) mod 10 = 0) then attribute featured { "yes" } else (),
        <location>{ $countries[local:h($i, 2) mod count($countries) + 1] }</location>,
        <quantity>{ local:h($i, 3) mod 5 + 1 }</quantity>,
        <name>{ local:text($i, 3, 1) }</name>,
        <payment>{ ("Creditcard", "Money order", "Personal Check", "Cash")[local:h($i, 4) mod 4 + 1] }</payment>,
        <description>{
          if (local:h($i, 5) mod 3 = 0)
          then <parlist>{
                 for $p in 1 to local:h($i, 6) mod 4 + 2
                 return <listitem><text>{ local:text($i * 7 + $p, 12, 2) || " " }<keyword>{ local:text($i + $p, 2, 3) }</keyword>{ " " || local:text($i * 11 + $p, 8, 4) }</text></listitem>
               }</parlist>
          else <text>{ local:text($i, 20, 5) || " " }<bold>{ local:text($i + 1, 2, 6) }</bold>{ " " || local:text($i * 3, 25, 7) || " " }<emph>{ local:text($i + 2, 3, 8) }</emph>{ " " || local:text($i * 5, 15, 9) }</text>
        }</description>,
        <shipping>{ local:text($i, 6, 10) }</shipping>,
        for $c in 1 to local:h($i, 7) mod 3 + 1
        return <incategory category="category{ local:h($i + $c, 8) mod $categories }"/>,
        <mailbox>{
          for $m in 1 to local:h($i, 9) mod 3
          return <mail><from>{ local:text($i + $m, 2, 11) }</from><to>{ local:text($i * 2 + $m, 2, 12) }</to><date>{ local:date($i + $m, 10) }</date><text>{ local:text($i * 13 + $m, 30, 13) }</text></mail>
        }</mailbox>
      }</item>
    }
  }</regions>
  <categories>{
    for $c in 0 to $categories - 1
    return <category id="category{$c}"><name>{ local:text($c, 2, 14) }</name><description><text>{ local:text($c * 17, 25, 15) }</text></description></category>
  }</categories>
  <catgraph>{
    for $e in 0 to $categories - 1
    return <edge from="category{$e}" to="category{ local:h($e, 11) mod $categories }"/>
  }</catgraph>
  <people>{
    for $i in 0 to $people - 1
    return
    <person id="person{$i}">
      <name>{ local:text($i, 2, 16) }</name>
      <emailaddress>mailto:{ $words[local:h($i, 12) mod count($words) + 1] }{ $i }@example.org</emailaddress>{
      if (local:h($i, 13) mod 2 = 0) then <phone>+{ local:h($i, 14) mod 100 } ({ local:h($i, 15) mod 1000 }) { local:h($i, 16) mod 10000000 }</phone> else (),
      if (local:h($i, 17) mod 3 != 0) then
        <address><street>{ local:h($i, 18) mod 100 || " " || local:text($i, 1, 17) } St</street><city>{ local:text($i + 5, 1, 18) }</city><country>{ $countries[local:h($i, 19) mod count($countries) + 1] }</country><zipcode>{ local:h($i, 20) mod 100000 }</zipcode></address>
      else (),
      if (local:h($i, 21) mod 4 != 0) then
        <profile>{
          if (local:h($i, 22) mod 5 != 0) then attribute income { format-number((local:h($i, 23) mod 9000000) div 100 + 9000, "0.00") } else (),
          for $c in 1 to local:h($i, 24) mod 4
          return <interest category="category{ local:h($i + $c, 25) mod $categories }"/>,
          <education>{ ("High School", "College", "Graduate School", "Other")[local:h($i, 26) mod 4 + 1] }</education>,
          <business>{ if (local:h($i, 27) mod 2 = 0) then "Yes" else "No" }</business>,
          <age>{ local:h($i, 28) mod 60 + 18 }</age>
        }</profile>
      else (),
      if (local:h($i, 29) mod 2 = 0) then
        <watches>{ for $w in 1 to local:h($i, 30) mod 5 return <watch open_auction="open_auction{ local:h($i + $w, 31) mod $open }"/> }</watches>
      else ()
    }</person>
  }</people>
  <open_auctions>{
    for $i in 0 to $open - 1
    return
    <open_auction id="open_auction{$i}">
      <initial>{ format-number((local:h($i, 32) mod 20000) div 100, "0.00") }</initial>{
      for $b in 1 to local:h($i, 33) mod 12
      return <bidder><date>{ local:date($i + $b, 34) }</date><time>{ format-number(local:h($i + $b, 35) mod 24, "00") }:{ format-number(local:h($i + $b, 36) mod 60, "00") }:00</time><personref person="person{ local:h($i * 5 + $b, 37) mod $people }"/><increase>{ format-number((local:h($i + $b, 38) mod 5000) div 100 + 1.5, "0.00") }</increase></bidder>
    }<current>{ format-number((local:h($i, 39) mod 40000) div 100, "0.00") }</current>
      <itemref item="item{ local:h($i, 40) mod $items }"/>
      <seller person="person{ local:h($i, 41) mod $people }"/>
      <annotation><author person="person{ local:h($i, 42) mod $people }"/><description><text>{ local:text($i * 19, 20, 19) }</text></description><happiness>{ local:h($i, 43) mod 10 + 1 }</happiness></annotation>
      <quantity>{ local:h($i, 44) mod 3 + 1 }</quantity>
      <type>{ ("Regular", "Featured", "Dutch")[local:h($i, 45) mod 3 + 1] }</type>
      <interval><start>{ local:date($i, 46) }</start><end>{ local:date($i, 47) }</end></interval>
    </open_auction>
  }</open_auctions>
  <closed_auctions>{
    for $i in 0 to $closed - 1
    return
    <closed_auction>
      <seller person="person{ local:h($i, 48) mod $people }"/>
      <buyer person="person{ local:h($i, 49) mod $people }"/>
      <itemref item="item{ local:h($i, 50) mod $items }"/>
      <price>{ format-number((local:h($i, 51) mod 30000) div 100, "0.00") }</price>
      <date>{ local:date($i, 52) }</date>
      <quantity>{ local:h($i, 53) mod 3 + 1 }</quantity>
      <type>{ ("Regular", "Featured")[local:h($i, 54) mod 2 + 1] }</type>
      <annotation><author person="person{ local:h($i, 55) mod $people }"/><description><text>{ local:text($i * 23, 18, 20) }</text></description><happiness>{ local:h($i, 56) mod 10 + 1 }</happiness></annotation>
    </closed_auction>
  }</closed_auctions>
</site>
