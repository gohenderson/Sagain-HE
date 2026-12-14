(: Maps and arrays: index people by id in a map, then look up each open auction's bidders. :)
let $people := map:merge(for $p in /site/people/person return map { string($p/@id): string($p/name) })
let $rows := array {
  for $a in /site/open_auctions/open_auction
  return array { for $b in $a/bidder return $people(string($b/personref/@person)) }
}
return serialize(
  map { "auctions": array:size($rows),
        "bids": sum(array:for-each($rows, array:size#1)?*),
        "first": array:head($rows) },
  map { "method": "json" })
