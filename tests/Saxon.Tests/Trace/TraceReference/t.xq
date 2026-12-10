declare namespace f = "urn:f";
declare variable $total := sum(//item);
declare function f:double($n as xs:integer) as xs:integer { $n * 2 };
<out total="{$total}">{
  for $i at $pos in //item
  let $v := xs:integer($i)
  where $v gt 1
  order by $v descending
  return <item pos="{$pos}">{f:double($v)}</item>,
  try { error(xs:QName('f:oops'), 'Oops') } catch * { <caught/> },
  trace(42, 'answer'),
  text { "fixed" }
}</out>
