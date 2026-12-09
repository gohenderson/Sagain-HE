<xsl:stylesheet version="3.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
  <xsl:param name="p" select="'none'"/>
  <xsl:template match="/">
    <out p="{$p}" n="{count(//x)}"><xsl:copy-of select="doc"/></out>
  </xsl:template>
  <xsl:template name="xsl:initial-template">
    <it p="{$p}"/>
  </xsl:template>
  <xsl:template name="main">
    <main p="{$p}" now="{current-dateTime()}"/>
  </xsl:template>
  <xsl:template match="/" mode="m">
    <mode-m/>
  </xsl:template>
</xsl:stylesheet>
