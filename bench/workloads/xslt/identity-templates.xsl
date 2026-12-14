<?xml version="1.0" encoding="UTF-8"?>
<!-- The XSLT 1.0 identity template with a few overriding rules: template matching on every node. -->
<xsl:stylesheet xmlns:xsl="http://www.w3.org/1999/XSL/Transform" version="3.0">
  <xsl:template match="@* | node()">
    <xsl:copy><xsl:apply-templates select="@* | node()"/></xsl:copy>
  </xsl:template>
  <xsl:template match="emailaddress"/>
  <xsl:template match="item/@id">
    <xsl:attribute name="ref" select="upper-case(.)"/>
  </xsl:template>
  <xsl:template match="text()[parent::name]">
    <xsl:value-of select="translate(., 'aeiou', 'AEIOU')"/>
  </xsl:template>
  <xsl:template match="bidder[increase > 40]">
    <big-bidder><xsl:apply-templates select="@* | node()"/></big-bidder>
  </xsl:template>
</xsl:stylesheet>
