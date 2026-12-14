<?xml version="1.0" encoding="UTF-8"?>
<!-- Stylesheet functions, recursion, variables, string building and xsl:iterate. -->
<xsl:stylesheet xmlns:xsl="http://www.w3.org/1999/XSL/Transform" version="3.0"
    xmlns:xs="http://www.w3.org/2001/XMLSchema" xmlns:f="urn:bench" exclude-result-prefixes="xs f">
  <xsl:output method="text"/>
  <xsl:function name="f:words" as="xs:string*">
    <xsl:param name="s" as="xs:string"/>
    <xsl:sequence select="tokenize(normalize-space($s), ' ')"/>
  </xsl:function>
  <xsl:function name="f:title-case" as="xs:string">
    <xsl:param name="s" as="xs:string"/>
    <xsl:sequence select="string-join(for $w in f:words($s) return upper-case(substring($w, 1, 1)) || substring($w, 2), ' ')"/>
  </xsl:function>
  <xsl:function name="f:depth" as="xs:integer">
    <xsl:param name="n" as="node()"/>
    <xsl:sequence select="if ($n/parent::node()) then 1 + f:depth($n/parent::node()) else 0"/>
  </xsl:function>
  <xsl:template match="/">
    <xsl:iterate select="site/open_auctions/open_auction">
      <xsl:param name="total" as="xs:decimal" select="0"/>
      <xsl:param name="max" as="xs:decimal" select="0"/>
      <xsl:on-completion>
        <xsl:value-of select="'total', $total, 'max', $max, '&#10;'"/>
      </xsl:on-completion>
      <xsl:variable name="c" select="xs:decimal(current)"/>
      <xsl:next-iteration>
        <xsl:with-param name="total" select="$total + $c"/>
        <xsl:with-param name="max" select="max(($max, $c))"/>
      </xsl:next-iteration>
    </xsl:iterate>
    <xsl:for-each select="site/regions//item">
      <xsl:value-of select="f:title-case(name), f:depth((description//text())[1]), count(f:words(description)), '&#10;'"/>
    </xsl:for-each>
  </xsl:template>
</xsl:stylesheet>
