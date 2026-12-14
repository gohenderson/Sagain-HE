<xsl:stylesheet version="3.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform" xmlns:xs="http://www.w3.org/2001/XMLSchema">
  <xsl:output method="text"/>
  <xsl:template name="xsl:initial-template">
    <xsl:variable name="v">abc</xsl:variable>
    <xsl:variable name="w"><xsl:value-of select="'d', 'e'"/></xsl:variable>
    <xsl:variable name="e"><xsl:value-of select="''"/></xsl:variable>
    <xsl:variable name="t" select="$v/text()"/>
    <xsl:value-of select="
      string($v), string($w), data($v) instance of xs:untypedAtomic,
      generate-id($v) = generate-id($v), generate-id($v) = generate-id($t/..),
      generate-id($t) = generate-id($v/node()), generate-id($v) eq generate-id($w),
      matches(generate-id($t), '^tt\d+t1$'), matches(generate-id($v), '^tt\d+$'),
      count($v/node()), count($v//node()), count($v/descendant-or-self::node()),
      count($t/ancestor::node()), count($t/ancestor-or-self::node()), count($t/ancestor-or-self::text()),
      count($t/ancestor-or-self::document-node()), count($t/following::node()), count($t/preceding::node()),
      count($t/self::text()), count($t/parent::document-node()), $t/.. is $v, root($t) is $v,
      count($v/@*), count($t/following-sibling::node()), name($v), local-name($t),
      ($v | $t)[1] is $v, ($t | $v)[2] is $t, count($e/node()), string($e),
      exists(base-uri($v)), empty(document-uri($v)), base-uri($t) = base-uri($v),
      $v instance of document-node(), $t instance of text(), deep-equal($v, $w),
      string-join($v/node() ! string(.), ','), count(($v/node(), $v)/.)
    " separator=" "/>
    <xsl:text>&#10;</xsl:text>
    <xsl:copy-of select="$v"/><xsl:text>|</xsl:text><xsl:copy-of select="$t"/><xsl:text>|</xsl:text><xsl:copy-of select="$e"/>
  </xsl:template>
</xsl:stylesheet>
