<xsl:stylesheet xmlns:xsl="http://www.w3.org/1999/XSL/Transform" version="3.0"
    xmlns:saxon="http://saxon.sf.net/">
  <xsl:mode saxon:trace="yes"/>
  <xsl:template match="/">
    <out><xsl:apply-templates/></out>
  </xsl:template>
  <xsl:template match="item" priority="2">
    <i><xsl:next-match/></i>
  </xsl:template>
  <xsl:template match="item">
    <xsl:value-of select="."/>
  </xsl:template>
</xsl:stylesheet>
