(: XMark Q19 style: every item, sorted by location then name. :)
for $b in /site/regions//item
let $k := $b/name/text()
order by zero-or-one($b/location) ascending empty greatest, $k
return <item name="{ $k }">{ $b/location/text() }</item>
