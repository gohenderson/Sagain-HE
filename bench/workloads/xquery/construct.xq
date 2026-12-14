(: Element construction that copies subtrees: the costs that push-mode evaluation saves. :)
<people>{
  for $p in /site/people/person
  return <person id="{ $p/@id }">{ $p/name, $p/emailaddress, $p/address, $p/profile/education }<watching>{
    count($p/watches/watch) }</watching></person>
}</people>
