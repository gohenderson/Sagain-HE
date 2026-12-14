(: XQuery 3.0 group by: items per location, with their average quantity and the top names. :)
for $i in /site/regions//item
group by $loc := $i/location
order by $loc
return <location name="{ $loc }" items="{ count($i) }" avg-quantity="{ avg($i/quantity) }">{
  for $n in subsequence(sort($i/name/string()), 1, 5) return <name>{ $n }</name>
}</location>
