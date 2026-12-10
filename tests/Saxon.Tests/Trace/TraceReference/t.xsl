<xsl:stylesheet xmlns:xsl="http://www.w3.org/1999/XSL/Transform" version="3.0"
    xmlns:xs="http://www.w3.org/2001/XMLSchema" xmlns:f="urn:f" exclude-result-prefixes="#all">
  <xsl:import href="i.xsl"/>
  <xsl:param name="p" select="'P'"/>
  <xsl:variable name="total" select="sum(//item)"/>
  <xsl:accumulator name="count" initial-value="0">
    <xsl:accumulator-rule match="item" select="$value + 1"/>
  </xsl:accumulator>
  <xsl:mode use-accumulators="count"/>
  <xsl:function name="f:double" as="xs:integer">
    <xsl:param name="n" as="xs:integer"/>
    <xsl:sequence select="$n * 2"/>
  </xsl:function>
  <xsl:template match="/">
    <out p="{$p}" total="{$total}">
      <xsl:apply-templates select="doc/item"/>
      <xsl:apply-templates select="doc/item[1]" mode="m"/>
      <xsl:for-each-group select="doc/item" group-by="@g">
        <group key="{current-grouping-key()}" size="{count(current-group())}"/>
      </xsl:for-each-group>
      <xsl:iterate select="doc/item">
        <xsl:param name="sum" select="0"/>
        <xsl:on-completion><sum><xsl:value-of select="$sum"/></sum></xsl:on-completion>
        <xsl:next-iteration><xsl:with-param name="sum" select="$sum + ."/></xsl:next-iteration>
      </xsl:iterate>
      <xsl:try>
        <xsl:value-of select="error(xs:QName('f:oops'), 'Oops')"/>
        <xsl:catch><caught/></xsl:catch>
      </xsl:try>
      <xsl:call-template name="named"/>
      <xsl:value-of select="trace(f:double(21), 'doubled')"/>
      <xsl:text>fixed text</xsl:text>
    </out>
  </xsl:template>
  <xsl:template match="item">
    <xsl:variable name="v" select="string(.)"/>
    <item n="{f:double(xs:integer($v))}" acc="{accumulator-before('count')}"/>
  </xsl:template>
  <xsl:template match="item" mode="m" priority="2">
    <xsl:next-match/>
    <xsl:apply-imports/>
  </xsl:template>
  <xsl:template match="item" mode="m">
    <second/>
  </xsl:template>
  <xsl:template name="named">
    <named><xsl:sequence select="for $i in 1 to 2 return $i"/></named>
  </xsl:template>
</xsl:stylesheet>
