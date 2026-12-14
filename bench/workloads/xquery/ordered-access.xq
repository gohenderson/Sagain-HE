(: XMark Q2 style: the first bid's increase of every open auction. :)
for $b in /site/open_auctions/open_auction
return <increase>{ $b/bidder[1]/increase/text() }</increase>
