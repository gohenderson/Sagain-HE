(: A recursive user function over the category graph, and a recursive sum. :)
declare function local:reach($edges as map(*), $from as xs:string, $seen as xs:string*) as xs:string* {
  if ($from = $seen) then $seen
  else local:reach($edges, ($edges($from), $from)[1], ($seen, $from))
};
declare function local:fib($n as xs:integer) as xs:integer {
  if ($n lt 2) then $n else local:fib($n - 1) + local:fib($n - 2)
};
let $edges := map:merge(for $e in /site/catgraph/edge return map { string($e/@from): string($e/@to) })
return <result fib="{ local:fib(22) }">{
  for $c in /site/categories/category
  return <reach from="{ $c/@id }" steps="{ count(local:reach($edges, string($c/@id), ())) }"/>
}</result>
