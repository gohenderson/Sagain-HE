(: XMark Q14 style: string search in descriptions, with string functions. :)
for $i in /site//item
where contains(string(exactly-one($i/description)), "bacon")
return <item name="{ upper-case($i/name) }" words="{ count(tokenize(string($i/description), "\s+")) }"/>
